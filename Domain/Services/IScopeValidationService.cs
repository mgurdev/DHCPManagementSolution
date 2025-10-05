using Domain.Entities;

namespace Domain.Services
{
    /// <summary>
    /// Scope validation business logic service
    /// </summary>
    public interface IScopeValidationService
    {
        /// <summary>
        /// Check if scope overlaps with existing scopes on same server
        /// </summary>
        Task<bool> HasOverlapWithExistingScopesAsync(Scope scope, IEnumerable<Scope> existingScopes);

        /// <summary>
        /// Get overlapping scopes
        /// </summary>
        Task<IEnumerable<Scope>> GetOverlappingScopesAsync(Scope scope, IEnumerable<Scope> existingScopes);

        /// <summary>
        /// Validate scope name uniqueness within server
        /// </summary>
        bool IsNameUniqueWithinServer(string name, int serverId, IEnumerable<Scope> existingScopes, int? excludeScopeId = null);
    }
}