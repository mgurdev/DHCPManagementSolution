using Application.DTOs;
using Application.Interfaces;
using Common.Exceptions;
using Domain.Entities;
using Domain.Services;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;

namespace Infrastructure.Services
{
    /// <summary>
    /// Reservation service implementation - business logic orchestration
    /// </summary>
    public class ReservationService : IReservationService
    {
        private readonly IReservationRepository _reservationRepository;
        private readonly IScopeRepository _scopeRepository;
        private readonly IReservationValidationService _validationService;
        private readonly ILogger<ReservationService> _logger;

        public ReservationService(
            IReservationRepository reservationRepository,
            IScopeRepository scopeRepository,
            IReservationValidationService validationService,
            ILogger<ReservationService> logger)
        {
            _reservationRepository = reservationRepository;
            _scopeRepository = scopeRepository;
            _validationService = validationService;
            _logger = logger;
        }

        #region Queries (Read Operations)

        /// <summary>
        /// Get all reservations
        /// </summary>
        public async Task<IEnumerable<ReservationListDto>> GetAllReservationsAsync()
        {
            _logger.LogInformation("Retrieving all reservations");

            var reservations = await _reservationRepository.GetAllAsync();

            return reservations.Select(MapToListDto);
        }

        /// <summary>
        /// Get reservations by scope
        /// </summary>
        public async Task<IEnumerable<ReservationListDto>> GetReservationsByScopeAsync(int scopeId)
        {
            _logger.LogInformation("Retrieving reservations for scope: {ScopeId}", scopeId);

            var reservations = await _reservationRepository.GetByScopeIdAsync(scopeId);

            return reservations.Select(MapToListDto);
        }

        /// <summary>
        /// Get reservations by server
        /// </summary>
        public async Task<IEnumerable<ReservationListDto>> GetReservationsByServerAsync(int serverId)
        {
            _logger.LogInformation("Retrieving reservations for server: {ServerId}", serverId);

            var reservations = await _reservationRepository.GetByServerIdAsync(serverId);

            return reservations.Select(MapToListDto);
        }

        /// <summary>
        /// Get reservation by ID with full details
        /// </summary>
        public async Task<ReservationDto?> GetReservationByIdAsync(int id)
        {
            _logger.LogInformation("Retrieving reservation: {ReservationId}", id);

            var reservation = await _reservationRepository.GetByIdWithDetailsAsync(id);

            if (reservation == null) return null;

            // Check for conflicts
            var activeLeases = reservation.Scope.Leases.Where(l => !l.IsExpired).ToList();
            reservation.CheckForLeaseConflicts(activeLeases);

            return MapToDto(reservation);
        }

        /// <summary>
        /// Get reservation by IP address
        /// </summary>
        public async Task<ReservationDto?> GetReservationByIPAsync(int scopeId, string ipAddress)
        {
            _logger.LogInformation("Retrieving reservation by IP: {ScopeId}/{IPAddress}", scopeId, ipAddress);

            var reservation = await _reservationRepository.GetByIPAddressAsync(scopeId, ipAddress);

            return reservation != null ? MapToDto(reservation) : null;
        }

        /// <summary>
        /// Get reservation by MAC address
        /// </summary>
        public async Task<ReservationDto?> GetReservationByMACAsync(int scopeId, string macAddress)
        {
            _logger.LogInformation("Retrieving reservation by MAC: {ScopeId}/{MACAddress}", scopeId, macAddress);

            var reservation = await _reservationRepository.GetByMACAddressAsync(scopeId, macAddress);

            return reservation != null ? MapToDto(reservation) : null;
        }

        /// <summary>
        /// Search reservations
        /// </summary>
        public async Task<IEnumerable<ReservationListDto>> SearchReservationsAsync(string searchTerm)
        {
            _logger.LogInformation("Searching reservations with term: {SearchTerm}", searchTerm);

            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                return await GetAllReservationsAsync();
            }

            var reservations = await _reservationRepository.SearchAsync(searchTerm);

            return reservations.Select(MapToListDto);
        }

        /// <summary>
        /// Get conflicted reservations
        /// </summary>
        public async Task<IEnumerable<ReservationListDto>> GetConflictedReservationsAsync()
        {
            _logger.LogInformation("Retrieving conflicted reservations");

            // Get all reservations and check for conflicts
            var allReservations = await _reservationRepository.GetAllAsync();
            var conflictedReservations = new List<Reservation>();

            foreach (var reservation in allReservations)
            {
                var activeLeases = reservation.Scope.Leases?.Where(l => !l.IsExpired).ToList() ?? new List<Lease>();
                reservation.CheckForLeaseConflicts(activeLeases);

                if (reservation.IsConflicted)
                {
                    conflictedReservations.Add(reservation);
                }
            }

            return conflictedReservations.Select(MapToListDto);
        }

