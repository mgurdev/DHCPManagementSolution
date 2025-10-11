using System;
using System.ComponentModel.DataAnnotations;

namespace Domain.Entities
{
    /// <summary>
    /// Audit log entity for tracking user actions and system events
    /// Supports comprehensive audit trail with structured data
    /// </summary>
    public class AuditLog
    {
        /// <summary>
        /// Primary key
        /// </summary>
        public long Id { get; set; }

        /// <summary>
        /// User ID who performed the action (nullable for system events)
        /// </summary>
        public int? UserId { get; set; }

        /// <summary>
        /// User email/identifier for traceability
        /// </summary>
        [MaxLength(255)]
        public string UserEmail { get; set; } = string.Empty;

        /// <summary>
        /// Action type performed (CREATE_RESERVATION, DELETE_SCOPE, LOGIN, etc.)
        /// </summary>
        [Required]
        [MaxLength(100)]
        public string Action { get; set; } = string.Empty;

        /// <summary>
        /// Entity type affected (Reservation, Scope, User, System, etc.)
        /// </summary>
        [Required]
        [MaxLength(100)]
        public string EntityType { get; set; } = string.Empty;

        /// <summary>
        /// Entity ID affected (nullable for global actions)
        /// </summary>
        [MaxLength(100)]
        public string? EntityId { get; set; }

        /// <summary>
        /// Detailed description of the action
        /// </summary>
        [MaxLength(1000)]
        public string Details { get; set; } = string.Empty;

        /// <summary>
        /// Timestamp when action occurred (UTC)
        /// </summary>
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Client IP address
        /// </summary>
        [MaxLength(45)] // IPv6 support
        public string? IPAddress { get; set; }

        /// <summary>
        /// User agent string
        /// </summary>
        [MaxLength(500)]
        public string? UserAgent { get; set; }

        /// <summary>
        /// Session ID for correlation
        /// </summary>
        [MaxLength(100)]
        public string? SessionId { get; set; }

        /// <summary>
        /// Request correlation ID
        /// </summary>
        [MaxLength(100)]
        public string? CorrelationId { get; set; }

        /// <summary>
        /// Whether action was successful
        /// </summary>
        public bool IsSuccess { get; set; } = true;

        /// <summary>
        /// Error message if action failed
        /// </summary>
        [MaxLength(1000)]
        public string? ErrorMessage { get; set; }

        /// <summary>
        /// Severity level (Info, Warning, Error, Critical)
        /// </summary>
        [MaxLength(20)]
        public string Severity { get; set; } = "Info";

        /// <summary>
        /// Additional metadata as JSON (optional)
        /// </summary>
        public string? Metadata { get; set; }

        /// <summary>
        /// Data before change (JSON) - for update operations
        /// </summary>
        public string? DataBefore { get; set; }

        /// <summary>
        /// Data after change (JSON) - for create/update operations
        /// </summary>
        public string? DataAfter { get; set; }

        /// <summary>
        /// HTTP method used (GET, POST, PUT, DELETE)
        /// </summary>
        [MaxLength(10)]
        public string? HttpMethod { get; set; }

        /// <summary>
        /// Request path/endpoint
        /// </summary>
        [MaxLength(500)]
        public string? RequestPath { get; set; }

        /// <summary>
        /// HTTP status code
        /// </summary>
        public int? StatusCode { get; set; }

        /// <summary>
        /// Processing duration in milliseconds
        /// </summary>
        public long? DurationMs { get; set; }

        // Navigation properties
        /// <summary>
        /// User who performed the action (if applicable)
        /// </summary>
        public virtual AppUser? User { get; set; }

        // Calculated properties
        /// <summary>
        /// Whether this is a system-generated event
        /// </summary>
        public bool IsSystemEvent => UserId == null;

        /// <summary>
        /// Whether this is a security-related event
        /// </summary>
        public bool IsSecurityEvent => Action.Contains("LOGIN") ||
                                       Action.Contains("LOGOUT") ||
                                       Action.Contains("AUTH") ||
                                       Action.Contains("PERMISSION");

        /// <summary>
        /// Whether this is a data modification event
        /// </summary>
        public bool IsDataModification => Action.Contains("CREATE") ||
                                          Action.Contains("UPDATE") ||
                                          Action.Contains("DELETE");

