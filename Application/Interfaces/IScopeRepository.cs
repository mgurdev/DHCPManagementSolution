using Domain.Entities;

namespace Application.Interfaces
{
    /// <summary>
    /// Scope repository interface - data access abstraction
    /// </summary>
    public interface IScopeRepository
    {
        // Basic CRUD
        Task<IEnumerable<Scope>> GetAllAsync();
        Task<IEnumerable<Scope>> GetByServerIdAsync(int serverId);
        Task<Scope?> GetByIdAsync(int id);
        Task<Scope?> GetByIdWithDetailsAsync(int id);
        Task<Scope> AddAsync(Scope scope);
        Task<Scope> UpdateAsync(Scope scope);
        Task DeleteAsync(int id);

        // Query operations
        Task<IEnumerable<Scope>> SearchAsync(string searchTerm);
        Task<bool> ExistsByNameAsync(string name, int serverId, int? excludeId = null);
        Task<IEnumerable<Scope>> GetOverlappingAsync(int serverId, string rangeStart, string rangeEnd, int? excludeId = null);

        // Business queries
        Task<IEnumerable<Scope>> GetHighUtilizationScopesAsync(double threshold = 90.0);
        Task<IEnumerable<Scope>> GetScopesByStateAsync(string state);
        Task<int> GetTotalScopeCountByServerAsync(int serverId);
    }
}