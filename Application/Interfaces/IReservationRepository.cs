using Domain.Entities;

namespace Application.Interfaces
{
    /// <summary>
    /// Reservation repository interface - data access abstraction
    /// </summary>
    public interface IReservationRepository
    {
        // Basic CRUD
        Task<IEnumerable<Reservation>> GetAllAsync();
        Task<IEnumerable<Reservation>> GetByScopeIdAsync(int scopeId);
        Task<IEnumerable<Reservation>> GetByServerIdAsync(int serverId);
        Task<Reservation?> GetByIdAsync(int id);
        Task<Reservation?> GetByIdWithDetailsAsync(int id);
        Task<Reservation> AddAsync(Reservation reservation);
        Task<Reservation> UpdateAsync(Reservation reservation);
        Task DeleteAsync(int id);

        // Query operations
        Task<Reservation?> GetByIPAddressAsync(int scopeId, string ipAddress);
        Task<Reservation?> GetByMACAddressAsync(int scopeId, string macAddress);
        Task<IEnumerable<Reservation>> SearchAsync(string searchTerm);
        Task<bool> ExistsByIPAsync(int scopeId, string ipAddress, int? excludeId = null);
        Task<bool> ExistsByMACAsync(int scopeId, string macAddress, int? excludeId = null);

        // Business queries
        Task<IEnumerable<Reservation>> GetConflictedReservationsAsync();
        Task<IEnumerable<Reservation>> GetRecentlyActiveAsync(DateTime since);
        Task<IEnumerable<Reservation>> GetByHostNameAsync(string hostName);
        Task<int> GetCountByScopeAsync(int scopeId);
        Task<int> GetCountByServerAsync(int serverId);

        // Advanced queries
        Task<IEnumerable<Reservation>> GetReservationsWithinIPRangeAsync(int scopeId, string startIP, string endIP);
        Task<IEnumerable<Reservation>> GetReservationsByTypeAsync(string reservationType);
        Task<IEnumerable<Reservation>> GetInactiveReservationsAsync();
    }
}