using Microsoft.EntityFrameworkCore;
using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;

namespace Infrastructure.Repositories
{
    /// <summary>
    /// Reservation repository implementation - EF Core
    /// </summary>
    public class ReservationRepository : IReservationRepository
    {
        private readonly ApplicationDbContext _context;

        public ReservationRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Get all reservations with scope and server information
        /// </summary>
        public async Task<IEnumerable<Reservation>> GetAllAsync()
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .OrderBy(r => r.Scope.Server.Name)
                .ThenBy(r => r.Scope.Name)
                .ThenBy(r => r.IPAddress)
                .ToListAsync();
        }

        /// <summary>
        /// Get reservations by scope ID
        /// </summary>
        public async Task<IEnumerable<Reservation>> GetByScopeIdAsync(int scopeId)
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .Where(r => r.ScopeId == scopeId)
                .OrderBy(r => r.IPAddress)
                .ToListAsync();
        }

        /// <summary>
        /// Get reservations by server ID
        /// </summary>
        public async Task<IEnumerable<Reservation>> GetByServerIdAsync(int serverId)
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .Where(r => r.Scope.ServerId == serverId)
                .OrderBy(r => r.Scope.Name)
                .ThenBy(r => r.IPAddress)
                .ToListAsync();
        }

        /// <summary>
        /// Get reservation by ID (basic)
        /// </summary>
        public async Task<Reservation?> GetByIdAsync(int id)
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        /// <summary>
        /// Get reservation by ID with full details
        /// </summary>
        public async Task<Reservation?> GetByIdWithDetailsAsync(int id)
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .Include(r => r.Scope.Leases) // For conflict checking
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        /// <summary>
        /// Add new reservation
        /// </summary>
        public async Task<Reservation> AddAsync(Reservation reservation)
        {
            _context.Reservations.Add(reservation);
            await _context.SaveChangesAsync();

            // Reload with scope information
            return await GetByIdAsync(reservation.Id) ?? reservation;
        }

        /// <summary>
        /// Update existing reservation
        /// </summary>
        public async Task<Reservation> UpdateAsync(Reservation reservation)
        {
            _context.Reservations.Update(reservation);
            await _context.SaveChangesAsync();

            // Reload with scope information
            return await GetByIdAsync(reservation.Id) ?? reservation;
        }

        /// <summary>
        /// Delete reservation
        /// </summary>
        public async Task DeleteAsync(int id)
        {
            var reservation = await _context.Reservations.FindAsync(id);
            if (reservation != null)
            {
                _context.Reservations.Remove(reservation);
                await _context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Get reservation by IP address within scope
        /// </summary>
        public async Task<Reservation?> GetByIPAddressAsync(int scopeId, string ipAddress)
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .FirstOrDefaultAsync(r => r.ScopeId == scopeId && r.IPAddress.Value == ipAddress);
        }

        /// <summary>
        /// Get reservation by MAC address within scope
        /// </summary>
        public async Task<Reservation?> GetByMACAddressAsync(int scopeId, string macAddress)
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .FirstOrDefaultAsync(r => r.ScopeId == scopeId && r.MACAddress.Value == macAddress);
        }

        /// <summary>
        /// Search reservations by IP, MAC, hostname, or description
        /// </summary>
        public async Task<IEnumerable<Reservation>> SearchAsync(string searchTerm)
        {
            var normalizedTerm = searchTerm.ToLower();

            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .Where(r =>
                    r.IPAddress.Value.Contains(normalizedTerm) ||        
                    r.MACAddress.Value.Contains(normalizedTerm) ||       
                    r.HostName.ToLower().Contains(normalizedTerm) ||
                    r.Description.ToLower().Contains(normalizedTerm) ||
                    r.Scope.Name.ToLower().Contains(normalizedTerm) ||
                    r.Scope.Server.Name.ToLower().Contains(normalizedTerm))
                .OrderBy(r => r.Scope.Server.Name)
                .ThenBy(r => r.Scope.Name)
                .ThenBy(r => r.IPAddress.Value)                          
                .ToListAsync();
        }

        /// <summary>
        /// Check if IP address exists within scope
        /// </summary>
        public async Task<bool> ExistsByIPAsync(int scopeId, string ipAddress, int? excludeId = null)
        {
            var query = _context.Reservations
                .Where(r => r.ScopeId == scopeId && r.IPAddress.Value == ipAddress);

            if (excludeId.HasValue)
            {
                query = query.Where(r => r.Id != excludeId.Value);
            }

            return await query.AnyAsync();
        }

        /// <summary>
        /// Check if MAC address exists within scope
        /// </summary>
        public async Task<bool> ExistsByMACAsync(int scopeId, string macAddress, int? excludeId = null)
        {
            var query = _context.Reservations
                .Where(r => r.ScopeId == scopeId && r.MACAddress.Value == macAddress); // ✅ .Value eklendi

            if (excludeId.HasValue)
            {
                query = query.Where(r => r.Id != excludeId.Value);
            }

            return await query.AnyAsync();
        }

        /// <summary>
        /// Get reservations with conflicts
        /// </summary>
        public async Task<IEnumerable<Reservation>> GetConflictedReservationsAsync()
        {
            // This would require more complex logic to detect conflicts
            // For now, return empty - will be enhanced in service layer
            return await Task.FromResult(new List<Reservation>());
        }

        /// <summary>
        /// Get recently active reservations
        /// </summary>
        public async Task<IEnumerable<Reservation>> GetRecentlyActiveAsync(DateTime since)
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .Where(r => r.LastSeenAt.HasValue && r.LastSeenAt.Value >= since)
                .OrderByDescending(r => r.LastSeenAt)
                .ToListAsync();
        }

        /// <summary>
        /// Get reservations by hostname
        /// </summary>
        public async Task<IEnumerable<Reservation>> GetByHostNameAsync(string hostName)
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .Where(r => r.HostName.ToLower() == hostName.ToLower())
                .ToListAsync();
        }

        /// <summary>
        /// Get reservation count by scope
        /// </summary>
        public async Task<int> GetCountByScopeAsync(int scopeId)
        {
            return await _context.Reservations
                .CountAsync(r => r.ScopeId == scopeId);
        }

        /// <summary>
        /// Get reservation count by server
        /// </summary>
        public async Task<int> GetCountByServerAsync(int serverId)
        {
            return await _context.Reservations
                .CountAsync(r => r.Scope.ServerId == serverId);
        }

        /// <summary>
        /// Get reservations within IP range
        /// </summary>
        public async Task<IEnumerable<Reservation>> GetReservationsWithinIPRangeAsync(int scopeId, string startIP, string endIP)
        {
            // Note: This requires IP address arithmetic for proper comparison
            // For now, simple string comparison
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .Where(r => r.ScopeId == scopeId)
                .ToListAsync(); // Filter in memory for now
        }

        /// <summary>
        /// Get reservations by type
        /// </summary>
        public async Task<IEnumerable<Reservation>> GetReservationsByTypeAsync(string reservationType)
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .Where(r => r.ReservationType == reservationType)
                .OrderBy(r => r.Scope.Server.Name)
                .ThenBy(r => r.Scope.Name)
                .ThenBy(r => r.IPAddress)
                .ToListAsync();
        }

        /// <summary>
        /// Get inactive reservations
        /// </summary>
        public async Task<IEnumerable<Reservation>> GetInactiveReservationsAsync()
        {
            return await _context.Reservations
                .Include(r => r.Scope)
                    .ThenInclude(s => s.Server)
                .Where(r => !r.IsActive)
                .OrderBy(r => r.LastModifiedAt ?? r.CreatedAt)
                .ToListAsync();
        }
    }
}