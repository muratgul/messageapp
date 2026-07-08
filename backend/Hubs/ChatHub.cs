using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Authorization;
using backend.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System;

namespace backend.Hubs
{
    [Authorize]
    public class ChatHub : Hub
    {
        private readonly AppDbContext _context;
        // Map user IDs to their active SignalR connection IDs
        public static readonly Dictionary<string, HashSet<string>> UserConnections = new();

        public ChatHub(AppDbContext context)
        {
            _context = context;
        }

        private string GetUserId()
        {
            return Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
        }

        public override async Task OnConnectedAsync()
        {
            var userId = GetUserId();
            if (!string.IsNullOrEmpty(userId))
            {
                lock (UserConnections)
                {
                    if (!UserConnections.ContainsKey(userId))
                    {
                        UserConnections[userId] = new HashSet<string>();
                        Clients.Others.SendAsync("UserOnline", userId);
                    }
                    UserConnections[userId].Add(Context.ConnectionId);
                }

                // Retrieve all group IDs the user belongs to and add the connection to those SignalR groups
                var groupIds = await _context.GroupMembers
                    .Where(gm => gm.UserId == userId)
                    .Select(gm => gm.GroupId)
                    .ToListAsync();

                foreach (var groupId in groupIds)
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, groupId);
                }
            }
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = GetUserId();
            if (!string.IsNullOrEmpty(userId))
            {
                lock (UserConnections)
                {
                    if (UserConnections.ContainsKey(userId))
                    {
                        UserConnections[userId].Remove(Context.ConnectionId);
                        if (UserConnections[userId].Count == 0)
                        {
                            UserConnections.Remove(userId);
                            Clients.Others.SendAsync("UserOffline", userId);
                        }
                    }
                }
            }
            await base.OnDisconnectedAsync(exception);
        }
    }
}
