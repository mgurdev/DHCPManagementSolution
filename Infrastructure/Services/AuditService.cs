using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;

namespace Infrastructure.Services
{
    /// <summary>
    /// Audit service implementation for comprehensive audit logging
    /// </summary>
    public class AuditService : IAuditService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AuditService> _logger;

        public AuditService(ApplicationDbContext context, ILogger<AuditService> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Log audit entry
        /// </summary>
        public async Task LogAsync(AuditLog auditLog)
        {
            try
            {
                _context.AuditLogs.Add(auditLog);
                await _context.SaveChangesAsync();

                _logger.LogDebug("Audit log created: {Action} by {User}",
                    auditLog.Action, auditLog.UserEmail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save audit log: {Action} by {User}",
                    auditLog.Action, auditLog.UserEmail);

                // Don't throw exception to avoid breaking main operation
                // Consider fallback logging to file or external service
            }
        }

        /// <summary>
        /// Log successful action
        /// </summary>
        public async Task LogSuccessAsync(string action, string entityType, string? entityId = null,
            string details = "", int? userId = null, string userEmail = "",
            string? ipAddress = null, string? userAgent = null, string? correlationId = null)
        {
            var auditLog = AuditLog.CreateSuccess(action, entityType, entityId, details,
                userId, userEmail, ipAddress, userAgent, correlationId);

            await LogAsync(auditLog);
        }

        /// <summary>
        /// Log failed action
        /// </summary>
        public async Task LogFailureAsync(string action, string entityType, string errorMessage,
            string? entityId = null, string details = "", int? userId = null,
            string userEmail = "", string? ipAddress = null, string? userAgent = null,
            string? correlationId = null)
        {
            var auditLog = AuditLog.CreateFailure(action, entityType, errorMessage, entityId,
                details, userId, userEmail, ipAddress, userAgent, correlationId);

            await LogAsync(auditLog);
        }

        /// <summary>
        /// Log data change with before/after tracking
        /// </summary>
        public async Task LogDataChangeAsync(string action, string entityType, string? entityId,
            string details, object? dataBefore, object? dataAfter,
            int? userId = null, string userEmail = "", string? ipAddress = null,
            string? correlationId = null)
        {
            var auditLog = AuditLog.CreateWithDataTracking(action, entityType, entityId,
                details, dataBefore, dataAfter, userId, userEmail, ipAddress, correlationId);

            await LogAsync(auditLog);
        }

        /// <summary>
        /// Log multiple audit entries in batch
        /// </summary>
        public async Task LogBulkAsync(IEnumerable<AuditLog> auditLogs)
        {
            try
            {
                _context.AuditLogs.AddRange(auditLogs);
                await _context.SaveChangesAsync();

                _logger.LogDebug("Bulk audit logs created: {Count} entries", auditLogs.Count());
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save bulk audit logs: {Count} entries", auditLogs.Count());
            }
        }

        /// <summary>
        /// Get audit logs with filtering and pagination
        /// </summary>
        public async Task<IEnumerable<AuditLog>> GetAuditLogsAsync(
            int? userId = null, string? action = null, string? entityType = null,
            DateTime? fromDate = null, DateTime? toDate = null, int skip = 0, int take = 100)
        {
            var query = _context.AuditLogs.AsQueryable();

            // Apply filters
            if (userId.HasValue)
                query = query.Where(a => a.UserId == userId.Value);

            if (!string.IsNullOrEmpty(action))
                query = query.Where(a => a.Action.Contains(action));

            if (!string.IsNullOrEmpty(entityType))
                query = query.Where(a => a.EntityType.Contains(entityType));

            if (fromDate.HasValue)
                query = query.Where(a => a.Timestamp >= fromDate.Value);

            if (toDate.HasValue)
                query = query.Where(a => a.Timestamp <= toDate.Value);

            // Apply pagination and ordering
            return await query
                .OrderByDescending(a => a.Timestamp)
                .Skip(skip)
                .Take(Math.Min(take, 1000)) // Limit max take to prevent performance issues
                .Include(a => a.User)
                .ToListAsync();
        }

        /// <summary>
        /// Get user activity logs
        /// </summary>
        public async Task<IEnumerable<AuditLog>> GetUserActivityAsync(int userId, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var query = _context.AuditLogs
                .Where(a => a.UserId == userId);

            if (fromDate.HasValue)
                query = query.Where(a => a.Timestamp >= fromDate.Value);

            if (toDate.HasValue)
                query = query.Where(a => a.Timestamp <= toDate.Value);

            return await query
                .OrderByDescending(a => a.Timestamp)
                .Take(500) // Reasonable limit for user activity
                .ToListAsync();
        }

        /// <summary>
        /// Get entity change history
        /// </summary>
        public async Task<IEnumerable<AuditLog>> GetEntityHistoryAsync(string entityType, string entityId)
        {
            return await _context.AuditLogs
                .Where(a => a.EntityType == entityType && a.EntityId == entityId)
                .OrderByDescending(a => a.Timestamp)
                .Include(a => a.User)
                .ToListAsync();
        }

        /// <summary>
        /// Get security-related events
        /// </summary>
        public async Task<IEnumerable<AuditLog>> GetSecurityEventsAsync(DateTime? fromDate = null, DateTime? toDate = null)
        {
            var securityActions = new[]
            {
                AuditActions.LOGIN_SUCCESS, AuditActions.LOGIN_FAILED, AuditActions.LOGOUT,
                AuditActions.UNAUTHORIZED_ACCESS, AuditActions.PERMISSION_DENIED,
                AuditActions.SUSPICIOUS_ACTIVITY, AuditActions.PASSWORD_CHANGED,
                AuditActions.API_KEY_CREATED, AuditActions.API_KEY_REVOKED
            };

            var query = _context.AuditLogs
                .Where(a => securityActions.Contains(a.Action));

            if (fromDate.HasValue)
                query = query.Where(a => a.Timestamp >= fromDate.Value);

            if (toDate.HasValue)
                query = query.Where(a => a.Timestamp <= toDate.Value);

            return await query
                .OrderByDescending(a => a.Timestamp)
                .Take(1000)
                .Include(a => a.User)
                .ToListAsync();
        }

        /// <summary>
        /// Get failed actions
        /// </summary>
        public async Task<IEnumerable<AuditLog>> GetFailedActionsAsync(DateTime? fromDate = null, DateTime? toDate = null)
        {
            var query = _context.AuditLogs
                .Where(a => !a.IsSuccess);

            if (fromDate.HasValue)
                query = query.Where(a => a.Timestamp >= fromDate.Value);

            if (toDate.HasValue)
                query = query.Where(a => a.Timestamp <= toDate.Value);

            return await query
                .OrderByDescending(a => a.Timestamp)
                .Take(1000)
                .Include(a => a.User)
                .ToListAsync();
        }

        /// <summary>
        /// Get audit log count
        /// </summary>
        public async Task<long> GetAuditLogCountAsync(DateTime? fromDate = null, DateTime? toDate = null)
        {
            var query = _context.AuditLogs.AsQueryable();

            if (fromDate.HasValue)
                query = query.Where(a => a.Timestamp >= fromDate.Value);

            if (toDate.HasValue)
                query = query.Where(a => a.Timestamp <= toDate.Value);

            return await query.CountAsync();
        }

        /// <summary>
        /// Search audit logs by term
        /// </summary>
        public async Task<IEnumerable<AuditLog>> SearchAuditLogsAsync(string searchTerm, int skip = 0, int take = 100)
        {
            if (string.IsNullOrWhiteSpace(searchTerm))
                return new List<AuditLog>();

            var normalizedTerm = searchTerm.ToLower();

            return await _context.AuditLogs
                .Where(a =>
                    a.UserEmail.ToLower().Contains(normalizedTerm) ||
                    a.Action.ToLower().Contains(normalizedTerm) ||
                    a.EntityType.ToLower().Contains(normalizedTerm) ||
                    a.Details.ToLower().Contains(normalizedTerm) ||
                    (a.EntityId != null && a.EntityId.ToLower().Contains(normalizedTerm)) ||
                    (a.IPAddress != null && a.IPAddress.Contains(normalizedTerm)))
                .OrderByDescending(a => a.Timestamp)
                .Skip(skip)
                .Take(Math.Min(take, 500))
                .Include(a => a.User)
                .ToListAsync();
        }

        /// <summary>
        /// Get audit logs by correlation ID
        /// </summary>
        public async Task<IEnumerable<AuditLog>> GetAuditLogsByCorrelationIdAsync(string correlationId)
        {
            return await _context.AuditLogs
                .Where(a => a.CorrelationId == correlationId)
                .OrderBy(a => a.Timestamp)
                .Include(a => a.User)
                .ToListAsync();
        }

        /// <summary>
        /// Cleanup old audit logs
        /// </summary>
        public async Task CleanupOldLogsAsync(DateTime beforeDate)
        {
            try
            {
                var oldLogs = _context.AuditLogs
                    .Where(a => a.Timestamp < beforeDate);

                var count = await oldLogs.CountAsync();

                if (count > 0)
                {
                    _context.AuditLogs.RemoveRange(oldLogs);
                    await _context.SaveChangesAsync();

                    _logger.LogInformation("Cleaned up {Count} old audit logs before {Date}",
                        count, beforeDate);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to cleanup old audit logs before {Date}", beforeDate);
                throw;
            }
        }

        /// <summary>
        /// Get audit statistics
        /// </summary>
        public async Task<Dictionary<string, int>> GetAuditStatisticsAsync(DateTime fromDate, DateTime toDate)
        {
            var stats = new Dictionary<string, int>();

            try
            {
                var logs = _context.AuditLogs
                    .Where(a => a.Timestamp >= fromDate && a.Timestamp <= toDate);

                // Total logs
                stats["TotalLogs"] = await logs.CountAsync();

                // Success vs failure
                stats["SuccessfulActions"] = await logs.CountAsync(a => a.IsSuccess);
                stats["FailedActions"] = await logs.CountAsync(a => !a.IsSuccess);

                // By severity
                stats["InfoLogs"] = await logs.CountAsync(a => a.Severity == AuditSeverity.INFO);
                stats["WarningLogs"] = await logs.CountAsync(a => a.Severity == AuditSeverity.WARNING);
                stats["ErrorLogs"] = await logs.CountAsync(a => a.Severity == AuditSeverity.ERROR);
                stats["CriticalLogs"] = await logs.CountAsync(a => a.Severity == AuditSeverity.CRITICAL);

                // By entity type
                var entityStats = await logs
                    .GroupBy(a => a.EntityType)
                    .Select(g => new { EntityType = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => $"Entity_{x.EntityType}", x => x.Count);

                foreach (var kvp in entityStats)
                    stats[kvp.Key] = kvp.Value;

                // Security events
                var securityActions = new[]
                {
                    AuditActions.LOGIN_SUCCESS, AuditActions.LOGIN_FAILED, AuditActions.LOGOUT,
                    AuditActions.UNAUTHORIZED_ACCESS, AuditActions.PERMISSION_DENIED
                };
                stats["SecurityEvents"] = await logs.CountAsync(a => securityActions.Contains(a.Action));

                // Unique users
                stats["UniqueUsers"] = await logs
                    .Where(a => a.UserId.HasValue)
                    .Select(a => a.UserId)
                    .Distinct()
                    .CountAsync();

                return stats;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate audit statistics");
                return stats;
            }
        }
    }
}