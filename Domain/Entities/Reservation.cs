using System;
using Domain.ValueObjects;

namespace Domain.Entities
{
    /// <summary>
    /// DHCP Reservation entity - Windows DHCP Server'dan Get-DhcpServerv4Reservation çıktısını yansıtır
    /// </summary>
    public class Reservation
    {
        public int Id { get; set; }
        public int ScopeId { get; set; } // Foreign Key
        public IPAddress IPAddress { get; set; } = IPAddress.Create("0.0.0.0");
        public MACAddress MACAddress { get; set; } = MACAddress.Create("00:00:00:00:00:00");
        public string HostName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string CreatedBy { get; set; } = string.Empty; // User identifier
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public virtual Scope Scope { get; set; } = null!;
    }
}