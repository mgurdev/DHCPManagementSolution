using Application.DTOs;
using Domain.Entities;

namespace Application.Interfaces
{
    /// <summary>
    /// Audit service interface for logging user actions and system events
    /// </summary>
    public interface IAuditService
    {
        // Core audit logging
        Task LogAsync(AuditLog auditLog);

        Task LogSuccessAsync(string action, string entityType, string? entityId = null,
            string details = "", int? userId = null, string userEmail = "",
            string? ipAddress = null, string? userAgent = null, string? correlationId = null);

        Task LogFailureAsync(string action, string entityType, string errorMessage,
            string? entityId = null, string details = "", int? userId = null,
            string userEmail = "", string? ipAddress = null, string? userAgent = null,
            string? correlationId = null);

        // Data change tracking
        Task LogDataChangeAsync(string action, string entityType, string? entityId,
            string details, object? dataBefore, object? dataAfter,
            int? userId = null, string userEmail = "", string? ipAddress = null,
            string? correlationId = null);

        // Bulk logging
        Task LogBulkAsync(IEnumerable<AuditLog> auditLogs);

        // Query operations (Entity returns)
        Task<IEnumerable<AuditLog>> GetAuditLogsAsync(
            int? userId = null,
            string? action = null,
            string? entityType = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int skip = 0,
            int take = 100);

        Task<IEnumerable<AuditLog>> GetAuditLogsByCorrelationIdAsync(string correlationId);
        Task<long> GetAuditLogCountAsync(DateTime? fromDate = null, DateTime? toDate = null);

        // Cleanup and maintenance
        Task CleanupOldLogsAsync(DateTime beforeDate);
        Task<Dictionary<string, int>> GetAuditStatisticsAsync(DateTime fromDate, DateTime toDate);

        // Advanced search and filtering (DTO returns)
        Task<AuditLogSearchResponse> SearchAuditLogsAsync(AuditLogSearchRequest request);
        Task<AuditLogStatsDto> GetAuditStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null);

        // Export functionality
        Task<byte[]> ExportAuditLogsAsync(AuditLogExportRequest request);

        // Specialized queries for admin (DTO returns)
        Task<IEnumerable<AuditLogDto>> GetSecurityEventsAsync(int maxResults = 100);
        Task<IEnumerable<AuditLogDto>> GetRecentFailuresAsync(int maxResults = 100);
        Task<IEnumerable<AuditLogDto>> GetSlowRequestsAsync(int maxResults = 100);
        Task<IEnumerable<AuditLogDto>> GetUserActivityAsync(int userId, int maxResults = 100);
        Task<IEnumerable<AuditLogDto>> GetLatestLogsAsync(int count = 50);

        // Legacy methods (will be removed in future versions)
        [Obsolete("Use GetUserActivityAsync(int userId, int maxResults) instead")]
        Task<IEnumerable<AuditLog>> GetUserActivityAsync(int userId, DateTime? fromDate = null, DateTime? toDate = null);

        [Obsolete("Use GetEntityHistoryAsync(string entityType, string entityId) instead")]
        Task<IEnumerable<AuditLog>> GetEntityHistoryAsync(string entityType, string entityId);

        [Obsolete("Use GetSecurityEventsAsync(int maxResults) instead")]
        Task<IEnumerable<AuditLog>> GetSecurityEventsAsync(DateTime? fromDate = null, DateTime? toDate = null);

        [Obsolete("Use GetRecentFailuresAsync(int maxResults) instead")]
        Task<IEnumerable<AuditLog>> GetFailedActionsAsync(DateTime? fromDate = null, DateTime? toDate = null);

        // Simple search (will be replaced by advanced search)
        [Obsolete("Use SearchAuditLogsAsync(AuditLogSearchRequest request) instead")]
        Task<IEnumerable<AuditLog>> SearchAuditLogsAsync(string searchTerm, int skip = 0, int take = 100);
    }
}