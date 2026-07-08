using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using System.Linq;
using System;
using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.SignalR;
using backend.Hubs;

namespace backend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IPasswordHasher<User> _passwordHasher;
        private readonly string _jwtKey;
        private readonly string _jwtIssuer;
        private readonly IHubContext<ChatHub> _hubContext;

        public AuthController(AppDbContext context, IConfiguration configuration, IHubContext<ChatHub> hubContext)
        {
            _context = context;
            _passwordHasher = new PasswordHasher<User>();
            _jwtKey = configuration["Jwt:Key"] ?? "super_secret_key_that_is_long_enough_for_hmac_sha256_123456";
            _jwtIssuer = configuration["Jwt:Issuer"] ?? "MessagingAppBackend";
            _hubContext = hubContext;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password) || string.IsNullOrWhiteSpace(dto.PublicKey))
            {
                return BadRequest("Username, password, and public key are required.");
            }

            var existingUser = await _context.Users.AnyAsync(u => u.Username.ToLower() == dto.Username.ToLower());
            if (existingUser)
            {
                return BadRequest("Username is already taken.");
            }

            var user = new User
            {
                Username = dto.Username,
                PublicKey = dto.PublicKey,
                EncryptedPrivateKey = dto.EncryptedPrivateKey
            };
            user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            // Broadcast real-time user discovery event
            await _hubContext.Clients.All.SendAsync("UserRegistered", new
            {
                id = user.Id,
                username = user.Username,
                publicKey = user.PublicKey
            });

            return Ok(new { message = "Registration successful." });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password))
            {
                return BadRequest("Username and password are required.");
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == dto.Username.ToLower());
            if (user == null)
            {
                return Unauthorized("Invalid username or password.");
            }

            var verificationResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password);
            if (verificationResult == PasswordVerificationResult.Failed)
            {
                return Unauthorized("Invalid username or password.");
            }

            var token = GenerateJwtToken(user);

            return Ok(new
            {
                token,
                user = new
                {
                    id = user.Id,
                    username = user.Username,
                    publicKey = user.PublicKey,
                    encryptedPrivateKey = user.EncryptedPrivateKey,
                    avatarUrl = user.AvatarUrl
                }
            });
        }

        private string GenerateJwtToken(User user)
        {
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtKey));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.NameIdentifier, user.Id)
            };

            var token = new JwtSecurityToken(
                issuer: _jwtIssuer,
                audience: _jwtIssuer,
                claims: claims,
                expires: DateTime.UtcNow.AddDays(7),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }

    public class RegisterDto
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string PublicKey { get; set; } = string.Empty;
        public string EncryptedPrivateKey { get; set; } = string.Empty;
    }

    public class LoginDto
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
}
