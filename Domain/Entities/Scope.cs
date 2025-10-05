using System;
using System.Collections.Generic;
using Domain.ValueObjects;
using Common.Exceptions;

namespace Domain.Entities
{
    /// <summary>
    /// DHCP Scope entity - Windows DHCP Server'dan Get-DhcpServerv4Scope çıktısını yansıtır
    /// Business rules ve validation logic içerir
    /// </summary>
    public class Scope
    {
        public int Id { get; set; }
        public int ServerId { get; set; } // Foreign Key to remote DHCP server
        public string Name { get; set; } = string.Empty;
        public string Subnet { get; set; } = string.Empty;
        public IPAddress RangeStart { get; set; } = IPAddress.Create("0.0.0.0");
        public IPAddress RangeEnd { get; set; } = IPAddress.Create("0.0.0.0");
        public string Description { get; set; } = string.Empty;
        public bool IsEnabled { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastSyncAt { get; set; }

        // Remote DHCP server specific fields
        public string ScopeState { get; set; } = "Active"; // Active, Inactive, etc.
        public int LeaseDuration { get; set; } = 8; // Default 8 days (Windows DHCP default)
        public string? DnsServer1 { get; set; }
        public string? DnsServer2 { get; set; }
        public string? DefaultGateway { get; set; }

        // Navigation properties
        public virtual DhcpServer Server { get; set; } = null!;
        public virtual ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
        public virtual ICollection<Lease> Leases { get; set; } = new List<Lease>();

        // Calculated properties
        public int TotalIPCount => CalculateIPCount();
        public int UsedIPCount => Reservations.Count + Leases.Count(l => !l.IsExpired);
        public int AvailableIPCount => TotalIPCount - UsedIPCount;
        public double UtilizationPercentage => TotalIPCount > 0 ? (double)UsedIPCount / TotalIPCount * 100 : 0;
        public bool IsHighlyUtilized => UtilizationPercentage >= 90.0;

        /// <summary>
        /// Business rule: IP range validation
        /// </summary>
        public void ValidateIPRange()
        {
            try
            {
                var startBytes = System.Net.IPAddress.Parse(RangeStart.Value).GetAddressBytes();
                var endBytes = System.Net.IPAddress.Parse(RangeEnd.Value).GetAddressBytes();

                // Convert to uint for comparison
                var startUint = BitConverter.ToUInt32(startBytes.Reverse().ToArray(), 0);
                var endUint = BitConverter.ToUInt32(endBytes.Reverse().ToArray(), 0);

                if (startUint >= endUint)
                {
                    throw new DomainException(
                        $"Başlangıç IP ({RangeStart.Value}) bitiş IP'sinden ({RangeEnd.Value}) küçük olmalıdır");
                }

                // Minimum range check (at least 2 IPs)
                if (endUint - startUint < 1)
                {
                    throw new DomainException(
                        "IP aralığı en az 2 IP adresi içermelidir");
                }

                // Maximum range check (reasonable limit)
                if (endUint - startUint > 65534) // Class B network max
                {
                    throw new DomainException(
                        "IP aralığı çok büyük (maksimum 65534 IP adresi)");
                }
            }
            catch (FormatException)
            {
                throw new DomainException("Geçersiz IP adresi formatı");
            }
            catch (DomainException)
            {
                throw; // Re-throw domain exceptions
            }
            catch (Exception ex)
            {
                throw new DomainException($"IP aralığı validasyonu başarısız: {ex.Message}");
            }
        }

        /// <summary>
        /// Business rule: Subnet validation
        /// </summary>
        public void ValidateSubnet()
        {
            if (string.IsNullOrWhiteSpace(Subnet))
            {
                throw new DomainException("Subnet bilgisi gereklidir");
            }

            // CIDR notation validation (e.g., 192.168.1.0/24)
            if (!System.Text.RegularExpressions.Regex.IsMatch(Subnet, @"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}\/\d{1,2}$"))
            {
                throw new DomainException("Subnet CIDR formatında olmalıdır (örn: 192.168.1.0/24)");
            }

            var parts = Subnet.Split('/');
            if (parts.Length != 2)
            {
                throw new DomainException("Geçersiz subnet formatı");
            }

            // IP part validation
            if (!System.Net.IPAddress.TryParse(parts[0], out _))
            {
                throw new DomainException("Geçersiz subnet IP adresi");
            }

            // CIDR prefix validation
            if (!int.TryParse(parts[1], out var prefix) || prefix < 8 || prefix > 30)
            {
                throw new DomainException("CIDR prefix 8-30 arasında olmalıdır");
            }
        }

        /// <summary>
        /// Business rule: IP range must be within subnet
        /// </summary>
        public void ValidateRangeWithinSubnet()
        {
            try
            {
                var subnetParts = Subnet.Split('/');
                var subnetIP = System.Net.IPAddress.Parse(subnetParts[0]);
                var prefixLength = int.Parse(subnetParts[1]);

                // Calculate subnet mask
                var mask = ~(0xFFFFFFFFU >> prefixLength);
                var subnetBytes = subnetIP.GetAddressBytes();
                var subnetUint = BitConverter.ToUInt32(subnetBytes.Reverse().ToArray(), 0);
                var networkAddress = subnetUint & mask;
                var broadcastAddress = networkAddress | ~mask;

                // Check if range is within subnet
                var startBytes = System.Net.IPAddress.Parse(RangeStart.Value).GetAddressBytes();
                var endBytes = System.Net.IPAddress.Parse(RangeEnd.Value).GetAddressBytes();
                var startUint = BitConverter.ToUInt32(startBytes.Reverse().ToArray(), 0);
                var endUint = BitConverter.ToUInt32(endBytes.Reverse().ToArray(), 0);

                if (startUint <= networkAddress || startUint >= broadcastAddress ||
                    endUint <= networkAddress || endUint >= broadcastAddress)
                {
                    throw new DomainException(
                        $"IP aralığı ({RangeStart.Value} - {RangeEnd.Value}) subnet ({Subnet}) sınırları içinde olmalıdır");
                }
            }
            catch (DomainException)
            {
                throw; // Re-throw domain exceptions
            }
            catch (Exception ex)
            {
                throw new DomainException($"Subnet içinde aralık validasyonu başarısız: {ex.Message}");
            }
        }

        /// <summary>
        /// Check if IP address is within this scope's range
        /// </summary>
        public bool ContainsIPAddress(IPAddress ipAddress)
        {
            try
            {
                var targetBytes = System.Net.IPAddress.Parse(ipAddress.Value).GetAddressBytes();
                var startBytes = System.Net.IPAddress.Parse(RangeStart.Value).GetAddressBytes();
                var endBytes = System.Net.IPAddress.Parse(RangeEnd.Value).GetAddressBytes();

                var targetUint = BitConverter.ToUInt32(targetBytes.Reverse().ToArray(), 0);
                var startUint = BitConverter.ToUInt32(startBytes.Reverse().ToArray(), 0);
                var endUint = BitConverter.ToUInt32(endBytes.Reverse().ToArray(), 0);

                return targetUint >= startUint && targetUint <= endUint;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Calculate total IP count in range
        /// </summary>
        private int CalculateIPCount()
        {
            try
            {
                var startBytes = System.Net.IPAddress.Parse(RangeStart.Value).GetAddressBytes();
                var endBytes = System.Net.IPAddress.Parse(RangeEnd.Value).GetAddressBytes();

                var startUint = BitConverter.ToUInt32(startBytes.Reverse().ToArray(), 0);
                var endUint = BitConverter.ToUInt32(endBytes.Reverse().ToArray(), 0);

                return (int)(endUint - startUint + 1);
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// Domain factory method for creating valid scopes
        /// </summary>
        public static Scope Create(
            int serverId,
            string name,
            string subnet,
            string rangeStart,
            string rangeEnd,
            string description = "",
            bool isEnabled = true,
            int leaseDuration = 8)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new DomainException("Scope adı gereklidir");

            if (name.Length > 100)
                throw new DomainException("Scope adı maksimum 100 karakter olabilir");

            var scope = new Scope
            {
                ServerId = serverId,
                Name = name.Trim(),
                Subnet = subnet.Trim(),
                RangeStart = IPAddress.Create(rangeStart),
                RangeEnd = IPAddress.Create(rangeEnd),
                Description = description?.Trim() ?? string.Empty,
                IsEnabled = isEnabled,
                LeaseDuration = leaseDuration,
                CreatedAt = DateTime.UtcNow,
                ScopeState = isEnabled ? "Active" : "Inactive"
            };

            // Validate business rules
            scope.ValidateSubnet();
            scope.ValidateIPRange();
            scope.ValidateRangeWithinSubnet();

            return scope;
        }

        /// <summary>
        /// Update scope properties with validation
        /// </summary>
        public void Update(
            string? name = null,
            string? subnet = null,
            string? rangeStart = null,
            string? rangeEnd = null,
            string? description = null,
            bool? isEnabled = null,
            int? leaseDuration = null)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                if (name.Length > 100)
                    throw new DomainException("Scope adı maksimum 100 karakter olabilir");
                Name = name.Trim();
            }

            if (!string.IsNullOrWhiteSpace(subnet))
                Subnet = subnet.Trim();

            if (!string.IsNullOrWhiteSpace(rangeStart))
                RangeStart = IPAddress.Create(rangeStart);

            if (!string.IsNullOrWhiteSpace(rangeEnd))
                RangeEnd = IPAddress.Create(rangeEnd);

            if (description != null)
                Description = description.Trim();

            if (isEnabled.HasValue)
            {
                IsEnabled = isEnabled.Value;
                ScopeState = isEnabled.Value ? "Active" : "Inactive";
            }

            if (leaseDuration.HasValue)
            {
                if (leaseDuration.Value < 1 || leaseDuration.Value > 999)
                    throw new DomainException("Lease süresi 1-999 gün arasında olmalıdır");
                LeaseDuration = leaseDuration.Value;
            }

            // Re-validate business rules after update
            ValidateSubnet();
            ValidateIPRange();
            ValidateRangeWithinSubnet();
        }
    }
}