        /// <summary>
        /// Friendly display of the audit log
        /// </summary>
        public string DisplaySummary => $"{Timestamp:yyyy-MM-dd HH:mm:ss} - {UserEmail} - {Action} - {EntityType}";

        /// <summary>
        /// Create audit log for successful action
        /// </summary>
        public static AuditLog CreateSuccess(
            string action,
            string entityType,
            string? entityId = null,
            string details = "",
            int? userId = null,
            string userEmail = "",
            string? ipAddress = null,
            string? userAgent = null,
            string? correlationId = null)
        {
            return new AuditLog
            {
                UserId = userId,
                UserEmail = userEmail,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = details,
                Timestamp = DateTime.UtcNow,
                IPAddress = ipAddress,
                UserAgent = userAgent,
                CorrelationId = correlationId,
                IsSuccess = true,
                Severity = "Info"
            };
        }

        /// <summary>
        /// Create audit log for failed action
        /// </summary>
        public static AuditLog CreateFailure(
            string action,
            string entityType,
            string errorMessage,
            string? entityId = null,
            string details = "",
            int? userId = null,
            string userEmail = "",
            string? ipAddress = null,
            string? userAgent = null,
            string? correlationId = null)
        {
            return new AuditLog
            {
                UserId = userId,
                UserEmail = userEmail,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = details,
                Timestamp = DateTime.UtcNow,
                IPAddress = ipAddress,
                UserAgent = userAgent,
                CorrelationId = correlationId,
                IsSuccess = false,
                ErrorMessage = errorMessage,
                Severity = "Error"
            };
        }

        /// <summary>
        /// Create audit log with data tracking
        /// </summary>
        public static AuditLog CreateWithDataTracking(
            string action,
            string entityType,
            string? entityId,
            string details,
            object? dataBefore,
            object? dataAfter,
            int? userId = null,
            string userEmail = "",
            string? ipAddress = null,
            string? correlationId = null)
        {
            return new AuditLog
            {
                UserId = userId,
                UserEmail = userEmail,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                Details = details,
                Timestamp = DateTime.UtcNow,
                IPAddress = ipAddress,
                CorrelationId = correlationId,
                IsSuccess = true,
                Severity = "Info",
                DataBefore = dataBefore != null ? System.Text.Json.JsonSerializer.Serialize(dataBefore) : null,
                DataAfter = dataAfter != null ? System.Text.Json.JsonSerializer.Serialize(dataAfter) : null
            };
        }

        /// <summary>
        /// Add HTTP context information
        /// </summary>
        public void AddHttpContext(string httpMethod, string requestPath, int statusCode, long durationMs)
        {
            HttpMethod = httpMethod;
            RequestPath = requestPath;
            StatusCode = statusCode;
            DurationMs = durationMs;
        }

        /// <summary>
        /// Add metadata as JSON
        /// </summary>
        public void AddMetadata(object metadata)
        {
            if (metadata != null)
            {
                Metadata = System.Text.Json.JsonSerializer.Serialize(metadata);
            }
        }

