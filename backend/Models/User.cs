using System;

namespace backend.Models
{
    public class User
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string PublicKey { get; set; } = string.Empty; // Store JWK format of RSA public key
        public string EncryptedPrivateKey { get; set; } = string.Empty; // User's private key encrypted with their password
        public string? AvatarUrl { get; set; }
        public string? FullName { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
