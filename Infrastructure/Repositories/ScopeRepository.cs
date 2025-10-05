using Microsoft.EntityFrameworkCore;
using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;

namespace Infrastructure.Repositories
{
    /// <summary>
    /// Scope repository implementation - EF Core
    /// </summary>
    public class ScopeRepository : IScopeRepository
    {
        private readonly ApplicationDbContext _context;

        public ScopeRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Get all scopes with server information
        /// </summary>
        public async Task<IEnumerable<Scope>> GetAllAsync()
        {
            return await _context.Scopes
                .Include(s => s.Server)
                .Include(s => s.Reservations)
                .Include(s => s.Leases)
                .OrderBy(s => s.Server.Name)
                .ThenBy(s => s.Name)
                .ToListAsync();
        }

        /// <summary>
        /// Get scopes by server ID
        /// </summary>
        public async Task<IEnumerable<Scope>> GetByServerIdAsync(int serverId)
        {
            return await _context.Scopes
                .Include(s => s.Server)
                .Include(s => s.Reservations)
                .Include(s => s.Leases)
                .Where(s => s.ServerId == serverId)
                .OrderBy(s => s.Name)
                .ToListAsync();
        }

        /// <summary>
        /// Get scope by ID (basic)
        /// </summary>
        public async Task<Scope?> GetByIdAsync(int id)
        {
            return await _context.Scopes
                .Include(s => s.Server)
                .FirstOrDefaultAsync(s => s.Id == id);
        }

        /// <summary>
        /// Get scope by ID with full details
        /// </summary>
        public async Task<Scope?> GetByIdWithDetailsAsync(int id)
        {
            return await _context.Scopes
                .Include(s => s.Server)
                .Include(s => s.Reservations)
                .Include(s => s.Leases)
                .FirstOrDefaultAsync(s => s.Id == id);
        }

        /// <summary>
        /// Add new scope
        /// </summary>
        public async Task<Scope> AddAsync(Scope scope)
        {
            _context.Scopes.Add(scope);
            await _context.SaveChangesAsync();

            // Reload with server information
            return await GetByIdAsync(scope.Id) ?? scope;
        }

        /// <summary>
        /// Update existing scope
        /// </summary>
        public async Task<Scope> UpdateAsync(Scope scope)
        {
            _context.Scopes.Update(scope);
            await _context.SaveChangesAsync();

            // Reload with server information
            return await GetByIdAsync(scope.Id) ?? scope;
        }

        /// <summary>
        /// Delete scope
        /// </summary>
        public async Task DeleteAsync(int id)
        {
            var scope = await _context.Scopes.FindAsync(id);
            if (scope != null)
            {
                _context.Scopes.Remove(scope);
                await _context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Search scopes by name, subnet, or description
        /// </summary>
        public async Task<IEnumerable<Scope>> SearchAsync(string searchTerm)
        {
            var normalizedTerm = searchTerm.ToLower();

            return await _context.Scopes
                .Include(s => s.Server)
                .Include(s => s.Reservations)
                .Include(s => s.Leases)
                .Where(s =>
                    s.Name.ToLower().Contains(normalizedTerm) ||
                    s.Subnet.ToLower().Contains(normalizedTerm) ||
                    s.Description.ToLower().Contains(normalizedTerm) ||
                    s.Server.Name.ToLower().Contains(normalizedTerm))
                .OrderBy(s => s.Server.Name)
                .ThenBy(s => s.Name)
                .ToListAsync();
        }

        /// <summary>
        /// Check if scope name exists within server
        /// </summary>
        public async Task<bool> ExistsByNameAsync(string name, int serverId, int? excludeId = null)
        {
            var query = _context.Scopes
                .Where(s => s.ServerId == serverId && s.Name.ToLower() == name.ToLower());

            if (excludeId.HasValue)
            {
                query = query.Where(s => s.Id != excludeId.Value);
            }

            return await query.AnyAsync();
        }

        /// <summary>
        /// Get scopes with overlapping IP ranges
        /// </summary>
        public async Task<IEnumerable<Scope>> GetOverlappingAsync(int serverId, string rangeStart, string rangeEnd, int? excludeId = null)
        {
            // Note: Bu method complex IP comparison gerektirir
            // Şimdilik basit string comparison, production'da IP arithmetic gerekli
            var scopes = await _context.Scopes
                .Include(s => s.Server)
                .Where(s => s.ServerId == serverId)
                .ToListAsync();

            if (excludeId.HasValue)
            {
                scopes = scopes.Where(s => s.Id != excludeId.Value).ToList();
            }

            // IP overlap detection using domain logic
            var overlapping = new List<Scope>();

            try
            {
                var startUint = IPToUInt(rangeStart);
                var endUint = IPToUInt(rangeEnd);

                foreach (var scope in scopes)
                {
                    var scopeStartUint = IPToUInt(scope.RangeStart.Value);
                    var scopeEndUint = IPToUInt(scope.RangeEnd.Value);

                    // Check overlap: ranges overlap if start1 <= end2 && start2 <= end1
                    if (startUint <= scopeEndUint && scopeStartUint <= endUint)
                    {
                        overlapping.Add(scope);
                    }
                }
            }
            catch
            {
                // If IP parsing fails, return empty list
                return new List<Scope>();
            }

            return overlapping;
        }

        /// <summary>
        /// Get scopes with high utilization
        /// </summary>
        public async Task<IEnumerable<Scope>> GetHighUtilizationScopesAsync(double threshold = 90.0)
        {
            var scopes = await _context.Scopes
                .Include(s => s.Server)
                .Include(s => s.Reservations)
                .Include(s => s.Leases)
                .Where(s => s.IsEnabled)
                .ToListAsync();

            // Filter by utilization percentage (calculated property)
            return scopes.Where(s => s.UtilizationPercentage >= threshold);
        }

        /// <summary>
        /// Get scopes by state
        /// </summary>
        public async Task<IEnumerable<Scope>> GetScopesByStateAsync(string state)
        {
            return await _context.Scopes
                .Include(s => s.Server)
                .Include(s => s.Reservations)
                .Include(s => s.Leases)
                .Where(s => s.ScopeState == state)
                .OrderBy(s => s.Server.Name)
                .ThenBy(s => s.Name)
                .ToListAsync();
        }

        /// <summary>
        /// Get total scope count by server
        /// </summary>
        public async Task<int> GetTotalScopeCountByServerAsync(int serverId)
        {
            return await _context.Scopes
                .CountAsync(s => s.ServerId == serverId);
        }

        /// <summary>
        /// Helper: Convert IP address to uint for comparison
        /// </summary>
        private uint IPToUInt(string ipAddress)
        {
            var ipBytes = System.Net.IPAddress.Parse(ipAddress).GetAddressBytes();
            return BitConverter.ToUInt32(ipBytes.Reverse().ToArray(), 0);
        }
    }
}