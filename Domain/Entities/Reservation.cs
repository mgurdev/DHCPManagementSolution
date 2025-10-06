using System;
using Domain.ValueObjects;
using Common.Exceptions;

namespace Domain.Entities
{
    /// <summary>
    /// DHCP Reservation entity - Windows DHCP Server'dan Get-DhcpServerv4Reservation çıktısını yansıtır
    /// Business rules ve validation logic içerir
    /// </summary>
    public class Reservation
    {
        public int Id { get; set; }
        public int ScopeId { get; set; } // Foreign Key to scope
        public IPAddress IPAddress { get; set; } = IPAddress.Create("0.0.0.0");
        public MACAddress MACAddress { get; set; } = MACAddress.Create("00:00:00:00:00:00");
        public string HostName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string CreatedBy { get; set; } = string.Empty; // User identifier
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastModifiedAt { get; set; }
        public string? LastModifiedBy { get; set; }

        // Remote DHCP server specific fields
        public string ReservationType { get; set; } = "Dhcp"; // Dhcp, Bootp, Both
        public string ClientType { get; set; } = "UnspecifiedClient"; // UnspecifiedClient, DhcpClient, BootpClient
        public bool IsActive { get; set; } = true;
        public DateTime? LastSeenAt { get; set; } // Last time this device was seen on network
        public string? VendorClass { get; set; } // Device vendor information
        public string? UserClass { get; set; } // User class identifier

        // Navigation properties
        public virtual Scope Scope { get; set; } = null!;

        // Calculated properties
        public bool IsRecentlyActive => LastSeenAt.HasValue && LastSeenAt.Value > DateTime.UtcNow.AddDays(-7);
        public string DisplayName => !string.IsNullOrEmpty(HostName) ? HostName : IPAddress.Value;
        public bool IsConflicted { get; private set; } = false;
        public List<string> ConflictReasons { get; private set; } = new();

        /// <summary>
        /// Business rule: Validate IP address is within scope range
        /// </summary>
        public void ValidateIPWithinScope(Scope scope)
        {
            if (scope == null)
                throw new DomainException("Scope bilgisi gereklidir");

            if (scope.Id != ScopeId)
                throw new DomainException("Scope ID uyumsuzluğu");

            if (!scope.ContainsIPAddress(IPAddress))
            {
                throw new DomainException(
                    $"IP adresi {IPAddress.Value} scope aralığında değil ({scope.RangeStart.Value} - {scope.RangeEnd.Value})");
            }
        }

        /// <summary>
        /// Business rule: Validate reservation uniqueness within scope
        /// </summary>
        public void ValidateUniquenessInScope(IEnumerable<Reservation> existingReservations)
        {
            var conflicts = existingReservations
                .Where(r => r.Id != Id && r.ScopeId == ScopeId)
                .Where(r => r.IPAddress.Value == IPAddress.Value || r.MACAddress.Value == MACAddress.Value)
                .ToList();

            if (conflicts.Any())
            {
                var ipConflict = conflicts.FirstOrDefault(r => r.IPAddress.Value == IPAddress.Value);
                var macConflict = conflicts.FirstOrDefault(r => r.MACAddress.Value == MACAddress.Value);

                var errors = new List<string>();
                if (ipConflict != null)
                {
                    errors.Add($"IP adresi {IPAddress.Value} zaten rezerve edilmiş (Host: {ipConflict.HostName})");
                }
                if (macConflict != null && macConflict.Id != ipConflict?.Id)
                {
                    errors.Add($"MAC adresi {MACAddress.Value} zaten rezerve edilmiş (Host: {macConflict.HostName})");
                }

                throw new DomainException($"Rezervasyon çakışması: {string.Join(", ", errors)}");
            }
        }

        /// <summary>
        /// Business rule: Validate hostname format
        /// </summary>
        public void ValidateHostName()
        {
            if (string.IsNullOrWhiteSpace(HostName))
                return; // Hostname optional

            // Basic hostname validation (RFC compliant)
            if (HostName.Length > 255)
                throw new DomainException("Hostname maksimum 255 karakter olabilir");

            if (HostName.StartsWith("-") || HostName.EndsWith("-"))
                throw new DomainException("Hostname tire ile başlayamaz veya bitemez");

            // Check for invalid characters
            var invalidChars = HostName.Where(c => !char.IsLetterOrDigit(c) && c != '-' && c != '.').ToList();
            if (invalidChars.Any())
            {
                throw new DomainException($"Hostname geçersiz karakterler içeriyor: {string.Join(", ", invalidChars.Distinct())}");
            }

            // Each label should not exceed 63 characters
            var labels = HostName.Split('.');
            var longLabels = labels.Where(l => l.Length > 63).ToList();
            if (longLabels.Any())
            {
                throw new DomainException("Hostname etiketleri maksimum 63 karakter olabilir");
            }
        }

