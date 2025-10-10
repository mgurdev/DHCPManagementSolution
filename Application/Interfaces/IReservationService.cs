using Application.DTOs;

namespace Application.Interfaces
{
    /// <summary>
    /// Reservation management service interface
    /// CQRS pattern: Commands ve Queries ayrı
    /// </summary>
    public interface IReservationService
    {
        // Queries (Read Operations)
        Task<IEnumerable<ReservationListDto>> GetAllReservationsAsync();
        Task<IEnumerable<ReservationListDto>> GetReservationsByScopeAsync(int scopeId);
        Task<IEnumerable<ReservationListDto>> GetReservationsByServerAsync(int serverId);
        Task<ReservationDto?> GetReservationByIdAsync(int id);
        Task<ReservationDto?> GetReservationByIPAsync(int scopeId, string ipAddress);
        Task<ReservationDto?> GetReservationByMACAsync(int scopeId, string macAddress);
        Task<IEnumerable<ReservationListDto>> SearchReservationsAsync(string searchTerm);
        Task<IEnumerable<ReservationListDto>> GetConflictedReservationsAsync();
        Task<IEnumerable<ReservationListDto>> GetRecentlyActiveReservationsAsync(int days = 7);

        // Commands (Write Operations)  
        Task<ReservationOperationResult> CreateReservationAsync(CreateReservationCommand command);
        Task<ReservationOperationResult> UpdateReservationAsync(UpdateReservationCommand command);
        Task<ReservationOperationResult> DeleteReservationAsync(int id, string deletedBy);
        Task<ReservationOperationResult> ToggleReservationStateAsync(int id, bool isActive, string modifiedBy);

        // Business Operations
        Task<ReservationValidationResult> ValidateReservationAsync(CreateReservationCommand command);
        Task<ReservationOperationResult> CloneReservationAsync(int sourceId, string newIPAddress, string clonedBy);
        Task<string?> SuggestNextAvailableIPAsync(int scopeId);
        Task<bool> IsIPAddressAvailableForReservationAsync(int scopeId, string ipAddress, int? excludeReservationId = null);
        Task<bool> IsMACAddressAvailableForReservationAsync(int scopeId, string macAddress, int? excludeReservationId = null);

        // Conflict Resolution
        Task<IEnumerable<ReservationDto>> FindConflictingReservationsAsync(int reservationId);
        Task<ReservationOperationResult> ResolveConflictAsync(int reservationId, string resolutionAction, string resolvedBy);

    }
}