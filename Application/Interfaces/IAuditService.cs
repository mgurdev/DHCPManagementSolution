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

        // Query operations
        Task<IEnumerable<AuditLog>> GetAuditLogsAsync(
            int? userId = null,
            string? action = null,
            string? entityType = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int skip = 0,
            int take = 100);

        Task<IEnumerable<AuditLog>> GetUserActivityAsync(int userId, DateTime? fromDate = null, DateTime? toDate = null);
        Task<IEnumerable<AuditLog>> GetEntityHistoryAsync(string entityType, string entityId);
        Task<IEnumerable<AuditLog>> GetSecurityEventsAsync(DateTime? fromDate = null, DateTime? toDate = null);
        Task<IEnumerable<AuditLog>> GetFailedActionsAsync(DateTime? fromDate = null, DateTime? toDate = null);
        Task<long> GetAuditLogCountAsync(DateTime? fromDate = null, DateTime? toDate = null);

        // Advanced search
        Task<IEnumerable<AuditLog>> SearchAuditLogsAsync(string searchTerm, int skip = 0, int take = 100);
        Task<IEnumerable<AuditLog>> GetAuditLogsByCorrelationIdAsync(string correlationId);

        // Cleanup and maintenance
        Task CleanupOldLogsAsync(DateTime beforeDate);
        Task<Dictionary<string, int>> GetAuditStatisticsAsync(DateTime fromDate, DateTime toDate);
    }
}