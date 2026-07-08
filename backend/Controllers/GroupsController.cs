using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Threading.Tasks;
using System.Linq;
using System;
using System.Collections.Generic;
using backend.Data;
using backend.Models;
using backend.Hubs;

namespace backend.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class GroupsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<ChatHub> _hubContext;

        public GroupsController(AppDbContext context, IHubContext<ChatHub> hubContext)
        {
            _context = context;
            _hubContext = hubContext;
        }

        [HttpPost]
        public async Task<IActionResult> CreateGroup([FromBody] CreateGroupDto dto)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                return BadRequest("Group name is required.");
            }

            if (dto.Members == null || dto.Members.Count == 0)
            {
                return BadRequest("Group must have members.");
            }

            // Create Group
            var group = new Group
            {
                Name = dto.Name,
                Description = dto.Description ?? string.Empty,
                CreatedById = currentUserId
            };
            _context.Groups.Add(group);

            // Add Creator as a member if not already in the list
            var membersList = new List<GroupMemberDto>(dto.Members);
            if (!membersList.Any(m => m.UserId == currentUserId))
            {
                return BadRequest("Creator must be included in members with their encrypted group key.");
            }

            // Add Group Members
            foreach (var memberDto in membersList)
            {
                var groupMember = new GroupMember
                {
                    GroupId = group.Id,
                    UserId = memberDto.UserId,
                    EncryptedGroupKey = memberDto.EncryptedGroupKey,
                    Role = memberDto.UserId == currentUserId ? "Admin" : "Member"
                };
                _context.GroupMembers.Add(groupMember);
            }

            await _context.SaveChangesAsync();

            // Notify members through SignalR
            foreach (var memberDto in membersList)
            {
                lock (ChatHub.UserConnections)
                {
                    if (ChatHub.UserConnections.TryGetValue(memberDto.UserId, out var connections))
                    {
                        foreach (var connId in connections)
                        {
                            // Add connection to SignalR group
                            _ = _hubContext.Groups.AddToGroupAsync(connId, group.Id);
                        }
                    }
                }
            }

            var groupDetails = new
            {
                id = group.Id,
                name = group.Name,
                description = group.Description,
                createdById = group.CreatedById,
                createdAt = group.CreatedAt
            };

            // Notify Group members
            await _hubContext.Clients.Group(group.Id).SendAsync("ReceiveGroupCreated", groupDetails);

            return Ok(groupDetails);
        }

        [HttpGet("my-groups")]
        public async Task<IActionResult> GetMyGroups()
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            var groups = await (from gm in _context.GroupMembers
                                 join g in _context.Groups on gm.GroupId equals g.Id
                                 where gm.UserId == currentUserId
                                 select new
                                 {
                                     id = g.Id,
                                     name = g.Name,
                                     description = g.Description,
                                     createdById = g.CreatedById,
                                     createdAt = g.CreatedAt,
                                     encryptedGroupKey = gm.EncryptedGroupKey,
                                     role = gm.Role
                                 }).ToListAsync();

            return Ok(groups);
        }

        [HttpPost("{groupId}/members")]
        public async Task<IActionResult> AddMembers(string groupId, [FromBody] List<GroupMemberDto> newMembers)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            var isGroupMember = await _context.GroupMembers.AnyAsync(gm => gm.GroupId == groupId && gm.UserId == currentUserId);
            if (!isGroupMember)
            {
                return Forbid("Only group members can add members.");
            }

            var group = await _context.Groups.FindAsync(groupId);
            if (group == null) return NotFound("Group not found.");

            foreach (var memberDto in newMembers)
            {
                var alreadyMember = await _context.GroupMembers.AnyAsync(gm => gm.GroupId == groupId && gm.UserId == memberDto.UserId);
                if (alreadyMember) continue;

                var groupMember = new GroupMember
                {
                    GroupId = groupId,
                    UserId = memberDto.UserId,
                    EncryptedGroupKey = memberDto.EncryptedGroupKey,
                    Role = "Member"
                };
                _context.GroupMembers.Add(groupMember);

                // Add to SignalR group if connected
                lock (ChatHub.UserConnections)
                {
                    if (ChatHub.UserConnections.TryGetValue(memberDto.UserId, out var connections))
                    {
                        foreach (var connId in connections)
                        {
                            _ = _hubContext.Groups.AddToGroupAsync(connId, groupId);
                        }
                    }
                }
            }

            await _context.SaveChangesAsync();

            // Notify everyone in the group about new member(s) joining
            await _hubContext.Clients.Group(groupId).SendAsync("ReceiveGroupUpdated", new { groupId });

            return Ok();
        }

        [HttpDelete("{groupId}/members/{userId}")]
        public async Task<IActionResult> RemoveMember(string groupId, string userId)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            // Verify current user is a member of the group
            var isGroupMember = await _context.GroupMembers.AnyAsync(gm => gm.GroupId == groupId && gm.UserId == currentUserId);
            if (!isGroupMember)
            {
                return Forbid("Only group members can manage group membership.");
            }

            // Find target membership
            var membership = await _context.GroupMembers
                .FirstOrDefaultAsync(gm => gm.GroupId == groupId && gm.UserId == userId);

            if (membership == null)
            {
                return NotFound("User is not a member of this group.");
            }

            _context.GroupMembers.Remove(membership);
            await _context.SaveChangesAsync();

            // Broadcast group removal event to the group (including the removed user if they are still connected)
            await _hubContext.Clients.Group(groupId).SendAsync("ReceiveGroupRemoved", new { groupId, userId });

            // Remove connections from SignalR group
            lock (ChatHub.UserConnections)
            {
                if (ChatHub.UserConnections.TryGetValue(userId, out var connections))
                {
                    foreach (var connId in connections)
                    {
                        _ = _hubContext.Groups.RemoveFromGroupAsync(connId, groupId);
                    }
                }
            }

            return Ok(new { message = "Member removed successfully." });
        }

        [HttpGet("{groupId}/members")]
        public async Task<IActionResult> GetGroupMembers(string groupId)
        {
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(currentUserId)) return Unauthorized();

            var isMember = await _context.GroupMembers.AnyAsync(gm => gm.GroupId == groupId && gm.UserId == currentUserId);
            if (!isMember)
            {
                return Forbid("You are not a member of this group.");
            }

            var members = await (from gm in _context.GroupMembers
                                 join u in _context.Users on gm.UserId equals u.Id
                                 where gm.GroupId == groupId
                                 select new
                                 {
                                     userId = u.Id,
                                     username = u.Username,
                                     fullName = u.FullName,
                                     role = gm.Role,
                                     joinedAt = gm.JoinedAt
                                 }).ToListAsync();

            return Ok(members);
        }
    }

    public class CreateGroupDto
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<GroupMemberDto> Members { get; set; } = new();
    }

    public class GroupMemberDto
    {
        public string UserId { get; set; } = string.Empty;
        public string EncryptedGroupKey { get; set; } = string.Empty;
    }
}
