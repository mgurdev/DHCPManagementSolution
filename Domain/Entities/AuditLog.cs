using System;

namespace Domain.Entities
{
    /// <summary>
    /// Audit Log entity - INT foreign key ile user tracking
    /// </summary>
    public class AuditLog
    {
        public int Id { get; set; }
        public int? UserId { get; set; } // Foreign Key to AppUser (INT)
        public string UserEmail { get; set; } = string.Empty; // Snapshot for reporting
        public string Action { get; set; } = string.Empty; // CREATE_RESERVATION, DELETE_SCOPE, etc.
        public string EntityType { get; set; } = string.Empty; // Reservation, Scope, etc.
        public string EntityId { get; set; } = string.Empty; // Entity ID affected
        public string Details { get; set; } = string.Empty; // JSON details
        public string IPAddress { get; set; } = string.Empty; // Client IP (not DHCP IP!)
        public string UserAgent { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public bool IsSuccess { get; set; } = true;
        public string ErrorMessage { get; set; } = string.Empty;

        // Navigation properties
        public virtual AppUser? User { get; set; }
    }
}