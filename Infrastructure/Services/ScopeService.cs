using Microsoft.Extensions.Logging;
using Application.Interfaces;
using Application.DTOs;
using Domain.Entities;
using Domain.Services;
using Common.Exceptions;

namespace Infrastructure.Services
{
    /// <summary>
    /// Scope service implementation - business logic orchestration
    /// </summary>
    public class ScopeService : IScopeService
    {
        private readonly IScopeRepository _scopeRepository;
        private readonly IScopeValidationService _validationService;
        private readonly ILogger<ScopeService> _logger;

        public ScopeService(
            IScopeRepository scopeRepository,
            IScopeValidationService validationService,
            ILogger<ScopeService> logger)
        {
            _scopeRepository = scopeRepository;
            _validationService = validationService;
            _logger = logger;
        }

        /// <summary>
        /// Get all scopes
        /// </summary>
        public async Task<IEnumerable<ScopeListDto>> GetAllScopesAsync()
        {
            _logger.LogInformation("Retrieving all scopes");

            var scopes = await _scopeRepository.GetAllAsync();

            return scopes.Select(MapToListDto);
        }

        /// <summary>
        /// Get scopes by server
        /// </summary>
        public async Task<IEnumerable<ScopeListDto>> GetScopesByServerAsync(int serverId)
        {
            _logger.LogInformation("Retrieving scopes for server: {ServerId}", serverId);

            var scopes = await _scopeRepository.GetByServerIdAsync(serverId);

            return scopes.Select(MapToListDto);
        }

        /// <summary>
        /// Get scope by ID with full details
        /// </summary>
        public async Task<ScopeDto?> GetScopeByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving scope: {ScopeId}", id);

            var scope = await _scopeRepository.GetByIdWithDetailsAsync(id);

            return scope != null ? MapToDto(scope) : null;
        }

        /// <summary>
        /// Search scopes
        /// </summary>
        public async Task<IEnumerable<ScopeListDto>> SearchScopesAsync(string searchTerm)
        {
            _logger.LogInformation("Searching scopes with term: {SearchTerm}", searchTerm);

            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                return await GetAllScopesAsync();
            }

            var scopes = await _scopeRepository.SearchAsync(searchTerm);