        /// <summary>
        /// Check for conflicts with active leases
        /// </summary>
        public void CheckForLeaseConflicts(IEnumerable<Lease> activeLeases)
        {
            ConflictReasons.Clear();
            IsConflicted = false;

            var conflictingLeases = activeLeases
                .Where(l => !l.IsExpired &&
                           (l.IPAddress.Value == IPAddress.Value || l.MACAddress.Value == MACAddress.Value))
                .ToList();

            if (conflictingLeases.Any())
            {
                IsConflicted = true;

                foreach (var lease in conflictingLeases)
                {
                    if (lease.IPAddress.Value == IPAddress.Value)
                    {
                        ConflictReasons.Add($"IP {IPAddress.Value} aktif kiralama ile çakışıyor (Client: {lease.ClientName})");
                    }
                    if (lease.MACAddress.Value == MACAddress.Value)
                    {
                        ConflictReasons.Add($"MAC {MACAddress.Value} aktif kiralama ile çakışıyor (Client: {lease.ClientName})");
                    }
                }
            }
        }

        /// <summary>
        /// Domain factory method for creating valid reservations
        /// </summary>
        public static Reservation Create(
            int scopeId,
            string ipAddress,
            string macAddress,
            string hostName = "",
            string description = "",
            string createdBy = "System",
            string reservationType = "Dhcp",
            string clientType = "UnspecifiedClient")
        {
            if (scopeId <= 0)
                throw new DomainException("Geçerli bir Scope ID gereklidir");

            if (string.IsNullOrWhiteSpace(createdBy))
                throw new DomainException("Oluşturan kullanıcı bilgisi gereklidir");

            var reservation = new Reservation
            {
                ScopeId = scopeId,
                IPAddress = IPAddress.Create(ipAddress),
                MACAddress = MACAddress.Create(macAddress),
                HostName = hostName?.Trim() ?? string.Empty,
                Description = description?.Trim() ?? string.Empty,
                CreatedBy = createdBy.Trim(),
                CreatedAt = DateTime.UtcNow,
                ReservationType = reservationType,
                ClientType = clientType,
                IsActive = true
            };

            // Validate business rules
            reservation.ValidateHostName();

            return reservation;
        }

        /// <summary>
        /// Update reservation properties with validation
        /// </summary>
        public void Update(
            string? ipAddress = null,
            string? macAddress = null,
            string? hostName = null,
            string? description = null,
            string? reservationType = null,
            string? clientType = null,
            bool? isActive = null,
            string? modifiedBy = null)
        {
            if (!string.IsNullOrWhiteSpace(ipAddress))
                IPAddress = IPAddress.Create(ipAddress);

            if (!string.IsNullOrWhiteSpace(macAddress))
                MACAddress = MACAddress.Create(macAddress);

            if (hostName != null)
            {
                HostName = hostName.Trim();
                ValidateHostName();
            }

            if (description != null)
                Description = description.Trim();

            if (!string.IsNullOrWhiteSpace(reservationType))
                ReservationType = reservationType;

            if (!string.IsNullOrWhiteSpace(clientType))
                ClientType = clientType;

            if (isActive.HasValue)
                IsActive = isActive.Value;

            if (!string.IsNullOrWhiteSpace(modifiedBy))
            {
                LastModifiedBy = modifiedBy.Trim();
                LastModifiedAt = DateTime.UtcNow;
            }
        }

        /// <summary>
        /// Mark device as recently seen
        /// </summary>
        public void MarkAsSeen(DateTime? seenAt = null)
        {
            LastSeenAt = seenAt ?? DateTime.UtcNow;
        }

        /// <summary>
        /// Set vendor and user class information
        /// </summary>
        public void SetClassInformation(string? vendorClass = null, string? userClass = null)
        {
            if (!string.IsNullOrWhiteSpace(vendorClass))
                VendorClass = vendorClass.Trim();

            if (!string.IsNullOrWhiteSpace(userClass))
                UserClass = userClass.Trim();
        }

        /// <summary>
        /// Clone reservation for conflict resolution
        /// </summary>
        public Reservation Clone()
        {
            return new Reservation
            {
                ScopeId = ScopeId,
                IPAddress = IPAddress.Create(IPAddress.Value),
                MACAddress = MACAddress.Create(MACAddress.Value),
                HostName = HostName,
                Description = Description,
                ReservationType = ReservationType,
                ClientType = ClientType,
                IsActive = IsActive,
                VendorClass = VendorClass,
                UserClass = UserClass
            };
        }

        /// <summary>
        /// Get reservation summary for logging
        /// </summary>
        public string GetSummary()
        {
            return $"IP: {IPAddress.Value}, MAC: {MACAddress.Value}, Host: {(!string.IsNullOrEmpty(HostName) ? HostName : "N/A")}, Type: {ReservationType}";
        }
    }
}