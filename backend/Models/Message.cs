using System;

namespace backend.Models
{
    public class Message
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string SenderId { get; set; } = string.Empty;
        public string? ReceiverId { get; set; } // Null if group message
        public string? GroupId { get; set; } // Null if direct message
        public string EncryptedContent { get; set; } = string.Empty; // Encrypted JSON payload (text, file metadata)
        public string? EncryptedKeyForSender { get; set; } // AES key encrypted with sender's public key
        public string? EncryptedKeyForReceiver { get; set; } // AES key encrypted with receiver's public key
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public bool DeletedForSender { get; set; } = false;
        public bool DeletedForReceiver { get; set; } = false;
        public bool IsRead { get; set; } = false;
    }
}
