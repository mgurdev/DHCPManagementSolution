using Application.DTOs;
using Application.Interfaces;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Text.Json;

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

        /// <summary>
        /// Search audit logs with comprehensive filtering and pagination
        /// </summary>
        public async Task<AuditLogSearchResponse> SearchAuditLogsAsync(AuditLogSearchRequest request)
        {
            try
            {
                var query = _context.AuditLogs.AsQueryable();

                // Apply filters
                query = ApplyFilters(query, request);

                // Get total count for pagination
                var totalCount = await query.CountAsync();

                // Apply sorting
                query = ApplySorting(query, request.SortBy, request.SortDescending);

                // Apply pagination and get results
                var auditLogs = await query
                    .Skip(request.Skip)
                    .Take(request.PageSize)
                    .Include(a => a.User)
                    .AsNoTracking() // Performance optimization for read-only queries
                    .ToListAsync();

                // Map to DTOs
                var auditLogDtos = auditLogs.Select(MapToDto).ToList();

                // Create response with pagination info
                var response = AuditLogSearchResponse.Create(auditLogDtos, totalCount, request);

                _logger.LogDebug("Audit log search completed: {TotalCount} results, Page {Page}/{TotalPages}",
                    totalCount, request.Page, response.TotalPages);

                return response;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching audit logs with criteria: {@Request}", request);
                throw;
            }
        }

        /// <summary>
        /// Get comprehensive audit statistics
        /// </summary>
        public async Task<AuditLogStatsDto> GetAuditStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null)
        {
            try
            {
                var from = fromDate ?? DateTime.UtcNow.AddDays(-30);
                var to = toDate ?? DateTime.UtcNow;
                var today = DateTime.UtcNow.Date;

                var query = _context.AuditLogs
                    .Where(a => a.Timestamp >= from && a.Timestamp <= to)
                    .AsNoTracking();

                var todayQuery = _context.AuditLogs
                    .Where(a => a.Timestamp >= today && a.Timestamp <= to)
                    .AsNoTracking();

                var stats = new AuditLogStatsDto
                {
                    TotalLogs = await query.CountAsync(),
                    TodayLogs = await todayQuery.CountAsync(),
                    SuccessfulActions = await query.CountAsync(a => a.IsSuccess),
                    FailedActions = await query.CountAsync(a => !a.IsSuccess),
                    UniqueUsers = await query.Where(a => a.UserId.HasValue)
                        .Select(a => a.UserId).Distinct().CountAsync(),
                    SecurityEvents = await query.CountAsync(a => a.IsSecurityEvent),
                    SlowRequests = await query.CountAsync(a => a.DurationMs > 1000)
                };

                // Calculate average response time
                var avgDuration = await query
                    .Where(a => a.DurationMs.HasValue)
                    .AverageAsync(a => (double?)a.DurationMs);
                stats.AverageResponseTime = avgDuration ?? 0;

                // Get top actions
                stats.TopActions = await query
                    .GroupBy(a => a.Action)
                    .Select(g => new { Action = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .Take(10)
                    .ToDictionaryAsync(x => x.Action, x => x.Count);

                // Get top users
                stats.TopUsers = await query
                    .Where(a => !string.IsNullOrEmpty(a.UserEmail))
                    .GroupBy(a => a.UserEmail)
                    .Select(g => new { UserEmail = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .Take(10)
                    .ToDictionaryAsync(x => x.UserEmail, x => x.Count);

                // Get hourly activity for last 24 hours
                var last24h = DateTime.UtcNow.AddHours(-24);
                var hourlyActivity = await _context.AuditLogs
                    .Where(a => a.Timestamp >= last24h)
                    .GroupBy(a => a.Timestamp.Hour)
                    .Select(g => new { Hour = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => $"{x.Hour:00}:00", x => x.Count);

                stats.HourlyActivity = hourlyActivity;

                return stats;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calculating audit statistics");
                throw;
            }
        }

        /// <summary>
        /// Export audit logs to specified format
        /// </summary>
        public async Task<byte[]> ExportAuditLogsAsync(AuditLogExportRequest request)
        {
            try
            {
                var query = _context.AuditLogs.AsQueryable();
                query = ApplyFilters(query, request.SearchCriteria);

                var auditLogs = await query
                    .OrderByDescending(a => a.Timestamp)
                    .Take(request.MaxRecords)
                    .Include(a => a.User)
                    .AsNoTracking()
                    .ToListAsync();

                return request.Format.ToUpperInvariant() switch
                {
                    "CSV" => ExportToCsv(auditLogs),
                    "JSON" => ExportToJson(auditLogs),
                    _ => throw new ArgumentException($"Unsupported export format: {request.Format}")
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting audit logs in format: {Format}", request.Format);
                throw;
            }
        }

        /// <summary>
        /// Get recent security events
        /// </summary>
        public async Task<IEnumerable<AuditLogDto>> GetSecurityEventsAsync(int maxResults = 100)
        {
            try
            {
                var securityActions = new[]
                {
                    AuditActions.LOGIN_SUCCESS, AuditActions.LOGIN_FAILED, AuditActions.LOGOUT,
                    AuditActions.UNAUTHORIZED_ACCESS, AuditActions.PERMISSION_DENIED,
                    AuditActions.PASSWORD_CHANGED, AuditActions.SUSPICIOUS_ACTIVITY
                };

                var logs = await _context.AuditLogs
                    .Where(a => securityActions.Contains(a.Action))
                    .OrderByDescending(a => a.Timestamp)
                    .Take(maxResults)
                    .Include(a => a.User)
                    .AsNoTracking()
                    .ToListAsync();

                return logs.Select(MapToDto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting security events");
                throw;
            }
        }

        /// <summary>
        /// Get recent failed actions
        /// </summary>
        public async Task<IEnumerable<AuditLogDto>> GetRecentFailuresAsync(int maxResults = 100)
        {
            try
            {
                var logs = await _context.AuditLogs
                    .Where(a => !a.IsSuccess)
                    .OrderByDescending(a => a.Timestamp)
                    .Take(maxResults)
                    .Include(a => a.User)
                    .AsNoTracking()
                    .ToListAsync();

                return logs.Select(MapToDto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting recent failures");
                throw;
            }
        }

        /// <summary>
        /// Get slow requests (response time > 1 second)
        /// </summary>
        public async Task<IEnumerable<AuditLogDto>> GetSlowRequestsAsync(int maxResults = 100)
        {
            try
            {
                var logs = await _context.AuditLogs
                    .Where(a => a.DurationMs > 1000)
                    .OrderByDescending(a => a.DurationMs)
                    .Take(maxResults)
                    .Include(a => a.User)
                    .AsNoTracking()
                    .ToListAsync();

                return logs.Select(MapToDto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting slow requests");
                throw;
            }
        }

        /// <summary>
        /// Get latest audit logs
        /// </summary>
        public async Task<IEnumerable<AuditLogDto>> GetLatestLogsAsync(int count = 50)
        {
            try
            {
                var logs = await _context.AuditLogs
                    .OrderByDescending(a => a.Timestamp)
                    .Take(count)
                    .Include(a => a.User)
                    .AsNoTracking()
                    .ToListAsync();

                return logs.Select(MapToDto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting latest logs");
                throw;
            }
        }

        #region Private Helper Methods

        /// <summary>
        /// Apply filters to audit log query
        /// </summary>
        private IQueryable<AuditLog> ApplyFilters(IQueryable<AuditLog> query, AuditLogSearchRequest request)
        {
            // General search term across multiple fields
            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var term = request.SearchTerm.ToLower();
                query = query.Where(a =>
                    a.UserEmail.ToLower().Contains(term) ||
                    a.Action.ToLower().Contains(term) ||
                    a.EntityType.ToLower().Contains(term) ||
                    a.Details.ToLower().Contains(term) ||
                    (a.EntityId != null && a.EntityId.ToLower().Contains(term)));
            }

            // Specific filters
            if (request.UserId.HasValue)
                query = query.Where(a => a.UserId == request.UserId);

            if (!string.IsNullOrWhiteSpace(request.Action))
                query = query.Where(a => a.Action.Contains(request.Action));

            if (!string.IsNullOrWhiteSpace(request.EntityType))
                query = query.Where(a => a.EntityType.Contains(request.EntityType));

            if (request.IsSuccess.HasValue)
                query = query.Where(a => a.IsSuccess == request.IsSuccess);

            if (!string.IsNullOrWhiteSpace(request.Severity))
                query = query.Where(a => a.Severity == request.Severity);

            // Date range filters
            if (request.FromDate.HasValue)
                query = query.Where(a => a.Timestamp >= request.FromDate);

            if (request.ToDate.HasValue)
                query = query.Where(a => a.Timestamp <= request.ToDate);

            return query;
        }

        /// <summary>
        /// Apply sorting to audit log query
        /// </summary>
        private IQueryable<AuditLog> ApplySorting(IQueryable<AuditLog> query, string sortBy, bool descending)
        {
            return sortBy.ToLowerInvariant() switch
            {
                "timestamp" => descending ? query.OrderByDescending(a => a.Timestamp) : query.OrderBy(a => a.Timestamp),
                "user" => descending ? query.OrderByDescending(a => a.UserEmail) : query.OrderBy(a => a.UserEmail),
                "action" => descending ? query.OrderByDescending(a => a.Action) : query.OrderBy(a => a.Action),
                "entitytype" => descending ? query.OrderByDescending(a => a.EntityType) : query.OrderBy(a => a.EntityType),
                "success" => descending ? query.OrderByDescending(a => a.IsSuccess) : query.OrderBy(a => a.IsSuccess),
                "duration" => descending ? query.OrderByDescending(a => a.DurationMs) : query.OrderBy(a => a.DurationMs),
                "severity" => descending ? query.OrderByDescending(a => a.Severity) : query.OrderBy(a => a.Severity),
                _ => query.OrderByDescending(a => a.Timestamp) // Default sort by timestamp
            };
        }

        /// <summary>
        /// Map AuditLog entity to AuditLogDto
        /// </summary>
        private AuditLogDto MapToDto(AuditLog auditLog)
        {
            return new AuditLogDto
            {
                Id = auditLog.Id,
                UserId = auditLog.UserId,
                UserEmail = auditLog.UserEmail,
                Action = auditLog.Action,
                EntityType = auditLog.EntityType,
                EntityId = auditLog.EntityId,
                Details = auditLog.Details,
                Timestamp = auditLog.Timestamp,
                IPAddress = auditLog.IPAddress,
                UserAgent = auditLog.UserAgent,
                CorrelationId = auditLog.CorrelationId,
                IsSuccess = auditLog.IsSuccess,
                ErrorMessage = auditLog.ErrorMessage,
                Severity = auditLog.Severity,
                HttpMethod = auditLog.HttpMethod,
                RequestPath = auditLog.RequestPath,
                StatusCode = auditLog.StatusCode,
                DurationMs = auditLog.DurationMs
            };
        }

        /// <summary>
        /// Export audit logs to CSV format
        /// </summary>
        private byte[] ExportToCsv(List<AuditLog> logs)
        {
            var csv = new StringBuilder();

            // Headers
            csv.AppendLine("Id,Timestamp,UserEmail,Action,EntityType,EntityId,Details,IsSuccess,Severity,IPAddress,HttpMethod,StatusCode,DurationMs");

            // Data rows
            foreach (var log in logs)
            {
                csv.AppendLine($"{log.Id}," +
                    $"\"{log.Timestamp:yyyy-MM-dd HH:mm:ss UTC}\"," +
                    $"\"{EscapeCsv(log.UserEmail)}\"," +
                    $"\"{EscapeCsv(log.Action)}\"," +
                    $"\"{EscapeCsv(log.EntityType)}\"," +
                    $"\"{EscapeCsv(log.EntityId)}\"," +
                    $"\"{EscapeCsv(log.Details)}\"," +
                    $"{log.IsSuccess}," +
                    $"\"{EscapeCsv(log.Severity)}\"," +
                    $"\"{EscapeCsv(log.IPAddress)}\"," +
                    $"\"{EscapeCsv(log.HttpMethod)}\"," +
                    $"{log.StatusCode ?? 0}," +
                    $"{log.DurationMs ?? 0}");
            }

            return Encoding.UTF8.GetBytes(csv.ToString());
        }

        /// <summary>
        /// Export audit logs to JSON format
        /// </summary>
        private byte[] ExportToJson(List<AuditLog> logs)
        {
            var exportData = new
            {
                ExportInfo = new
                {
                    GeneratedAt = DateTime.UtcNow,
                    RecordCount = logs.Count,
                    Format = "JSON"
                },
                AuditLogs = logs.Select(MapToDto)
            };

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            var json = JsonSerializer.Serialize(exportData, options);
            return Encoding.UTF8.GetBytes(json);
        }

        /// <summary>
        /// Escape CSV field value
        /// </summary>
        private static string EscapeCsv(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            return value.Replace("\"", "\"\"");
        }

        public Task<IEnumerable<AuditLogDto>> GetUserActivityAsync(int userId, int maxResults = 100)
        {
            throw new NotImplementedException();
        }

        #endregion
    }
}