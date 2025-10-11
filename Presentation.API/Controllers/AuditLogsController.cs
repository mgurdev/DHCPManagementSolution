using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Application.Interfaces;
using Application.DTOs;
using Common.Models;
using System.Net;
using System.Security.Claims;
using Domain.Entities;

namespace Presentation.API.Controllers
{
    /// <summary>
    /// Audit Logs Management API
    /// Admin-only endpoints for comprehensive audit trail management
    /// </summary>
    [ApiController]
    [Route("api/v1/audit-logs")]
    [Authorize(Roles = "Admin")]
    [Produces("application/json")]
    [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Forbidden)]
    public class AuditLogsController : ControllerBase
    {
        private readonly IAuditService _auditService;
        private readonly ILogger<AuditLogsController> _logger;

        public AuditLogsController(IAuditService auditService, ILogger<AuditLogsController> logger)
        {
            _auditService = auditService;
            _logger = logger;
        }

        /// <summary>
        /// Search audit logs with filtering and pagination
        /// </summary>
        /// <param name="request">Search criteria</param>
        /// <returns>Paginated audit log results</returns>
        /// <response code="200">Returns audit log search results</response>
        /// <response code="400">Invalid search parameters</response>
        [HttpPost("search")]
        [ProducesResponseType(typeof(ApiResponse<AuditLogSearchResponse>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> SearchAuditLogs([FromBody] AuditLogSearchRequest request)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} searching audit logs - Page: {Page}, Term: {SearchTerm}",
                    GetCurrentUserEmail(), request.Page, request.SearchTerm);

                // Validate date range
                if (request.FromDate.HasValue && request.ToDate.HasValue &&
                    request.FromDate > request.ToDate)
                {
                    return BadRequest(ApiResponse.ErrorResult("FromDate, ToDate'ten büyük olamaz"));
                }

                // Perform search
                var result = await _auditService.SearchAuditLogsAsync(request);

                var response = ApiResponse<AuditLogSearchResponse>.SuccessResult(
                    result,
                    $"{result.TotalCount} audit log bulundu"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching audit logs");
                return StatusCode(500, ApiResponse.ErrorResult("Audit log arama hatası"));
            }
        }

        /// <summary>
        /// Get audit logs with simple GET request (for easy API calls)
        /// </summary>
        /// <param name="page">Page number</param>
        /// <param name="pageSize">Page size</param>
        /// <param name="searchTerm">Search term</param>
        /// <param name="action">Filter by action</param>
        /// <param name="entityType">Filter by entity type</param>
        /// <param name="isSuccess">Filter by success status</param>
        /// <param name="fromDate">Start date</param>
        /// <param name="toDate">End date</param>
        /// <param name="sortBy">Sort field</param>
        /// <param name="sortDesc">Sort descending</param>
        /// <returns>Audit logs</returns>
        /// <response code="200">Returns audit logs</response>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<AuditLogSearchResponse>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetAuditLogs(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            [FromQuery] string? searchTerm = null,
            [FromQuery] string? action = null,
            [FromQuery] string? entityType = null,
            [FromQuery] bool? isSuccess = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] string sortBy = "Timestamp",
            [FromQuery] bool sortDesc = true)
        {
            var searchRequest = new AuditLogSearchRequest
            {
                Page = Math.Max(1, page),
                PageSize = Math.Min(Math.Max(1, pageSize), 1000),
                SearchTerm = searchTerm,
                Action = action,
                EntityType = entityType,
                IsSuccess = isSuccess,
                FromDate = fromDate,
                ToDate = toDate,
                SortBy = sortBy,
                SortDescending = sortDesc
            };

            return await SearchAuditLogs(searchRequest);
        }

        /// <summary>
        /// Get audit statistics and dashboard data
        /// </summary>
        /// <param name="fromDate">Start date for statistics</param>
        /// <param name="toDate">End date for statistics</param>
        /// <returns>Audit statistics</returns>
        /// <response code="200">Returns audit statistics</response>
        [HttpGet("statistics")]
        [ProducesResponseType(typeof(ApiResponse<AuditLogStatsDto>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetAuditStatistics(
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} requesting audit statistics", GetCurrentUserEmail());

                var stats = await _auditService.GetAuditStatisticsAsync(fromDate, toDate);

                var response = ApiResponse<AuditLogStatsDto>.SuccessResult(
                    stats,
                    "Audit istatistikleri başarıyla alındı"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting audit statistics");
                return StatusCode(500, ApiResponse.ErrorResult("İstatistik verisi alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Get security events (login/logout/auth failures)
        /// </summary>
        /// <param name="maxResults">Maximum results to return</param>
        /// <returns>Security events</returns>
        /// <response code="200">Returns security events</response>
        [HttpGet("security-events")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<AuditLogDto>>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetSecurityEvents([FromQuery] int maxResults = 100)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} requesting security events", GetCurrentUserEmail());

                var events = await _auditService.GetSecurityEventsAsync(Math.Min(maxResults, 500));

                var response = ApiResponse<IEnumerable<AuditLogDto>>.SuccessResult(
                    events,
                    $"{events.Count()} security event bulundu"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting security events");
                return StatusCode(500, ApiResponse.ErrorResult("Security event verisi alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Get recent failed actions
        /// </summary>
        /// <param name="maxResults">Maximum results to return</param>
        /// <returns>Failed actions</returns>
        /// <response code="200">Returns failed actions</response>
        [HttpGet("failures")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<AuditLogDto>>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetRecentFailures([FromQuery] int maxResults = 100)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} requesting recent failures", GetCurrentUserEmail());

                var failures = await _auditService.GetRecentFailuresAsync(Math.Min(maxResults, 500));

                var response = ApiResponse<IEnumerable<AuditLogDto>>.SuccessResult(
                    failures,
                    $"{failures.Count()} failed action bulundu"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting recent failures");
                return StatusCode(500, ApiResponse.ErrorResult("Failure verisi alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Get slow requests (response time > 1 second)
        /// </summary>
        /// <param name="maxResults">Maximum results to return</param>
        /// <returns>Slow requests</returns>
        /// <response code="200">Returns slow requests</response>
        [HttpGet("slow-requests")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<AuditLogDto>>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetSlowRequests([FromQuery] int maxResults = 100)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} requesting slow requests", GetCurrentUserEmail());

                var slowRequests = await _auditService.GetSlowRequestsAsync(Math.Min(maxResults, 500));

                var response = ApiResponse<IEnumerable<AuditLogDto>>.SuccessResult(
                    slowRequests,
                    $"{slowRequests.Count()} slow request bulundu"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting slow requests");
                return StatusCode(500, ApiResponse.ErrorResult("Slow request verisi alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Get latest audit logs for real-time monitoring
        /// </summary>
        /// <param name="count">Number of logs to return</param>
        /// <returns>Latest audit logs</returns>
        /// <response code="200">Returns latest logs</response>
        [HttpGet("latest")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<AuditLogDto>>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetLatestLogs([FromQuery] int count = 50)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} requesting latest {Count} logs",
                    GetCurrentUserEmail(), count);

                var logs = await _auditService.GetLatestLogsAsync(Math.Min(count, 200));

                var response = ApiResponse<IEnumerable<AuditLogDto>>.SuccessResult(
                    logs,
                    $"{logs.Count()} son log alındı"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting latest logs");
                return StatusCode(500, ApiResponse.ErrorResult("Son loglar alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Get user activity history
        /// </summary>
        /// <param name="userId">User ID to get activity for</param>
        /// <param name="maxResults">Maximum results to return</param>
        /// <returns>User activity logs</returns>
        /// <response code="200">Returns user activity</response>
        /// <response code="404">User not found</response>
        [HttpGet("user-activity/{userId:int}")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<AuditLogDto>>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetUserActivity(int userId, [FromQuery] int maxResults = 100)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} requesting activity for user {UserId}",
                    GetCurrentUserEmail(), userId);

                var activity = await _auditService.GetUserActivityAsync(userId, Math.Min(maxResults, 500));

                if (!activity.Any())
                {
                    return NotFound(ApiResponse.ErrorResult($"User {userId} için aktivite bulunamadı"));
                }

                var response = ApiResponse<IEnumerable<AuditLogDto>>.SuccessResult(
                    activity,
                    $"User {userId} için {activity.Count()} aktivite bulundu"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user activity for user {UserId}", userId);
                return StatusCode(500, ApiResponse.ErrorResult("User aktivitesi alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Get entity change history
        /// </summary>
        /// <param name="entityType">Entity type (e.g., Reservation, Scope)</param>
        /// <param name="entityId">Entity ID</param>
        /// <returns>Entity change history</returns>
        /// <response code="200">Returns entity history</response>
        [HttpGet("entity-history/{entityType}/{entityId}")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<AuditLogDto>>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetEntityHistory(string entityType, string entityId)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} requesting history for {EntityType}:{EntityId}",
                    GetCurrentUserEmail(), entityType, entityId);

                // Get Domain entities first then convert to DTOs
                var domainHistory = await _auditService.GetEntityHistoryAsync(entityType, entityId);
                var history = domainHistory.Select(MapToDto).ToList();

                var response = ApiResponse<IEnumerable<AuditLogDto>>.SuccessResult(
                    history,
                    $"{entityType}:{entityId} için {history.Count} history record bulundu"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting entity history for {EntityType}:{EntityId}",
                    entityType, entityId);
                return StatusCode(500, ApiResponse.ErrorResult("Entity history alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Export audit logs to CSV or JSON format
        /// </summary>
        /// <param name="request">Export parameters</param>
        /// <returns>Exported file</returns>
        /// <response code="200">Returns exported file</response>
        /// <response code="400">Invalid export parameters</response>
        [HttpPost("export")]
        [ProducesResponseType(typeof(FileResult), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> ExportAuditLogs([FromBody] AuditLogExportRequest request)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} exporting audit logs - Format: {Format}, MaxRecords: {MaxRecords}",
                    GetCurrentUserEmail(), request.Format, request.MaxRecords);

                // Validate format
                var supportedFormats = new[] { "CSV", "JSON" };
                if (!supportedFormats.Contains(request.Format.ToUpperInvariant()))
                {
                    return BadRequest(ApiResponse.ErrorResult($"Desteklenmeyen format: {request.Format}. Desteklenen: CSV, JSON"));
                }

                // Generate export
                var fileData = await _auditService.ExportAuditLogsAsync(request);

                var fileName = request.FileName ??
                    $"audit-logs-{DateTime.UtcNow:yyyyMMdd-HHmmss}.{request.Format.ToLowerInvariant()}";

                var contentType = request.Format.ToUpperInvariant() switch
                {
                    "CSV" => "text/csv",
                    "JSON" => "application/json",
                    _ => "application/octet-stream"
                };

                // Log the export action
                await LogExportActionAsync(request);

                return File(fileData, contentType, fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting audit logs");
                return StatusCode(500, ApiResponse.ErrorResult("Export işlemi sırasında hata oluştu"));
            }
        }

        /// <summary>
        /// Get audit logs by correlation ID (for request tracing)
        /// </summary>
        /// <param name="correlationId">Correlation ID to search for</param>
        /// <returns>Correlated audit logs</returns>
        /// <response code="200">Returns correlated logs</response>
        /// <response code="404">No logs found</response>
        [HttpGet("correlation/{correlationId}")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<AuditLogDto>>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetLogsByCorrelationId(string correlationId)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} requesting logs for correlation ID: {CorrelationId}",
                    GetCurrentUserEmail(), correlationId);

                // Get Domain entities first then convert to DTOs
                var domainLogs = await _auditService.GetAuditLogsByCorrelationIdAsync(correlationId);
                var logs = domainLogs.Select(MapToDto).ToList();

                if (!logs.Any())
                {
                    return NotFound(ApiResponse.ErrorResult($"Correlation ID {correlationId} için log bulunamadı"));
                }

                var response = ApiResponse<IEnumerable<AuditLogDto>>.SuccessResult(
                    logs,
                    $"Correlation ID {correlationId} için {logs.Count} log bulundu"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting logs by correlation ID: {CorrelationId}", correlationId);
                return StatusCode(500, ApiResponse.ErrorResult("Correlation log verisi alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Clean up old audit logs (maintenance operation)
        /// </summary>
        /// <param name="beforeDate">Delete logs before this date</param>
        /// <param name="dryRun">Preview only, don't actually delete</param>
        /// <returns>Cleanup result</returns>
        /// <response code="200">Cleanup completed or previewed</response>
        /// <response code="400">Invalid parameters</response>
        [HttpDelete("cleanup")]
        [ProducesResponseType(typeof(ApiResponse<object>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> CleanupOldLogs(
            [FromQuery] DateTime beforeDate,
            [FromQuery] bool dryRun = true)
        {
            try
            {
                _logger.LogInformation("Admin {AdminEmail} requesting log cleanup before {BeforeDate}, DryRun: {DryRun}",
                    GetCurrentUserEmail(), beforeDate, dryRun);

                // Safety check - don't allow deletion of recent logs
                if (beforeDate > DateTime.UtcNow.AddDays(-30))
                {
                    return BadRequest(ApiResponse.ErrorResult("Güvenlik için son 30 günün logları silinemez"));
                }

                if (dryRun)
                {
                    // Preview mode - show what would be deleted
                    var count = await _auditService.GetAuditLogCountAsync(null, beforeDate);

                    var result = new
                    {
                        LogsToDelete = count,
                        BeforeDate = beforeDate,
                        DryRun = true,
                        Warning = "Bu işlem gerçek silme yapmaz, sadece önizleme gösterir"
                    };

                    return Ok(ApiResponse<object>.SuccessResult(result,
                        $"{count} log silinecek (önizleme modu)"));
                }
                else
                {
                    // Actually perform cleanup
                    await _auditService.CleanupOldLogsAsync(beforeDate);

                    var result = new
                    {
                        BeforeDate = beforeDate,
                        CleanupCompleted = true,
                        CompletedAt = DateTime.UtcNow
                    };

                    return Ok(ApiResponse<object>.SuccessResult(result,
                        "Cleanup işlemi başarıyla tamamlandı"));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during audit log cleanup");
                return StatusCode(500, ApiResponse.ErrorResult("Cleanup işlemi sırasında hata oluştu"));
            }
        }

        #region Private Helper Methods

        /// <summary>
        /// Map Domain AuditLog entity to DTO
        /// </summary>
        private static AuditLogDto MapToDto(Domain.Entities.AuditLog auditLog)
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
        /// Log the export action to audit trail
        /// </summary>
        private async Task LogExportActionAsync(AuditLogExportRequest request)
        {
            try
            {
                await _auditService.LogSuccessAsync(
                    action: AuditActions.DATA_EXPORTED,
                    entityType: AuditEntityTypes.AUDIT_LOG,
                    details: $"Exported audit logs in {request.Format} format, max records: {request.MaxRecords}",
                    userId: GetCurrentUserId(),
                    userEmail: GetCurrentUserEmail(),
                    ipAddress: GetClientIpAddress(),
                    correlationId: HttpContext.TraceIdentifier
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to log export action");
            }
        }

        /// <summary>
        /// Get current user ID from claims
        /// </summary>
        private int? GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            return userIdClaim != null && int.TryParse(userIdClaim.Value, out var id) ? id : null;
        }

        /// <summary>
        /// Get current user email from claims
        /// </summary>
        private string GetCurrentUserEmail()
        {
            return User.FindFirst(ClaimTypes.Email)?.Value ??
                   User.FindFirst(ClaimTypes.Name)?.Value ??
                   "Unknown";
        }

        /// <summary>
        /// Get client IP address
        /// </summary>
        private string GetClientIpAddress()
        {
            return Request.Headers["X-Forwarded-For"].FirstOrDefault() ??
                   Request.Headers["X-Real-IP"].FirstOrDefault() ??
                   HttpContext.Connection.RemoteIpAddress?.ToString() ??
                   "Unknown";
        }

        #endregion
    }
}