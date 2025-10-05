using Domain.Entities;
using Domain.Services;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services
{
    /// <summary>
    /// Scope validation service implementation
    /// </summary>
    public class ScopeValidationService : IScopeValidationService
    {
        private readonly ILogger<ScopeValidationService> _logger;

        public ScopeValidationService(ILogger<ScopeValidationService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Check if scope overlaps with existing scopes on same server
        /// </summary>
        public async Task<bool> HasOverlapWithExistingScopesAsync(Scope scope, IEnumerable<Scope> existingScopes)
        {
            var overlapping = await GetOverlappingScopesAsync(scope, existingScopes);
            return overlapping.Any();
        }

        /// <summary>
        /// Get overlapping scopes
        /// </summary>
        public async Task<IEnumerable<Scope>> GetOverlappingScopesAsync(Scope scope, IEnumerable<Scope> existingScopes)
        {
            var overlappingScopes = new List<Scope>();

            try
            {
                foreach (var existingScope in existingScopes.Where(s => s.ServerId == scope.ServerId && s.Id != scope.Id))
                {
                    if (HasIPRangeOverlap(scope, existingScope))
                    {
                        overlappingScopes.Add(existingScope);
                        _logger.LogWarning("Scope overlap detected: {ScopeName} overlaps with {ExistingScopeName}",
                            scope.Name, existingScope.Name);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during scope overlap detection for scope: {ScopeName}", scope.Name);
                throw;
            }

            return await Task.FromResult(overlappingScopes);
        }

        /// <summary>
        /// Validate scope name uniqueness within server
        /// </summary>
        public bool IsNameUniqueWithinServer(string name, int serverId, IEnumerable<Scope> existingScopes, int? excludeScopeId = null)
        {
            return !existingScopes.Any(s =>
                s.ServerId == serverId &&
                s.Name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                s.Id != excludeScopeId);
        }

        /// <summary>
        /// Check if two scopes have IP range overlap
        /// </summary>
        private bool HasIPRangeOverlap(Scope scope1, Scope scope2)
        {
            try
            {
                // Convert IP addresses to uint for comparison
                var scope1Start = IPToUInt(scope1.RangeStart.Value);
                var scope1End = IPToUInt(scope1.RangeEnd.Value);
                var scope2Start = IPToUInt(scope2.RangeStart.Value);
                var scope2End = IPToUInt(scope2.RangeEnd.Value);

                // Check for overlap: ranges overlap if start1 <= end2 && start2 <= end1
                return scope1Start <= scope2End && scope2Start <= scope1End;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to check IP range overlap between {Scope1} and {Scope2}",
                    scope1.Name, scope2.Name);
                return false; // If we can't parse, assume no overlap to be safe
            }
        }

        /// <summary>
        /// Convert IP address string to uint for comparison
        /// </summary>
        private uint IPToUInt(string ipAddress)
        {
            var ipBytes = System.Net.IPAddress.Parse(ipAddress).GetAddressBytes();
            return BitConverter.ToUInt32(ipBytes.Reverse().ToArray(), 0);
        }
    }
}