using System;
using Microsoft.AspNetCore.Identity;

namespace Domain.Entities
{
    /// <summary>
    /// Custom Role entity - INT primary key ile DHCP sistemi rolleri
    /// </summary>
    public class AppRole : IdentityRole<int>  // <-- INT generic type
    {
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsSystemRole { get; set; } = false; // Admin, Viewer gibi sistem rolleri

        public AppRole() : base()
        {
        }

        public AppRole(string roleName, string description, bool isSystemRole = false) : base(roleName)
        {
            Description = description;
            IsSystemRole = isSystemRole;
            CreatedAt = DateTime.UtcNow;
        }
    }
}