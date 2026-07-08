using System;

namespace backend.Models
{
    public class GroupMember
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string GroupId { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        
        // E2EE: Group Key encrypted with this member's RSA public key
        public string EncryptedGroupKey { get; set; } = string.Empty; 
        
        public string Role { get; set; } = "Member"; // Admin, Member
        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    }
}
