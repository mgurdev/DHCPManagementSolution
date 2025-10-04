using System;
using System.Collections.Generic;
using static System.Formats.Asn1.AsnWriter;

namespace Domain.Entities
{
    /// <summary>
    /// Remote Windows DHCP Server entity
    /// Uzaktaki DHCP sunucularının connection bilgilerini tutar
    /// </summary>
    public class DhcpServer
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastSyncAt { get; set; }

        // Navigation properties
        public virtual ICollection<Scope> Scopes { get; set; } = new List<Scope>();
    }
}