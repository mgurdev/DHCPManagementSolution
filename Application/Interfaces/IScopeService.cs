using Application.DTOs;

namespace Application.Interfaces
{
    /// <summary>
    /// Scope management service interface
    /// CQRS pattern: Commands ve Queries ayrı
    /// </summary>
    public interface IScopeService
    {
        // Queries (Read Operations)
        Task<IEnumerable<ScopeListDto>> GetAllScopesAsync();
        Task<IEnumerable<ScopeListDto>> GetScopesByServerAsync(int serverId);
        Task<ScopeDto?> GetScopeByIdAsync(int id);
        Task<IEnumerable<ScopeListDto>> SearchScopesAsync(string searchTerm);
        Task<bool> IsScopeNameUniqueAsync(string name, int serverId, int? excludeId = null);
        Task<IEnumerable<ScopeListDto>> GetOverlappingScopesAsync(int serverId, string rangeStart, string rangeEnd, int? excludeId = null);

        // Commands (Write Operations)
        Task<ScopeOperationResult> CreateScopeAsync(CreateScopeCommand command);
        Task<ScopeOperationResult> UpdateScopeAsync(UpdateScopeCommand command);
        Task<ScopeOperationResult> DeleteScopeAsync(int id, string deletedBy);
        Task<ScopeOperationResult> ToggleScopeStateAsync(int id, bool isEnabled, string modifiedBy);

        // Business Operations
        Task<IEnumerable<string>> GetAvailableIPAddressesAsync(int scopeId, int count = 10);
        Task<bool> IsIPAddressAvailableAsync(int scopeId, string ipAddress);
        Task<ScopeOperationResult> ValidateScopeConfigurationAsync(CreateScopeCommand command);
    }
}