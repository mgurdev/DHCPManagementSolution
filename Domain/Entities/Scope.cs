using System;
using System.Collections.Generic;
using Domain.ValueObjects;

namespace Domain.Entities
{
    /// <summary>
    /// DHCP Scope entity - Windows DHCP Server'dan Get-DhcpServerv4Scope çıktısını yansıtır
    /// </summary>
    public class Scope
    {
        public int Id { get; set; }
        public int ServerId { get; set; } // Foreign Key
        public string Name { get; set; } = string.Empty;
        public string Subnet { get; set; } = string.Empty;
        public IPAddress RangeStart { get; set; } = IPAddress.Create("0.0.0.0");
        public IPAddress RangeEnd { get; set; } = IPAddress.Create("0.0.0.0");
        public string Description { get; set; } = string.Empty;
        public bool IsEnabled { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastSyncAt { get; set; }

        // Navigation properties
        public virtual DhcpServer Server { get; set; } = null!;
        public virtual ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
        public virtual ICollection<Lease> Leases { get; set; } = new List<Lease>();
    }
}