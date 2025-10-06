using Domain.Entities;
using Domain.Services;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services
{
    /// <summary>
    /// Reservation validation service implementation
    /// </summary>
    public class ReservationValidationService : IReservationValidationService
    {
        private readonly ILogger<ReservationValidationService> _logger;

        public ReservationValidationService(ILogger<ReservationValidationService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Comprehensive reservation validation
        /// </summary>
        public async Task<(bool IsValid, List<string> Errors, List<string> Warnings)> ValidateReservationAsync(
            Reservation reservation,
            Scope scope,
            IEnumerable<Reservation> existingReservations,
            IEnumerable<Lease> activeLeases)
        {
            var errors = new List<string>();
            var warnings = new List<string>();

            try
            {
                // 1. Validate IP within scope range
                try
                {
                    reservation.ValidateIPWithinScope(scope);
                }
                catch (Exception ex)
                {
                    errors.Add(ex.Message);
                }

                // 2. Validate uniqueness within scope
                try
                {
                    reservation.ValidateUniquenessInScope(existingReservations);
                }
                catch (Exception ex)
                {
                    errors.Add(ex.Message);
                }

                // 3. Check for lease conflicts
                reservation.CheckForLeaseConflicts(activeLeases);
                if (reservation.IsConflicted)
                {
                    warnings.AddRange(reservation.ConflictReasons);
                    _logger.LogWarning("Reservation has conflicts: {Conflicts}",
                        string.Join(", ", reservation.ConflictReasons));
                }

                // 4. Validate hostname
                try
                {
                    reservation.ValidateHostName();
                }
                catch (Exception ex)
                {
                    errors.Add(ex.Message);
                }

                // 5. Check if IP is at network/broadcast address
                if (IsNetworkOrBroadcastAddress(reservation.IPAddress.Value, scope.Subnet))
                {
                    warnings.Add($"IP adresi {reservation.IPAddress.Value} network veya broadcast adresi olabilir");
                }

                // 6. Check for common IP assignments (gateway, DNS)
                if (IsCommonServiceIP(reservation.IPAddress.Value, scope))
                {
                    warnings.Add($"IP adresi {reservation.IPAddress.Value} genel servis adresi olabilir (gateway, DNS)");
                }

                var isValid = !errors.Any();
                return await Task.FromResult((isValid, errors, warnings));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during reservation validation");
                errors.Add("Rezervasyon validasyonu sırasında beklenmedik hata oluştu");
                return (false, errors, warnings);
            }
        }

        /// <summary>
        /// Find conflicts across all scopes in server
        /// </summary>
        public async Task<IEnumerable<Reservation>> FindConflictsAcrossServerAsync(
            Reservation reservation,
            int serverId,
            IEnumerable<Reservation> allReservations)
        {
            try
            {
                var conflicts = allReservations
                    .Where(r => r.Scope.ServerId == serverId && r.Id != reservation.Id)
                    .Where(r => r.IPAddress.Value == reservation.IPAddress.Value ||
                               r.MACAddress.Value == reservation.MACAddress.Value)
                    .ToList();

                return await Task.FromResult(conflicts);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error finding conflicts across server");
                return new List<Reservation>();
            }
        }

        /// <summary>
        /// Validate bulk reservations
        /// </summary>
        public async Task<(int ValidCount, int InvalidCount, List<string> Errors)> ValidateBulkReservationsAsync(
            IEnumerable<Reservation> reservations,
            Scope scope,
            IEnumerable<Reservation> existingReservations)
        {
            var errors = new List<string>();
            var validCount = 0;
            var invalidCount = 0;

            try
            {
                var reservationList = reservations.ToList();
                var existingList = existingReservations.ToList();

                for (int i = 0; i < reservationList.Count; i++)
                {
                    var reservation = reservationList[i];
                    var rowNumber = i + 1;

                    try
                    {
                        // Check against existing reservations + already processed in this batch
                        var allExisting = existingList.Concat(reservationList.Take(i)).ToList();
                        var (isValid, validationErrors, _) = await ValidateReservationAsync(
                            reservation, scope, allExisting, new List<Lease>());

                        if (isValid)
                        {
                            validCount++;
                        }
                        else
                        {
                            invalidCount++;
                            errors.AddRange(validationErrors.Select(e => $"Satır {rowNumber}: {e}"));
                        }
                    }
                    catch (Exception ex)
                    {
                        invalidCount++;
                        errors.Add($"Satır {rowNumber}: Beklenmedik hata - {ex.Message}");
                    }
                }

                return (validCount, invalidCount, errors);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during bulk validation");
                errors.Add($"Toplu validation sırasında hata: {ex.Message}");
                return (0, reservations.Count(), errors);
            }
        }

        /// <summary>
        /// Suggest alternative IP address
        /// </summary>
        public async Task<string?> SuggestAlternativeIPAsync(
            Reservation reservation,
            Scope scope,
            IEnumerable<Reservation> existingReservations,
            IEnumerable<Lease> activeLeases)
        {
            try
            {
                var usedIPs = existingReservations
                    .Where(r => r.ScopeId == scope.Id)
                    .Select(r => r.IPAddress.Value)
                    .ToHashSet();

                var leasedIPs = activeLeases
                    .Where(l => l.ScopeId == scope.Id && !l.IsExpired)
                    .Select(l => l.IPAddress.Value)
                    .ToHashSet();

                var allUsedIPs = usedIPs.Union(leasedIPs).ToHashSet();

                // Find first available IP in range
                var startBytes = System.Net.IPAddress.Parse(scope.RangeStart.Value).GetAddressBytes();
                var endBytes = System.Net.IPAddress.Parse(scope.RangeEnd.Value).GetAddressBytes();
                var startUint = BitConverter.ToUInt32(startBytes.Reverse().ToArray(), 0);
                var endUint = BitConverter.ToUInt32(endBytes.Reverse().ToArray(), 0);

                for (var current = startUint; current <= endUint; current++)
                {
                    var currentBytes = BitConverter.GetBytes(current).Reverse().ToArray();
                    var currentIP = new System.Net.IPAddress(currentBytes).ToString();

                    if (!allUsedIPs.Contains(currentIP))
                    {
                        return await Task.FromResult(currentIP);
                    }
                }

                return await Task.FromResult<string?>(null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error suggesting alternative IP");
                return null;
            }
        }

        /// <summary>
        /// Check if IP is network or broadcast address
        /// </summary>
        private bool IsNetworkOrBroadcastAddress(string ipAddress, string subnet)
        {
            try
            {
                var parts = subnet.Split('/');
                if (parts.Length != 2) return false;

                var networkIP = System.Net.IPAddress.Parse(parts[0]);
                var prefixLength = int.Parse(parts[1]);
                var targetIP = System.Net.IPAddress.Parse(ipAddress);

                var mask = ~(0xFFFFFFFFU >> prefixLength);
                var networkBytes = networkIP.GetAddressBytes();
                var targetBytes = targetIP.GetAddressBytes();

                var networkUint = BitConverter.ToUInt32(networkBytes.Reverse().ToArray(), 0);
                var targetUint = BitConverter.ToUInt32(targetBytes.Reverse().ToArray(), 0);

                var networkAddress = networkUint & mask;
                var broadcastAddress = networkAddress | ~mask;

                return targetUint == networkAddress || targetUint == broadcastAddress;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Check if IP is commonly used for services
        /// </summary>
        private bool IsCommonServiceIP(string ipAddress, Scope scope)
        {
            try
            {
                // Check against configured gateway and DNS servers
                var serviceIPs = new List<string>();

                if (!string.IsNullOrEmpty(scope.DefaultGateway))
                    serviceIPs.Add(scope.DefaultGateway);

                if (!string.IsNullOrEmpty(scope.DnsServer1))
                    serviceIPs.Add(scope.DnsServer1);

                if (!string.IsNullOrEmpty(scope.DnsServer2))
                    serviceIPs.Add(scope.DnsServer2);

                return serviceIPs.Contains(ipAddress);
            }
            catch
            {
                return false;
            }
        }
    }
}