using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Threading.Tasks;
using System.Linq;
using System;
using System.IO;
using System.Collections.Generic;
using backend.Data;
using backend.Models;
using backend.Hubs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;

namespace backend.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class MessagesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<ChatHub> _hubContext;
        private readonly IWebHostEnvironment _env;

        public MessagesController(AppDbContext context, IHubContext<ChatHub> hubContext, IWebHostEnvironment env)
        {
            _context = context;
            _hubContext = hubContext;
            _env = env;
        }

        [HttpPost]
        public async Task<IActionResult> SendMessage([FromBody] SendMessageDto dto)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            if (string.IsNullOrEmpty(dto.EncryptedContent))
            {
                return BadRequest("Encrypted content is required.");
            }

            var isDirect = !string.IsNullOrEmpty(dto.ReceiverId);
            var isGroup = !string.IsNullOrEmpty(dto.GroupId);

            if (!isDirect && !isGroup)
            {
                return BadRequest("Either ReceiverId or GroupId must be provided.");
            }

            var message = new Message
            {
                SenderId = currentUserId,
                ReceiverId = dto.ReceiverId,
                GroupId = dto.GroupId,
                EncryptedContent = dto.EncryptedContent,
                EncryptedKeyForSender = dto.EncryptedKeyForSender,
                EncryptedKeyForReceiver = dto.EncryptedKeyForReceiver,
                Timestamp = DateTime.UtcNow
            };

            _context.Messages.Add(message);
            await _context.SaveChangesAsync();

            var responseDto = new
            {
                id = message.Id,
                senderId = message.SenderId,
                receiverId = message.ReceiverId,
                groupId = message.GroupId,
                encryptedContent = message.EncryptedContent,
                encryptedKeyForSender = message.EncryptedKeyForSender,
                encryptedKeyForReceiver = message.EncryptedKeyForReceiver,
                timestamp = message.Timestamp,
                isRead = message.IsRead
            };

            // Broadcast via SignalR
            if (isDirect)
            {
                // Send to receiver
                lock (ChatHub.UserConnections)
                {
                    if (ChatHub.UserConnections.TryGetValue(dto.ReceiverId!, out var receiverConns))
                    {
                        foreach (var connId in receiverConns)
                        {
                            _ = _hubContext.Clients.Client(connId).SendAsync("ReceiveMessage", responseDto);
                        }
                    }

                    // Send to sender's other connections (for multi-device sync)
                    if (ChatHub.UserConnections.TryGetValue(currentUserId, out var senderConns))
                    {
                        foreach (var connId in senderConns)
                        {
                            _ = _hubContext.Clients.Client(connId).SendAsync("ReceiveMessage", responseDto);
                        }
                    }
                }
            }
            else if (isGroup)
            {
                // Verify sender is member of the group
                var isMember = await _context.GroupMembers.AnyAsync(gm => gm.GroupId == dto.GroupId && gm.UserId == currentUserId);
                if (!isMember)
                {
                    return Forbid("You are not a member of this group.");
                }

                // Send to group
                await _hubContext.Clients.Group(dto.GroupId!).SendAsync("ReceiveMessage", responseDto);
            }

            return Ok(responseDto);
        }

        [HttpGet("direct/{otherUserId}")]
        public async Task<IActionResult> GetDirectMessages(string otherUserId)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            var messages = await _context.Messages
                .Where(m => (m.SenderId == currentUserId && m.ReceiverId == otherUserId && !m.DeletedForSender) ||
                            (m.SenderId == otherUserId && m.ReceiverId == currentUserId && !m.DeletedForReceiver))
                .OrderBy(m => m.Timestamp)
                .Select(m => new
                {
                    id = m.Id,
                    senderId = m.SenderId,
                    receiverId = m.ReceiverId,
                    groupId = m.GroupId,
                    encryptedContent = m.EncryptedContent,
                    encryptedKeyForSender = m.EncryptedKeyForSender,
                    encryptedKeyForReceiver = m.EncryptedKeyForReceiver,
                    timestamp = m.Timestamp,
                    isRead = m.IsRead
                })
                .ToListAsync();

            return Ok(messages);
        }

        [HttpGet("group/{groupId}")]
        public async Task<IActionResult> GetGroupMessages(string groupId)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            // Verify sender is member of the group
            var isMember = await _context.GroupMembers.AnyAsync(gm => gm.GroupId == groupId && gm.UserId == currentUserId);
            if (!isMember)
            {
                return Forbid("You are not a member of this group.");
            }

            var messages = await _context.Messages
                .Where(m => m.GroupId == groupId)
                .OrderBy(m => m.Timestamp)
                .Select(m => new
                {
                    id = m.Id,
                    senderId = m.SenderId,
                    receiverId = m.ReceiverId,
                    groupId = m.GroupId,
                    encryptedContent = m.EncryptedContent,
                    encryptedKeyForSender = m.EncryptedKeyForSender,
                    encryptedKeyForReceiver = m.EncryptedKeyForReceiver,
                    timestamp = m.Timestamp,
                    isRead = m.IsRead
                })
                .ToListAsync();

            return Ok(messages);
        }

        [HttpPost("upload")]
        [DisableRequestSizeLimit]
        public async Task<IActionResult> UploadFile([FromForm] IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest("No file uploaded.");
            }

            var webRootPath = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
            var uploadsFolder = Path.Combine(webRootPath, "uploads");
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var uniqueFileName = Guid.NewGuid().ToString() + "_" + Path.GetFileName(file.FileName);
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var fileUrl = $"/uploads/{uniqueFileName}";
            return Ok(new { fileUrl });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteMessage(string id, [FromQuery] bool forEveryone = false)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            var message = await _context.Messages.FindAsync(id);
            if (message == null) return NotFound();

            if (forEveryone)
            {
                if (message.SenderId != currentUserId)
                {
                    return Forbid("You can only delete your own messages for everyone.");
                }
                _context.Messages.Remove(message);
                await _context.SaveChangesAsync();
                
                // Broadcast to signal deletion to clients
                var hubContext = HttpContext.RequestServices.GetService<Microsoft.AspNetCore.SignalR.IHubContext<Hubs.ChatHub>>();
                if (hubContext != null)
                {
                    if (message.GroupId != null)
                    {
                        await hubContext.Clients.Group(message.GroupId).SendAsync("MessageDeleted", id);
                    }
                    else if (message.ReceiverId != null)
                    {
                        await hubContext.Clients.User(message.ReceiverId).SendAsync("MessageDeleted", id);
                        await hubContext.Clients.User(message.SenderId).SendAsync("MessageDeleted", id);
                    }
                }
            }
            else
            {
                if (message.SenderId == currentUserId)
                {
                    message.DeletedForSender = true;
                }
                else if (message.ReceiverId == currentUserId)
                {
                    message.DeletedForReceiver = true;
                }
                
                if (message.DeletedForSender && message.DeletedForReceiver)
                {
                    _context.Messages.Remove(message);
                }

                await _context.SaveChangesAsync();
            }

            return Ok();
        }

        [HttpPost("read/{otherUserId}")]
        public async Task<IActionResult> MarkAsRead(string otherUserId)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            var unreadMessages = await _context.Messages
                .Where(m => m.SenderId == otherUserId && m.ReceiverId == currentUserId && !m.IsRead)
                .ToListAsync();

            if (unreadMessages.Any())
            {
                foreach (var message in unreadMessages)
                {
                    message.IsRead = true;
                }
                await _context.SaveChangesAsync();

                // Notify the sender that their messages have been read by currentUserId
                lock (ChatHub.UserConnections)
                {
                    if (ChatHub.UserConnections.TryGetValue(otherUserId, out var senderConns))
                    {
                        foreach (var connId in senderConns)
                        {
                            _ = _hubContext.Clients.Client(connId).SendAsync("MessagesRead", currentUserId);
                        }
                    }
                    if (ChatHub.UserConnections.TryGetValue(currentUserId, out var readerConns))
                    {
                        foreach (var connId in readerConns)
                        {
                            _ = _hubContext.Clients.Client(connId).SendAsync("MessagesRead", currentUserId);
                        }
                    }
                }
            }

            return Ok();
        }
    }

    public class SendMessageDto
    {
        public string? ReceiverId { get; set; }
        public string? GroupId { get; set; }
        public string EncryptedContent { get; set; } = string.Empty;
        public string? EncryptedKeyForSender { get; set; }
        public string? EncryptedKeyForReceiver { get; set; }
    }
}
