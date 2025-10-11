using System.ComponentModel.DataAnnotations;

namespace Application.DTOs
{
    /// <summary>
    /// Audit log data transfer object for API responses
    /// </summary>
    public class AuditLogDto
    {
        public long Id { get; set; }
        public int? UserId { get; set; }
        public string UserEmail { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string EntityType { get; set; } = string.Empty;
        public string? EntityId { get; set; }
        public string Details { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public string? IPAddress { get; set; }
        public string? UserAgent { get; set; }
        public string? CorrelationId { get; set; }
        public bool IsSuccess { get; set; }
        public string? ErrorMessage { get; set; }
        public string Severity { get; set; } = string.Empty;
        public string? HttpMethod { get; set; }
        public string? RequestPath { get; set; }
        public int? StatusCode { get; set; }
        public long? DurationMs { get; set; }

        // Display properties
        public string TimestampDisplay => Timestamp.ToString("yyyy-MM-dd HH:mm:ss UTC");
        public string DurationDisplay => DurationMs.HasValue ? $"{DurationMs}ms" : "N/A";
        public string SeverityBadgeClass => GetSeverityBadgeClass(Severity);
        public string ActionBadgeClass => GetActionBadgeClass(Action);
        public string StatusBadgeClass => IsSuccess ? "bg-green-100 text-green-800" : "bg-red-100 text-red-800";

        private static string GetSeverityBadgeClass(string severity) => severity switch
        {
            "Critical" => "bg-red-100 text-red-800",
            "Error" => "bg-red-100 text-red-700",
            "Warning" => "bg-yellow-100 text-yellow-800",
            "Info" => "bg-blue-100 text-blue-800",
            _ => "bg-gray-100 text-gray-600"
        };

        private static string GetActionBadgeClass(string action)
        {
            if (action.Contains("LOGIN") || action.Contains("SUCCESS"))
                return "bg-green-100 text-green-800";
            if (action.Contains("DELETE") || action.Contains("FAILED"))
                return "bg-red-100 text-red-800";
            if (action.Contains("CREATE"))
                return "bg-blue-100 text-blue-800";
            if (action.Contains("UPDATE"))
                return "bg-yellow-100 text-yellow-800";
            return "bg-gray-100 text-gray-600";
        }
    }

    /// <summary>
    /// Audit log search parameters
    /// </summary>
    public class AuditLogSearchRequest
    {
        /// <summary>
        /// Search term (searches across multiple fields)
        /// </summary>
        public string? SearchTerm { get; set; }

        /// <summary>
        /// Filter by user ID
        /// </summary>
        public int? UserId { get; set; }

        /// <summary>
        /// Filter by action type
        /// </summary>
        public string? Action { get; set; }

        /// <summary>
        /// Filter by entity type
        /// </summary>
        public string? EntityType { get; set; }

        /// <summary>
        /// Filter by success status
        /// </summary>
        public bool? IsSuccess { get; set; }

        /// <summary>
        /// Filter by severity level
        /// </summary>
        public string? Severity { get; set; }

        /// <summary>
        /// Start date for filtering (UTC)
        /// </summary>
        public DateTime? FromDate { get; set; }

        /// <summary>
        /// End date for filtering (UTC)
        /// </summary>
        public DateTime? ToDate { get; set; }

        /// <summary>
        /// Page number (1-based)
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "Page number must be greater than 0")]
        public int Page { get; set; } = 1;

        /// <summary>
        /// Page size (max 1000)
        /// </summary>
        [Range(1, 1000, ErrorMessage = "Page size must be between 1 and 1000")]
        public int PageSize { get; set; } = 50;

        /// <summary>
        /// Sort field
        /// </summary>
        public string SortBy { get; set; } = "Timestamp";

        /// <summary>
        /// Sort direction (true = descending)
        /// </summary>
        public bool SortDescending { get; set; } = true;

        /// <summary>
        /// Calculate skip count for pagination
        /// </summary>
        public int Skip => (Page - 1) * PageSize;
    }

    /// <summary>
    /// Audit log search response with pagination
    /// </summary>
    public class AuditLogSearchResponse
    {
        public List<AuditLogDto> Logs { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
        public bool HasNextPage { get; set; }
        public bool HasPreviousPage { get; set; }

        // Summary statistics
        public int SuccessfulCount { get; set; }
        public int FailedCount { get; set; }
        public int UniqueUsers { get; set; }
        public double AverageResponseTime { get; set; }

        public static AuditLogSearchResponse Create(
            List<AuditLogDto> logs,
            int totalCount,
            AuditLogSearchRequest request)
        {
            var totalPages = (int)Math.Ceiling((double)totalCount / request.PageSize);

            return new AuditLogSearchResponse
            {
                Logs = logs,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize,
                TotalPages = totalPages,
                HasNextPage = request.Page < totalPages,
                HasPreviousPage = request.Page > 1,
                SuccessfulCount = logs.Count(l => l.IsSuccess),
                FailedCount = logs.Count(l => !l.IsSuccess),
                UniqueUsers = logs.Where(l => l.UserId.HasValue).Select(l => l.UserId).Distinct().Count(),
                AverageResponseTime = logs.Where(l => l.DurationMs.HasValue).Any()
                    ? logs.Where(l => l.DurationMs.HasValue).Average(l => l.DurationMs!.Value)
                    : 0
            };
        }
    }

    /// <summary>
    /// Export request parameters
    /// </summary>
    public class AuditLogExportRequest
    {
        /// <summary>
        /// Search criteria for export
        /// </summary>
        public AuditLogSearchRequest SearchCriteria { get; set; } = new();

        /// <summary>
        /// Export format (CSV, JSON)
        /// </summary>
        [Required]
        public string Format { get; set; } = "CSV";

        /// <summary>
        /// Maximum records to export
        /// </summary>
        [Range(1, 50000, ErrorMessage = "Maximum 50,000 records can be exported")]
        public int MaxRecords { get; set; } = 10000;

        /// <summary>
        /// Custom filename (optional)
        /// </summary>
        public string? FileName { get; set; }
    }

    /// <summary>
    /// Dashboard statistics
    /// </summary>
    public class AuditLogStatsDto
    {
        public int TotalLogs { get; set; }
        public int TodayLogs { get; set; }
        public int SuccessfulActions { get; set; }
        public int FailedActions { get; set; }
        public int UniqueUsers { get; set; }
        public int SecurityEvents { get; set; }
        public double AverageResponseTime { get; set; }
        public int SlowRequests { get; set; }

        public double SuccessRate => TotalLogs > 0 ? (double)SuccessfulActions / TotalLogs * 100 : 0;
        public double ErrorRate => TotalLogs > 0 ? (double)FailedActions / TotalLogs * 100 : 0;
        public string SuccessRateDisplay => $"{SuccessRate:F1}%";

        // Top actions, users for dashboard
        public Dictionary<string, int> TopActions { get; set; } = new();
        public Dictionary<string, int> TopUsers { get; set; } = new();
        public Dictionary<string, int> HourlyActivity { get; set; } = new();
    }
}