        /// <summary>
        /// Get recently active reservations
        /// </summary>
        public async Task<IEnumerable<ReservationListDto>> GetRecentlyActiveReservationsAsync(int days = 7)
        {
            _logger.LogInformation("Retrieving recently active reservations (last {Days} days)", days);

            var since = DateTime.UtcNow.AddDays(-days);
            var reservations = await _reservationRepository.GetRecentlyActiveAsync(since);

            return reservations.Select(MapToListDto);
        }

        #endregion

        #region Commands (Write Operations)

        /// <summary>
        /// Create new reservation
        /// </summary>
        public async Task<ReservationOperationResult> CreateReservationAsync(CreateReservationCommand command)
        {
            _logger.LogInformation("Creating reservation: {IPAddress}/{MACAddress} by {User}",
                command.IPAddress, command.MACAddress, command.CreatedBy);

            try
            {
                // Get scope with details
                var scope = await _scopeRepository.GetByIdWithDetailsAsync(command.ScopeId);
                if (scope == null)
                {
                    return new ReservationOperationResult
                    {
                        Success = false,
                        Message = "Scope bulunamadı",
                        Errors = { $"ID {command.ScopeId} ile scope mevcut değil" }
                    };
                }

                // Create reservation using domain factory
                var reservation = Reservation.Create(
                    scopeId: command.ScopeId,
                    ipAddress: command.IPAddress,
                    macAddress: command.MACAddress,
                    hostName: command.HostName,
                    description: command.Description,
                    createdBy: command.CreatedBy,
                    reservationType: command.ReservationType,
                    clientType: command.ClientType
                );

                // Set additional properties
                reservation.SetClassInformation(command.VendorClass, command.UserClass);
                if (!command.IsActive) reservation.IsActive = false;

                // Comprehensive validation
                var validationResult = await ValidateReservationInternalAsync(reservation, scope);

                if (!validationResult.IsValid)
                {
                    return new ReservationOperationResult
                    {
                        Success = false,
                        Message = "Rezervasyon validation hatası",
                        Errors = validationResult.Errors,
                        Warnings = validationResult.Warnings,
                        ConflictDetails = validationResult.ConflictDetails,
                        SuggestedAlternativeIP = validationResult.SuggestedAlternativeIP
                    };
                }

                // Check if user wants to proceed despite warnings
                if (validationResult.Warnings.Any() && !command.IgnoreConflicts)
                {
                    return new ReservationOperationResult
                    {
                        Success = false,
                        Message = "Uyarılar mevcut - onay gerekli",
                        Warnings = validationResult.Warnings,
                        ConflictDetails = validationResult.ConflictDetails,
                        SuggestedAlternativeIP = validationResult.SuggestedAlternativeIP
                    };
                }

                // Save to database
                var savedReservation = await _reservationRepository.AddAsync(reservation);

                _logger.LogInformation("Reservation created successfully: {ReservationId} - {IPAddress}/{MACAddress}",
                    savedReservation.Id, savedReservation.IPAddress.Value, savedReservation.MACAddress.Value);

                var result = new ReservationOperationResult
                {
                    Success = true,
                    Message = "Rezervasyon başarıyla oluşturuldu",
                    Reservation = MapToDto(savedReservation),
                    Warnings = validationResult.Warnings
                };

                return result;
            }
            catch (ValueObjectValidationException ex)
            {
                _logger.LogWarning("ValueObject validation failed: {Error}", ex.Message);
                return new ReservationOperationResult
                {
                    Success = false,
                    Message = "Veri formatı hatası",
                    Errors = { ex.Message }
                };
            }
            catch (DomainException ex)
            {
                _logger.LogWarning("Domain validation failed: {Error}", ex.Message);
                return new ReservationOperationResult
                {
                    Success = false,
                    Message = "Domain validation hatası",
                    Errors = { ex.Message }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during reservation creation");
                return new ReservationOperationResult
                {
                    Success = false,
                    Message = "Beklenmedik hata oluştu",
                    Errors = { "Rezervasyon oluşturma işlemi başarısız" }
                };
            }
        }

        /// <summary>
        /// Update existing reservation
        /// </summary>
        public async Task<ReservationOperationResult> UpdateReservationAsync(UpdateReservationCommand command)
        {
            _logger.LogInformation("Updating reservation: {ReservationId} by {User}",
                command.Id, command.ModifiedBy);

            try
            {
                var reservation = await _reservationRepository.GetByIdWithDetailsAsync(command.Id);
                if (reservation == null)
                {
                    return new ReservationOperationResult
                    {
                        Success = false,
                        Message = "Rezervasyon bulunamadı",
                        Errors = { $"ID {command.Id} ile rezervasyon mevcut değil" }
                    };
                }

                // Update using domain method
                reservation.Update(
                    ipAddress: command.IPAddress,
                    macAddress: command.MACAddress,
                    hostName: command.HostName,
                    description: command.Description,
                    reservationType: command.ReservationType,
                    clientType: command.ClientType,
                    isActive: command.IsActive,
                    modifiedBy: command.ModifiedBy
                );

                // Update additional properties
                if (command.VendorClass != null || command.UserClass != null)
                {
                    reservation.SetClassInformation(command.VendorClass, command.UserClass);
                }

                // Validate if critical properties changed
                if (!string.IsNullOrEmpty(command.IPAddress) || !string.IsNullOrEmpty(command.MACAddress))
                {
                    var validationResult = await ValidateReservationInternalAsync(reservation, reservation.Scope);

                    if (!validationResult.IsValid)
                    {
                        return new ReservationOperationResult
                        {
                            Success = false,
                            Message = "Rezervasyon validation hatası",
                            Errors = validationResult.Errors,
                            Warnings = validationResult.Warnings,
                            ConflictDetails = validationResult.ConflictDetails
                        };
                    }

                    if (validationResult.Warnings.Any() && !command.IgnoreConflicts)
                    {
                        return new ReservationOperationResult
                        {
                            Success = false,
                            Message = "Uyarılar mevcut - onay gerekli",
                            Warnings = validationResult.Warnings,
                            ConflictDetails = validationResult.ConflictDetails
                        };
                    }
                }

                var updatedReservation = await _reservationRepository.UpdateAsync(reservation);

                _logger.LogInformation("Reservation updated successfully: {ReservationId} - {IPAddress}/{MACAddress}",
                    updatedReservation.Id, updatedReservation.IPAddress.Value, updatedReservation.MACAddress.Value);

                return new ReservationOperationResult
                {
                    Success = true,
                    Message = "Rezervasyon başarıyla güncellendi",
                    Reservation = MapToDto(updatedReservation)
                };
            }
            catch (DomainException ex)
            {
                _logger.LogWarning("Domain validation failed during reservation update: {Error}", ex.Message);
                return new ReservationOperationResult
                {
                    Success = false,
                    Message = "Domain validation hatası",
                    Errors = { ex.Message }
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during reservation update");
                return new ReservationOperationResult
                {
                    Success = false,
                    Message = "Beklenmedik hata oluştu",
                    Errors = { "Rezervasyon güncelleme işlemi başarısız" }
                };
            }
        }

        /// <summary>
        /// Delete reservation
        /// </summary>
        public async Task<ReservationOperationResult> DeleteReservationAsync(int id, string deletedBy)
        {
            _logger.LogInformation("Deleting reservation: {ReservationId} by {User}", id, deletedBy);

            try
            {
                var reservation = await _reservationRepository.GetByIdAsync(id);
                if (reservation == null)
                {
                    return new ReservationOperationResult
                    {
                        Success = false,
                        Message = "Rezervasyon bulunamadı",
                        Errors = { $"ID {id} ile rezervasyon mevcut değil" }
                    };
                }

                await _reservationRepository.DeleteAsync(id);

                _logger.LogInformation("Reservation deleted successfully: {ReservationId} - {IPAddress}/{MACAddress}",
                    id, reservation.IPAddress.Value, reservation.MACAddress.Value);

                return new ReservationOperationResult
                {
                    Success = true,
                    Message = "Rezervasyon başarıyla silindi"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during reservation deletion");
                return new ReservationOperationResult
                {
                    Success = false,
                    Message = "Beklenmedik hata oluştu",
                    Errors = { "Rezervasyon silme işlemi başarısız" }
                };
            }
        }

        /// <summary>
        /// Toggle reservation active state
        /// </summary>
        public async Task<ReservationOperationResult> ToggleReservationStateAsync(int id, bool isActive, string modifiedBy)
        {
            _logger.LogInformation("Toggling reservation state: {ReservationId} to {State} by {User}",
                id, isActive, modifiedBy);

            try
            {
                var reservation = await _reservationRepository.GetByIdAsync(id);
                if (reservation == null)
                {
                    return new ReservationOperationResult
                    {
                        Success = false,
                        Message = "Rezervasyon bulunamadı",
                        Errors = { $"ID {id} ile rezervasyon mevcut değil" }
                    };
                }

                reservation.IsActive = isActive;
                reservation.LastModifiedBy = modifiedBy;
                reservation.LastModifiedAt = DateTime.UtcNow;

                var updatedReservation = await _reservationRepository.UpdateAsync(reservation);

                return new ReservationOperationResult
                {
                    Success = true,
                    Message = $"Rezervasyon {(isActive ? "aktif edildi" : "deaktif edildi")}",
                    Reservation = MapToDto(updatedReservation)
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during reservation state toggle");
                return new ReservationOperationResult
                {
                    Success = false,
                    Message = "Beklenmedik hata oluştu",
                    Errors = { "Rezervasyon durum değiştirme işlemi başarısız" }
                };
            }
        }

        #endregion

        #region Business Operations

        /// <summary>
        /// Validate reservation configuration
        /// </summary>
        public async Task<ReservationValidationResult> ValidateReservationAsync(CreateReservationCommand command)
        {
            try
            {
                var scope = await _scopeRepository.GetByIdWithDetailsAsync(command.ScopeId);
                if (scope == null)
                {
                    return new ReservationValidationResult
                    {
                        IsValid = false,
                        Errors = { "Scope bulunamadı" }
                    };
                }

                var reservation = Reservation.Create(
                    command.ScopeId,
                    command.IPAddress,
                    command.MACAddress,
                    command.HostName,
                    command.Description,
                    command.CreatedBy,
                    command.ReservationType,
                    command.ClientType
                );

                return await ValidateReservationInternalAsync(reservation, scope);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during reservation validation");
                return new ReservationValidationResult
                {
                    IsValid = false,
                    Errors = { $"Validation sırasında hata: {ex.Message}" }
                };
            }
        }

        /// <summary>
        /// Clone existing reservation with new IP
        /// </summary>
        public async Task<ReservationOperationResult> CloneReservationAsync(int sourceId, string newIPAddress, string clonedBy)
        {
            _logger.LogInformation("Cloning reservation: {SourceId} to {NewIP} by {User}",
                sourceId, newIPAddress, clonedBy);

            try
            {
                var sourceReservation = await _reservationRepository.GetByIdAsync(sourceId);
                if (sourceReservation == null)
                {
                    return new ReservationOperationResult
                    {
                        Success = false,
                        Message = "Kaynak rezervasyon bulunamadı",
                        Errors = { $"ID {sourceId} ile rezervasyon mevcut değil" }
                    };
                }

                var clonedReservation = sourceReservation.Clone();
                clonedReservation.IPAddress = Domain.ValueObjects.IPAddress.Create(newIPAddress);
                clonedReservation.HostName = $"{sourceReservation.HostName}-CLONE";
                clonedReservation.Description = $"Cloned from {sourceReservation.GetSummary()}";
                clonedReservation.CreatedBy = clonedBy;
                clonedReservation.CreatedAt = DateTime.UtcNow;

                var command = new CreateReservationCommand
                {
                    ScopeId = clonedReservation.ScopeId,
                    IPAddress = clonedReservation.IPAddress.Value,
                    MACAddress = clonedReservation.MACAddress.Value,
                    HostName = clonedReservation.HostName,
                    Description = clonedReservation.Description,
                    ReservationType = clonedReservation.ReservationType,
                    ClientType = clonedReservation.ClientType,
                    VendorClass = clonedReservation.VendorClass,
                    UserClass = clonedReservation.UserClass,
                    CreatedBy = clonedBy
                };

                return await CreateReservationAsync(command);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during reservation cloning");
                return new ReservationOperationResult
                {
                    Success = false,
                    Message = "Klonlama işlemi başarısız",
                    Errors = { ex.Message }
                };
            }
        }

        /// <summary>
        /// Suggest next available IP in scope
        /// </summary>
        public async Task<string?> SuggestNextAvailableIPAsync(int scopeId)
        {
            try
            {
                var scope = await _scopeRepository.GetByIdWithDetailsAsync(scopeId);
                if (scope == null) return null;

                var existingReservations = await _reservationRepository.GetByScopeIdAsync(scopeId);
                var activeLeases = scope.Leases.Where(l => !l.IsExpired).ToList();

                var dummyReservation = new Reservation { ScopeId = scopeId };

                return await _validationService.SuggestAlternativeIPAsync(
                    dummyReservation, scope, existingReservations, activeLeases);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error suggesting next available IP for scope: {ScopeId}", scopeId);
                return null;
            }
        }

        /// <summary>
        /// Check if IP address is available for reservation
        /// </summary>
        public async Task<bool> IsIPAddressAvailableForReservationAsync(int scopeId, string ipAddress, int? excludeReservationId = null)
        {
            try
            {
                // Check reservation conflicts
                var existsInReservations = await _reservationRepository.ExistsByIPAsync(scopeId, ipAddress, excludeReservationId);
                if (existsInReservations) return false;

                // Check lease conflicts (if scope has lease data)
                var scope = await _scopeRepository.GetByIdWithDetailsAsync(scopeId);
                if (scope != null)
                {
                    var activeLease = scope.Leases.Any(l => l.IPAddress.Value == ipAddress && !l.IsExpired);
                    if (activeLease) return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking IP availability: {ScopeId}/{IPAddress}", scopeId, ipAddress);
                return false;
            }
        }

        /// <summary>
        /// Check if MAC address is available for reservation
        /// </summary>
        public async Task<bool> IsMACAddressAvailableForReservationAsync(int scopeId, string macAddress, int? excludeReservationId = null)
        {
            try
            {
                // Check reservation conflicts
                var existsInReservations = await _reservationRepository.ExistsByMACAsync(scopeId, macAddress, excludeReservationId);
                if (existsInReservations) return false;

                // Check lease conflicts (if scope has lease data)
                var scope = await _scopeRepository.GetByIdWithDetailsAsync(scopeId);
                if (scope != null)
                {
                    var activeLease = scope.Leases.Any(l => l.MACAddress.Value == macAddress && !l.IsExpired);
                    if (activeLease) return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking MAC availability: {ScopeId}/{MACAddress}", scopeId, macAddress);
                return false;
            }
        }

        /// <summary>
        /// Find conflicting reservations
        /// </summary>
        public async Task<IEnumerable<ReservationDto>> FindConflictingReservationsAsync(int reservationId)
        {
            try
            {
                var reservation = await _reservationRepository.GetByIdWithDetailsAsync(reservationId);
                if (reservation == null) return new List<ReservationDto>();

                var allReservations = await _reservationRepository.GetByServerIdAsync(reservation.Scope.ServerId);
                var conflicts = await _validationService.FindConflictsAcrossServerAsync(
                    reservation, reservation.Scope.ServerId, allReservations);

                return conflicts.Select(MapToDto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error finding conflicting reservations for: {ReservationId}", reservationId);
                return new List<ReservationDto>();
            }
        }

        /// <summary>
        /// Resolve reservation conflict
        /// </summary>
        public async Task<ReservationOperationResult> ResolveConflictAsync(int reservationId, string resolutionAction, string resolvedBy)
        {
            _logger.LogInformation("Resolving conflict for reservation: {ReservationId} with action: {Action} by {User}",
                reservationId, resolutionAction, resolvedBy);

            try
            {
                var reservation = await _reservationRepository.GetByIdAsync(reservationId);
                if (reservation == null)
                {
                    return new ReservationOperationResult
                    {
                        Success = false,
                        Message = "Rezervasyon bulunamadı",
                        Errors = { $"ID {reservationId} ile rezervasyon mevcut değil" }
                    };
                }

                switch (resolutionAction.ToLower())
                {
                    case "disable":
                        return await ToggleReservationStateAsync(reservationId, false, resolvedBy);

                    case "delete":
                        return await DeleteReservationAsync(reservationId, resolvedBy);

                    case "reassign":
                        var newIP = await SuggestNextAvailableIPAsync(reservation.ScopeId);
                        if (newIP == null)
                        {
                            return new ReservationOperationResult
                            {
                                Success = false,
                                Message = "Alternatif IP adresi bulunamadı",
                                Errors = { "Scope'ta kullanılabilir IP adresi yok" }
                            };
                        }

                        var updateCommand = new UpdateReservationCommand
                        {
                            Id = reservationId,
                            IPAddress = newIP,
                            ModifiedBy = resolvedBy,
                            IgnoreConflicts = true
                        };

                        return await UpdateReservationAsync(updateCommand);

                    default:
                        return new ReservationOperationResult
                        {
                            Success = false,
                            Message = "Geçersiz çözüm aksiyonu",
                            Errors = { $"Desteklenmeyen aksiyon: {resolutionAction}" }
                        };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error resolving conflict for reservation: {ReservationId}", reservationId);
                return new ReservationOperationResult
                {
                    Success = false,
                    Message = "Çakışma çözümü başarısız",
                    Errors = { ex.Message }
                };
            }
        }

        #endregion

        #region Private Helper Methods

        /// <summary>
        /// Internal validation method
        /// </summary>
        private async Task<ReservationValidationResult> ValidateReservationInternalAsync(Reservation reservation, Scope scope)
        {
            var existingReservations = await _reservationRepository.GetByScopeIdAsync(scope.Id);
            var activeLeases = scope.Leases?.Where(l => !l.IsExpired).ToList() ?? new List<Lease>();

            var (isValid, errors, warnings) = await _validationService.ValidateReservationAsync(
                reservation, scope, existingReservations, activeLeases);

            var result = new ReservationValidationResult
            {
                IsValid = isValid,
                Errors = errors,
                Warnings = warnings,
                ConflictDetails = reservation.ConflictReasons,
                CanProceedWithWarnings = isValid || (errors.Count == 0 && warnings.Any())
            };

            // Suggest alternative IP if there are conflicts
            if (!isValid && errors.Any(e => e.Contains("çakış") || e.Contains("rezerve")))
            {
                result.SuggestedAlternativeIP = await _validationService.SuggestAlternativeIPAsync(
                    reservation, scope, existingReservations, activeLeases);
            }

            return result;
        }

        /// <summary>
        /// Map Reservation entity to ReservationDto
        /// </summary>
        private ReservationDto MapToDto(Reservation reservation)
        {
            return new ReservationDto
            {
                Id = reservation.Id,
                ScopeId = reservation.ScopeId,
                IPAddress = reservation.IPAddress.Value,
                MACAddress = reservation.MACAddress.Value,
                HostName = reservation.HostName,
                Description = reservation.Description,
                CreatedBy = reservation.CreatedBy,
                CreatedAt = reservation.CreatedAt,
                LastModifiedAt = reservation.LastModifiedAt,
                LastModifiedBy = reservation.LastModifiedBy,
                ReservationType = reservation.ReservationType,
                ClientType = reservation.ClientType,
                IsActive = reservation.IsActive,
                LastSeenAt = reservation.LastSeenAt,
                VendorClass = reservation.VendorClass,
                UserClass = reservation.UserClass,
                Scope = new ScopeBasicDto
                {
                    Id = reservation.Scope.Id,
                    Name = reservation.Scope.Name,
                    Subnet = reservation.Scope.Subnet,
                    RangeStart = reservation.Scope.RangeStart.Value,
                    RangeEnd = reservation.Scope.RangeEnd.Value,
                    ServerName = reservation.Scope.Server.Name,
                    IsEnabled = reservation.Scope.IsEnabled
                },
                IsRecentlyActive = reservation.IsRecentlyActive,
                DisplayName = reservation.DisplayName,
                IsConflicted = reservation.IsConflicted,
                ConflictReasons = reservation.ConflictReasons,
                IsInScopeRange = reservation.Scope.ContainsIPAddress(reservation.IPAddress),
                Status = GetReservationStatus(reservation)
            };
        }

        /// <summary>
        /// Map Reservation entity to ReservationListDto
        /// </summary>
        private ReservationListDto MapToListDto(Reservation reservation)
        {
            return new ReservationListDto
            {
                Id = reservation.Id,
                IPAddress = reservation.IPAddress.Value,
                MACAddress = reservation.MACAddress.Value,
                HostName = reservation.HostName,
                Description = reservation.Description,
                ReservationType = reservation.ReservationType,
                IsActive = reservation.IsActive,
                CreatedAt = reservation.CreatedAt,
                LastSeenAt = reservation.LastSeenAt,
                ScopeName = reservation.Scope.Name,
                ServerName = reservation.Scope.Server.Name,
                IsRecentlyActive = reservation.IsRecentlyActive,
                IsConflicted = reservation.IsConflicted,
                Status = GetReservationStatus(reservation)
            };
        }

        /// <summary>
        /// Determine reservation status
        /// </summary>
        private string GetReservationStatus(Reservation reservation)
        {
            if (!reservation.IsActive) return "Inactive";
            if (reservation.IsConflicted) return "Conflicted";
            if (reservation.IsRecentlyActive) return "Recently Active";
            return "Active";
        }

        #endregion
    }
}