        /// <summary>
        /// Get metadata as typed object
        /// </summary>
        public T? GetMetadata<T>() where T : class
        {
            if (string.IsNullOrEmpty(Metadata))
                return null;

            try
            {
                return System.Text.Json.JsonSerializer.Deserialize<T>(Metadata);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Check if audit log matches filter criteria
        /// </summary>
        public bool MatchesFilter(string? userFilter = null, string? actionFilter = null,
            string? entityFilter = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            if (!string.IsNullOrEmpty(userFilter) &&
                !UserEmail.Contains(userFilter, StringComparison.OrdinalIgnoreCase))
                return false;

            if (!string.IsNullOrEmpty(actionFilter) &&
                !Action.Contains(actionFilter, StringComparison.OrdinalIgnoreCase))
                return false;

            if (!string.IsNullOrEmpty(entityFilter) &&
                !EntityType.Contains(entityFilter, StringComparison.OrdinalIgnoreCase))
                return false;

            if (fromDate.HasValue && Timestamp < fromDate.Value)
                return false;

            if (toDate.HasValue && Timestamp > toDate.Value)
                return false;

            return true;
        }
    }

    /// <summary>
    /// Audit action constants for consistency
    /// </summary>
    public static class AuditActions
    {
        // Authentication
        public const string LOGIN_SUCCESS = "LOGIN_SUCCESS";
        public const string LOGIN_FAILED = "LOGIN_FAILED";
        public const string LOGOUT = "LOGOUT";
        public const string PASSWORD_CHANGED = "PASSWORD_CHANGED";
        public const string PASSWORD_RESET = "PASSWORD_RESET";

        // DHCP Server Management
        public const string SERVER_CREATED = "SERVER_CREATED";
        public const string SERVER_UPDATED = "SERVER_UPDATED";
        public const string SERVER_DELETED = "SERVER_DELETED";
        public const string SERVER_CONNECTION_TEST = "SERVER_CONNECTION_TEST";
        public const string SERVER_SYNC = "SERVER_SYNC";

        // Scope Management
        public const string SCOPE_CREATED = "SCOPE_CREATED";
        public const string SCOPE_UPDATED = "SCOPE_UPDATED";
        public const string SCOPE_DELETED = "SCOPE_DELETED";
        public const string SCOPE_ENABLED = "SCOPE_ENABLED";
        public const string SCOPE_DISABLED = "SCOPE_DISABLED";

        // Reservation Management
        public const string RESERVATION_CREATED = "RESERVATION_CREATED";
        public const string RESERVATION_UPDATED = "RESERVATION_UPDATED";
        public const string RESERVATION_DELETED = "RESERVATION_DELETED";
        public const string BULK_IMPORT = "BULK_IMPORT";
        public const string RESERVATION_CONFLICT_RESOLVED = "RESERVATION_CONFLICT_RESOLVED";

        // User Management
        public const string USER_CREATED = "USER_CREATED";
        public const string USER_UPDATED = "USER_UPDATED";
        public const string USER_DELETED = "USER_DELETED";
        public const string USER_ROLE_CHANGED = "USER_ROLE_CHANGED";
        public const string USER_PERMISSIONS_CHANGED = "USER_PERMISSIONS_CHANGED";

        // System Events
        public const string SYSTEM_STARTUP = "SYSTEM_STARTUP";
        public const string SYSTEM_SHUTDOWN = "SYSTEM_SHUTDOWN";
        public const string DATABASE_MIGRATION = "DATABASE_MIGRATION";
        public const string BACKUP_CREATED = "BACKUP_CREATED";
        public const string BACKUP_RESTORED = "BACKUP_RESTORED";

        // Search & Query
        public const string SEARCH_PERFORMED = "SEARCH_PERFORMED";
        public const string REPORT_GENERATED = "REPORT_GENERATED";
        public const string DATA_EXPORTED = "DATA_EXPORTED";
        public const string AUDIT_LOG_CLEANUP = "AUDIT_LOG_CLEANUP";

        // Security Events
        public const string UNAUTHORIZED_ACCESS = "UNAUTHORIZED_ACCESS";
        public const string PERMISSION_DENIED = "PERMISSION_DENIED";
        public const string SUSPICIOUS_ACTIVITY = "SUSPICIOUS_ACTIVITY";
        public const string API_KEY_CREATED = "API_KEY_CREATED";
        public const string API_KEY_REVOKED = "API_KEY_REVOKED";
    }

    /// <summary>
    /// Entity type constants
    /// </summary>
    public static class AuditEntityTypes
    {
        public const string USER = "User";
        public const string SCOPE = "Scope";
        public const string RESERVATION = "Reservation";
        public const string DHCP_SERVER = "DhcpServer";
        public const string LEASE = "Lease";
        public const string SYSTEM = "System";
        public const string SESSION = "Session";
        public const string API = "API";
        public const string BACKUP = "Backup";
        public const string REPORT = "Report";
        public const string AUDIT_LOG = "AuditLog";
    }

    /// <summary>
    /// Severity level constants
    /// </summary>
    public static class AuditSeverity
    {
        public const string INFO = "Info";
        public const string WARNING = "Warning";
        public const string ERROR = "Error";
        public const string CRITICAL = "Critical";
        public const string DEBUG = "Debug";
    }
}