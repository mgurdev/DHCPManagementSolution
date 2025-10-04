using System;
using Domain.ValueObjects;

namespace Domain.Entities
{
    /// <summary>
    /// DHCP Lease entity - Windows DHCP Server'dan Get-DhcpServerv4Lease çıktısını yansıtır
    /// Read-only data, remote server'dan sync edilir
    /// </summary>
    public class Lease
    {
        public int Id { get; set; }
        public int ScopeId { get; set; } // Foreign Key
        public IPAddress IPAddress { get; set; } = IPAddress.Create("0.0.0.0");
        public MACAddress MACAddress { get; set; } = MACAddress.Create("00:00:00:00:00:00");
        public string ClientName { get; set; } = string.Empty;
        public string Status { get; set; } = "Active"; // Active, Expired, etc.
        public DateTime LeaseStart { get; set; }
        public DateTime LeaseEnd { get; set; }
        public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public virtual Scope Scope { get; set; } = null!;

        // Calculated properties
        public bool IsExpiringSoon => LeaseEnd.Subtract(DateTime.UtcNow).TotalHours < 24;
        public bool IsExpired => DateTime.UtcNow > LeaseEnd;
    }
}