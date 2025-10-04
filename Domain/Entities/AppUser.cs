using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Identity;

namespace Domain.Entities
{
    /// <summary>
    /// Custom User entity - INT primary key ile ASP.NET Identity
    /// DHCP yönetim sistemine özel user properties içerir
    /// </summary>
    public class AppUser : IdentityUser<int>  // <-- INT generic type
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string DisplayName => $"{FirstName} {LastName}".Trim();
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastLoginAt { get; set; }
        public bool IsActive { get; set; } = true;
        public string Department { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;

        /// <summary>
        /// User'ın yetkili olduğu scope'ların ID'leri
        /// JSON array olarak saklanır: [1,2,5,8]
        /// </summary>
        public string AssignedScopeIds { get; set; } = "[]";

        // Navigation properties
        public virtual ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
    }
}