            return scopes.Select(MapToListDto);
        }

        /// <summary>
        /// Check scope name uniqueness
        /// </summary>
        public async Task<bool> IsScopeNameUniqueAsync(string name, int serverId, int? excludeId = null)
        {
            var exists = await _scopeRepository.ExistsByNameAsync(name, serverId, excludeId);
            return !exists;
        }

        /// <summary>
        /// Get overlapping scopes
        /// </summary>
        public async Task<IEnumerable<ScopeListDto>> GetOverlappingScopesAsync(int serverId, string rangeStart, string rangeEnd, int? excludeId = null)
        {
            var overlapping = await _scopeRepository.GetOverlappingAsync(serverId, rangeStart, rangeEnd, excludeId);
            return overlapping.Select(MapToListDto);
        }

        /// <summary>
        /// Create new scope
        /// </summary>
        public async Task<ScopeOperationResult> CreateScopeAsync(CreateScopeCommand command)
        {
            _logger.LogInformation("Creating scope: {ScopeName} on server: {ServerId}",
                command.Name, command.ServerId);

            try
            {
                // Pre-validation
                var validationResult = await ValidateScopeConfigurationAsync(command);
                if (!validationResult.Success)
                {
                    return validationResult;
                }

                // Create scope using domain factory
                var scope = Scope.Create(
                    serverId: command.ServerId,
                    name: command.Name,
                    subnet: command.Subnet,
                    rangeStart: command.RangeStart,
                    rangeEnd: command.RangeEnd,
                    description: command.Description,
                    isEnabled: command.IsEnabled,
                    leaseDuration: command.LeaseDuration
                );

                // Set additional properties
                scope.DnsServer1 = command.DnsServer1;
                scope.DnsServer2 = command.DnsServer2;
                scope.DefaultGateway = command.DefaultGateway;

                // Save to database
                var savedScope = await _scopeRepository.AddAsync(scope);

                _logger.LogInformation("Scope created successfully: {ScopeId} - {ScopeName}",
                    savedScope.Id, savedScope.Name);

                return new ScopeOperationResult
                {
                    Success = true,
                    Message = "Scope başarıyla oluşturuldu",
                    Scope = MapToDto(savedScope)
                };
            }
            catch (ValueObjectValidationException ex) // ✅ ÖNCELİKLE spesifik exception
            {
                _logger.LogWarning("ValueObject validation failed: {PropertyName} = {InvalidValue}, Error: {Error}",
                    ex.PropertyName, ex.InvalidValue, ex.Message);

                return new ScopeOperationResult
                {
                    Success = false,
                    Message = "Veri formatı hatası",
                    Errors = { $"{ex.PropertyName}: {ex.Message}" }
                };
            }
            catch (DomainException ex) // ✅ SONRA genel domain exception
            {
                _logger.LogWarning("Domain validation failed during scope creation: {Error}", ex.Message);

                return new ScopeOperationResult
                {
                    Success = false,
                    Message = "Domain validation hatası",
                    Errors = { ex.Message }
                };
            }
            catch (Exception ex) // ✅ EN SON beklenmeyen hatalar
            {
                _logger.LogError(ex, "Unexpected error during scope creation");

                return new ScopeOperationResult
                {
                    Success = false,
                    Message = "Beklenmedik hata oluştu",
                    Errors = { "Scope oluşturma işlemi başarısız" }
                };
            }
        }

        /// <summary>
        /// Update existing scope
        /// </summary>
        public async Task<ScopeOperationResult> UpdateScopeAsync(UpdateScopeCommand command)
        {
            _logger.LogInformation("Updating scope: {ScopeId}", command.Id);

            try
            {
                var scope = await _scopeRepository.GetByIdAsync(command.Id);
                if (scope == null)
                {
                    return new ScopeOperationResult
                    {
                        Success = false,
                        Message = "Scope bulunamadı",
                        Errors = { $"ID {command.Id} ile scope mevcut değil" }
                    };
                }

                // Update using domain method
                scope.Update(
                    name: command.Name,
                    subnet: command.Subnet,
                    rangeStart: command.RangeStart,
                    rangeEnd: command.RangeEnd,
                    description: command.Description,
                    isEnabled: command.IsEnabled,
                    leaseDuration: command.LeaseDuration
                );

                // Update additional properties
                if (command.DnsServer1 != null) scope.DnsServer1 = command.DnsServer1;
                if (command.DnsServer2 != null) scope.DnsServer2 = command.DnsServer2;
                if (command.DefaultGateway != null) scope.DefaultGateway = command.DefaultGateway;

                // Check for overlaps if IP range changed
                if (!string.IsNullOrEmpty(command.RangeStart) || !string.IsNullOrEmpty(command.RangeEnd))
                {
                    var existingScopes = await _scopeRepository.GetByServerIdAsync(scope.ServerId);
                    if (await _validationService.HasOverlapWithExistingScopesAsync(scope, existingScopes))
                    {
                        var overlapping = await _validationService.GetOverlappingScopesAsync(scope, existingScopes);
                        return new ScopeOperationResult
                        {
                            Success = false,
                            Message = "IP aralığı çakışması",
                            Errors = { $"Aşağıdaki scope'larla çakışma: {string.Join(", ", overlapping.Select(s => s.Name))}" }
                        };
                    }
                }

                var updatedScope = await _scopeRepository.UpdateAsync(scope);

                _logger.LogInformation("Scope updated successfully: {ScopeId} - {ScopeName}", updatedScope.Id, updatedScope.Name);

                return new ScopeOperationResult
                {
                    Success = true,
                    Message = "Scope başarıyla güncellendi",
                    Scope = MapToDto(updatedScope)
                };
            }
            catch (DomainException ex)
            {
                _logger.LogWarning("Domain validation failed during scope update: {Error}", ex.Message);
                return new ScopeOperationResult
                {
                    Success = false,
                    Message = "Domain validation hatası",
                    Errors = { ex.Message }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope update");
                return new ScopeOperationResult
                {
                    Success = false,
                    Message = "Beklenmedik hata oluştu",
                    Errors = { "Scope güncelleme işlemi başarısız" }
                };
            }
        }

        /// <summary>
        /// Delete scope
        /// </summary>
        public async Task<ScopeOperationResult> DeleteScopeAsync(int id, string deletedBy)
        {
            _logger.LogInformation("Deleting scope: {ScopeId} by {User}", id, deletedBy);

            try
            {
                var scope = await _scopeRepository.GetByIdWithDetailsAsync(id);
                if (scope == null)
                {
                    return new ScopeOperationResult
                    {
                        Success = false,
                        Message = "Scope bulunamadı",
                        Errors = { $"ID {id} ile scope mevcut değil" }
                    };
                }

                // Business rule: Check for active reservations or leases
                if (scope.Reservations.Any() || scope.Leases.Any(l => !l.IsExpired))
                {
                    return new ScopeOperationResult
                    {
                        Success = false,
                        Message = "Aktif kayıt bulunan scope silinemez",
                        Errors = {
                            $"Rezervasyon sayısı: {scope.Reservations.Count}",
                            $"Aktif kiralama sayısı: {scope.Leases.Count(l => !l.IsExpired)}"
                        },
                        Warnings = { "Önce tüm rezervasyonları ve kiralamaları temizleyin" }
                    };
                }

                await _scopeRepository.DeleteAsync(id);

                _logger.LogInformation("Scope deleted successfully: {ScopeId} - {ScopeName}", id, scope.Name);

                return new ScopeOperationResult
                {
                    Success = true,
                    Message = "Scope başarıyla silindi"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope deletion");
                return new ScopeOperationResult
                {
                    Success = false,
                    Message = "Beklenmedik hata oluştu",
                    Errors = { "Scope silme işlemi başarısız" }
                };
            }
        }

        /// <summary>
        /// Toggle scope enabled state
        /// </summary>
        public async Task<ScopeOperationResult> ToggleScopeStateAsync(int id, bool isEnabled, string modifiedBy)
        {
            _logger.LogInformation("Toggling scope state: {ScopeId} to {State} by {User}", id, isEnabled, modifiedBy);

            try
            {
                var scope = await _scopeRepository.GetByIdAsync(id);
                if (scope == null)
                {
                    return new ScopeOperationResult
                    {
                        Success = false,
                        Message = "Scope bulunamadı",
                        Errors = { $"ID {id} ile scope mevcut değil" }
                    };
                }

                scope.IsEnabled = isEnabled;
                scope.ScopeState = isEnabled ? "Active" : "Inactive";

                var updatedScope = await _scopeRepository.UpdateAsync(scope);

                return new ScopeOperationResult
                {
                    Success = true,
                    Message = $"Scope {(isEnabled ? "aktif edildi" : "deaktif edildi")}",
                    Scope = MapToDto(updatedScope)
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope state toggle");
                return new ScopeOperationResult
                {
                    Success = false,
                    Message = "Beklenmedik hata oluştu",
                    Errors = { "Scope durum değiştirme işlemi başarısız" }
                };
            }
        }

        /// <summary>
        /// Get available IP addresses in scope
        /// </summary>
        public async Task<IEnumerable<string>> GetAvailableIPAddressesAsync(int scopeId, int count = 10)
        {
            var scope = await _scopeRepository.GetByIdWithDetailsAsync(scopeId);
            if (scope == null) return new List<string>();

            // Implementation for finding available IPs
            // This is a complex algorithm - simplifie
            // Get available IP addresses (simplified implementation)
            var availableIPs = new List<string>();
            var reservedIPs = scope.Reservations.Select(r => r.IPAddress.Value).ToHashSet();
            var leasedIPs = scope.Leases.Where(l => !l.IsExpired).Select(l => l.IPAddress.Value).ToHashSet();
            var usedIPs = reservedIPs.Union(leasedIPs).ToHashSet();

            try
            {
                var startBytes = System.Net.IPAddress.Parse(scope.RangeStart.Value).GetAddressBytes();
                var endBytes = System.Net.IPAddress.Parse(scope.RangeEnd.Value).GetAddressBytes();
                var startUint = BitConverter.ToUInt32(startBytes.Reverse().ToArray(), 0);
                var endUint = BitConverter.ToUInt32(endBytes.Reverse().ToArray(), 0);

                for (var current = startUint; current <= endUint && availableIPs.Count < count; current++)
                {
                    var currentBytes = BitConverter.GetBytes(current).Reverse().ToArray();
                    var currentIP = new System.Net.IPAddress(currentBytes).ToString();

                    if (!usedIPs.Contains(currentIP))
                    {
                        availableIPs.Add(currentIP);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calculating available IPs for scope: {ScopeId}", scopeId);
            }

            return availableIPs;
        }

        /// <summary>
        /// Check if IP address is available
        /// </summary>
        public async Task<bool> IsIPAddressAvailableAsync(int scopeId, string ipAddress)
        {
            var scope = await _scopeRepository.GetByIdWithDetailsAsync(scopeId);
            if (scope == null) return false;

            // Check if IP is within scope range
            if (!scope.ContainsIPAddress(Domain.ValueObjects.IPAddress.Create(ipAddress)))
            {
                return false;
            }

            // Check if IP is already reserved
            var isReserved = scope.Reservations.Any(r => r.IPAddress.Value == ipAddress);
            if (isReserved) return false;

            // Check if IP is currently leased
            var isLeased = scope.Leases.Any(l => l.IPAddress.Value == ipAddress && !l.IsExpired);
            if (isLeased) return false;

            return true;
        }

        /// <summary>
        /// Validate scope configuration
        /// </summary>
        public async Task<ScopeOperationResult> ValidateScopeConfigurationAsync(CreateScopeCommand command)
        {
            var errors = new List<string>();
            var warnings = new List<string>();

            try
            {
                // Name uniqueness check
                var isNameUnique = await IsScopeNameUniqueAsync(command.Name, command.ServerId);
                if (!isNameUnique)
                {
                    errors.Add("Bu sunucuda aynı isimde scope zaten mevcut");
                }

                // IP overlap check
                var overlapping = await GetOverlappingScopesAsync(command.ServerId, command.RangeStart, command.RangeEnd);
                if (overlapping.Any())
                {
                    errors.Add($"IP aralığı şu scope'larla çakışıyor: {string.Join(", ", overlapping.Select(s => s.Name))}");
                }

                // Validate IP range size
                try
                {
                    var startBytes = System.Net.IPAddress.Parse(command.RangeStart).GetAddressBytes();
                    var endBytes = System.Net.IPAddress.Parse(command.RangeEnd).GetAddressBytes();
                    var startUint = BitConverter.ToUInt32(startBytes.Reverse().ToArray(), 0);
                    var endUint = BitConverter.ToUInt32(endBytes.Reverse().ToArray(), 0);
                    var ipCount = endUint - startUint + 1;

                    if (ipCount < 10)
                    {
                        warnings.Add("IP aralığı çok küçük (10'dan az IP). Büyük ağlar için yetersiz olabilir.");
                    }
                    else if (ipCount > 1000)
                    {
                        warnings.Add("IP aralığı çok büyük (1000'den fazla IP). Yönetimi zorlaşabilir.");
                    }
                }
                catch
                {
                    errors.Add("IP aralığı hesaplama hatası");
                }

                // Lease duration validation
                if (command.LeaseDuration < 1 || command.LeaseDuration > 365)
                {
                    errors.Add("Lease süresi 1-365 gün arasında olmalıdır");
                }

                return new ScopeOperationResult
                {
                    Success = !errors.Any(),
                    Message = errors.Any() ? "Validation hataları bulundu" : "Validation başarılı",
                    Errors = errors,
                    Warnings = warnings
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during scope validation");
                return new ScopeOperationResult
                {
                    Success = false,
                    Message = "Validation sırasında hata oluştu",
                    Errors = { ex.Message }
                };
            }
        }

        /// <summary>
        /// Map Scope entity to ScopeDto
        /// </summary>
        private ScopeDto MapToDto(Scope scope)
        {
            return new ScopeDto
            {
                Id = scope.Id,
                ServerId = scope.ServerId,
                Name = scope.Name,
                Subnet = scope.Subnet,
                RangeStart = scope.RangeStart.Value,
                RangeEnd = scope.RangeEnd.Value,
                Description = scope.Description,
                IsEnabled = scope.IsEnabled,
                ScopeState = scope.ScopeState,
                LeaseDuration = scope.LeaseDuration,
                DnsServer1 = scope.DnsServer1,
                DnsServer2 = scope.DnsServer2,
                DefaultGateway = scope.DefaultGateway,
                CreatedAt = scope.CreatedAt,
                LastSyncAt = scope.LastSyncAt,
                Server = new DhcpServerDto
                {
                    Id = scope.Server.Id,
                    Name = scope.Server.Name,
                    HostName = scope.Server.HostName,
                    Description = scope.Server.Description,
                    IsActive = scope.Server.IsActive
                },
                TotalIPCount = scope.TotalIPCount,
                UsedIPCount = scope.UsedIPCount,
                AvailableIPCount = scope.AvailableIPCount,
                UtilizationPercentage = scope.UtilizationPercentage,
                IsHighlyUtilized = scope.IsHighlyUtilized,
                ReservationCount = scope.Reservations.Count,
                ActiveLeaseCount = scope.Leases.Count(l => !l.IsExpired)
            };
        }

        /// <summary>
        /// Map Scope entity to ScopeListDto
        /// </summary>
        private ScopeListDto MapToListDto(Scope scope)
        {
            return new ScopeListDto
            {
                Id = scope.Id,
                Name = scope.Name,
                Subnet = scope.Subnet,
                RangeStart = scope.RangeStart.Value,
                RangeEnd = scope.RangeEnd.Value,
                IsEnabled = scope.IsEnabled,
                ScopeState = scope.ScopeState,
                CreatedAt = scope.CreatedAt,
                ServerName = scope.Server.Name,
                TotalIPCount = scope.TotalIPCount,
                UtilizationPercentage = scope.UtilizationPercentage,
                IsHighlyUtilized = scope.IsHighlyUtilized
            };
        }
    }
}