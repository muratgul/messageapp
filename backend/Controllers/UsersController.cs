using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Threading.Tasks;
using System.Linq;
using backend.Data;
using Microsoft.AspNetCore.SignalR;
using backend.Hubs;

namespace backend.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<ChatHub> _hubContext;
        private readonly Microsoft.AspNetCore.Hosting.IWebHostEnvironment _env;

        public UsersController(AppDbContext context, IHubContext<ChatHub> hubContext, Microsoft.AspNetCore.Hosting.IWebHostEnvironment env)
        {
            _context = context;
            _hubContext = hubContext;
            _env = env;
        }

        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var users = await _context.Users
                .Where(u => u.Id != currentUserId)
                .Select(u => new
                {
                    id = u.Id,
                    username = u.Username,
                    fullName = u.FullName,
                    publicKey = u.PublicKey,
                    AvatarUrl = u.AvatarUrl
                })
                .ToListAsync();

            var result = users.Select(u => new {
                u.id,
                u.username,
                u.fullName,
                u.publicKey,                
                u.AvatarUrl,
                isOnline = ChatHub.UserConnections.ContainsKey(u.id)
            });

            return Ok(result);
        }

        [HttpPost("avatar")]
        [Microsoft.AspNetCore.Mvc.DisableRequestSizeLimit]
        public async Task<IActionResult> UploadAvatar([FromForm] Microsoft.AspNetCore.Http.IFormFile file)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            if (file == null || file.Length == 0) return BadRequest("No file uploaded.");

            var webRootPath = _env.WebRootPath ?? System.IO.Path.Combine(_env.ContentRootPath, "wwwroot");
            var uploadsFolder = System.IO.Path.Combine(webRootPath, "avatars");
            if (!System.IO.Directory.Exists(uploadsFolder))
            {
                System.IO.Directory.CreateDirectory(uploadsFolder);
            }

            var uniqueFileName = System.Guid.NewGuid().ToString() + "_" + System.IO.Path.GetFileName(file.FileName);
            var filePath = System.IO.Path.Combine(uploadsFolder, uniqueFileName);

            using (var stream = new System.IO.FileStream(filePath, System.IO.FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var avatarUrl = $"/avatars/{uniqueFileName}";
            
            var user = await _context.Users.FindAsync(currentUserId);
            if (user != null)
            {
                user.AvatarUrl = avatarUrl;
                await _context.SaveChangesAsync();
                await _hubContext.Clients.All.SendAsync("UserAvatarUpdated", new { userId = currentUserId, avatarUrl });
            }

            return Ok(new { avatarUrl });
        }

        [HttpDelete("avatar")]
        public async Task<IActionResult> DeleteAvatar()
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var user = await _context.Users.FindAsync(currentUserId);
            if (user == null) return NotFound("User not found.");

            user.AvatarUrl = null;
            await _context.SaveChangesAsync();
            await _hubContext.Clients.All.SendAsync("UserAvatarUpdated", new { userId = currentUserId, avatarUrl = (string?)null });
            return Ok();
        }

        [HttpPut("public-key")]
        public async Task<IActionResult> UpdatePublicKey([FromBody] UpdatePublicKeyDto dto)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var user = await _context.Users.FindAsync(currentUserId);
            if (user == null) return NotFound("User not found.");

            user.PublicKey = dto.PublicKey;
            if (!string.IsNullOrEmpty(dto.EncryptedPrivateKey))
            {
                user.EncryptedPrivateKey = dto.EncryptedPrivateKey;
            }
            await _context.SaveChangesAsync();

            // Broadcast key update so other clients encrypt messages with the new public key
            await _hubContext.Clients.All.SendAsync("UserPublicKeyUpdated", new
            {
                id = user.Id,
                publicKey = user.PublicKey
            });

            return Ok(new { message = "Public key updated successfully." });
        }

        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var user = await _context.Users.FindAsync(currentUserId);
            if (user == null) return NotFound("User not found.");

            if (!string.IsNullOrEmpty(dto.Password))
            {
                var hasher = new Microsoft.AspNetCore.Identity.PasswordHasher<backend.Models.User>();
                user.PasswordHash = hasher.HashPassword(user, dto.Password);
            }

            if (dto.FullName != null)
            {
                user.FullName = dto.FullName;
            }

            await _context.SaveChangesAsync();

            await _hubContext.Clients.All.SendAsync("UserFullNameUpdated", new { userId = currentUserId, fullName = user.FullName });

            return Ok(new { username = user.Username, fullName = user.FullName });
        }
    }

    public class UpdatePublicKeyDto
    {
        public string PublicKey { get; set; } = string.Empty;
        public string EncryptedPrivateKey { get; set; } = string.Empty;
    }

    public class UpdateProfileDto
    {
        public string? Password { get; set; }
        public string? FullName { get; set; }
    }
}
