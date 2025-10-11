using Application.Interfaces;
using Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Net.Http;
using System.Security.Claims;

namespace Infrastructure.Middleware
{
    /// <summary>
    /// Middleware for automatic HTTP request auditing
    /// </summary>
    public class AuditMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<AuditMiddleware> _logger;
        private readonly IServiceProvider _serviceProvider;

        public AuditMiddleware(RequestDelegate next, ILogger<AuditMiddleware> logger, IServiceProvider serviceProvider)
        {
            _next = next;
            _logger = logger;
            _serviceProvider = serviceProvider;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // Skip audit for certain paths
            if (ShouldSkipAudit(context.Request.Path))
            {
                await _next(context);
                return;
            }

            var stopwatch = Stopwatch.StartNew();
            var correlationId = context.TraceIdentifier;

            try
            {
                // Set correlation ID in headers for tracing
                if (!context.Response.HasStarted)
                {
                    context.Response.Headers["X-Correlation-ID"] = correlationId;
                }

                await _next(context);
            }
            finally
            {
                stopwatch.Stop();
                await LogRequestAsync(context, stopwatch.ElapsedMilliseconds, correlationId);
            }
        }

        /// <summary>
        /// Log HTTP request details
        /// </summary>
        private async Task LogRequestAsync(HttpContext context, long durationMs, string correlationId)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var auditService = scope.ServiceProvider.GetService<IAuditService>();

                if (auditService == null) return;

                var user = context.User;
                var userId = GetUserId(user);
                var userEmail = GetUserEmail(user);
                var ipAddress = GetClientIpAddress(context);
                var userAgent = context.Request.Headers.UserAgent.ToString();

                // Determine action based on HTTP method and status
                var action = DetermineAction(context);
                var entityType = DetermineEntityType(context.Request.Path);
                var isSuccess = context.Response.StatusCode < 400;
                var severity = DetermineSeverity(context.Response.StatusCode);

                var auditLog = new AuditLog
                {
                    UserId = userId,
                    UserEmail = userEmail,
                    Action = action,
                    EntityType = entityType,
                    Details = $"{context.Request.Method} {context.Request.Path}",
                    Timestamp = DateTime.UtcNow,
                    IPAddress = ipAddress,
                    UserAgent = userAgent,
                    CorrelationId = correlationId,
                    IsSuccess = isSuccess,
                    Severity = severity,
                    HttpMethod = context.Request.Method,
                    RequestPath = context.Request.Path,
                    StatusCode = context.Response.StatusCode,
                    DurationMs = durationMs
                };

                // Add error message for failed requests
                if (!isSuccess)
                {
                    auditLog.ErrorMessage = $"HTTP {context.Response.StatusCode} - {GetStatusDescription(context.Response.StatusCode)}";
                }

                // Add metadata for significant requests
                if (ShouldIncludeMetadata(context))
                {
                    var metadata = new
                    {
                        Query = context.Request.QueryString.ToString(),
                        ContentType = context.Request.ContentType,
                        ContentLength = context.Request.ContentLength,
                        Protocol = context.Request.Protocol,
                        Scheme = context.Request.Scheme,
                        Host = context.Request.Host.ToString()
                    };
                    auditLog.AddMetadata(metadata);
                }

                await auditService.LogAsync(auditLog);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to log audit information for request {Method} {Path}",
                    context.Request.Method, context.Request.Path);
            }
        }

        /// <summary>
        /// Determine if audit should be skipped for this path
        /// </summary>
        private bool ShouldSkipAudit(PathString path)
        {
            var skipPaths = new[]
            {
                "/health",
                "/metrics",
                "/favicon.ico",
                "/swagger",
                "/_framework",
                "/css",
                "/js",
                "/images"
            };

            return skipPaths.Any(skipPath => path.StartsWithSegments(skipPath, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Determine action based on HTTP context
        /// </summary>
        private string DetermineAction(HttpContext context)
        {
            var method = context.Request.Method.ToUpper();
            var path = context.Request.Path.Value?.ToLower() ?? "";
            var statusCode = context.Response.StatusCode;

            //// Authentication related
            //if (path.Contains("/auth/login"))
            //    return statusCode == 200 ? AuditActions.LOGIN_SUCCESS : AuditActions.LOGIN_FAILED;

            //if (path.Contains("/auth/logout"))
            //    return AuditActions.LOGOUT;

            if (path.Contains("/auth/login"))
                return statusCode == 200 ? AuditActions.LOGIN_SUCCESS.ToString() : AuditActions.LOGIN_FAILED.ToString();

            if (path.Contains("/auth/logout"))
                return AuditActions.LOGOUT.ToString();

            // API requests
            if (path.StartsWith("/api/"))
            {
                return method switch
                {
                    "GET" => "API_READ",
                    "POST" => "API_CREATE",
                    "PUT" => "API_UPDATE",
                    "DELETE" => "API_DELETE",
                    "PATCH" => "API_PATCH",
                    _ => "API_REQUEST"
                };
            }

            // Web requests
            return method switch
            {
                "GET" => "WEB_VIEW",
                "POST" => "WEB_ACTION",
                "PUT" => "WEB_UPDATE",
                "DELETE" => "WEB_DELETE",
                _ => "WEB_REQUEST"
            };
        }

        /// <summary>
        /// Determine entity type from request path
        /// </summary>
        private string DetermineEntityType(PathString path)
        {
            var pathValue = path.Value?.ToLower() ?? "";

            if (pathValue.Contains("/reservations")) return AuditEntityTypes.RESERVATION;
            if (pathValue.Contains("/scopes")) return AuditEntityTypes.SCOPE;
            if (pathValue.Contains("/servers")) return AuditEntityTypes.DHCP_SERVER;
            if (pathValue.Contains("/users")) return AuditEntityTypes.USER;
            if (pathValue.Contains("/auth")) return AuditEntityTypes.SESSION;
            if (pathValue.Contains("/api")) return AuditEntityTypes.API;

            return "Web";
        }

        /// <summary>
        /// Determine severity based on status code
        /// </summary>
        private string DetermineSeverity(int statusCode)
        {
            return statusCode switch
            {
                >= 500 => AuditSeverity.ERROR,
                >= 400 => AuditSeverity.WARNING,
                _ => AuditSeverity.INFO
            };
        }

        /// <summary>
        /// Check if metadata should be included
        /// </summary>
        private bool ShouldIncludeMetadata(HttpContext context)
        {
            var statusCode = context.Response.StatusCode;
            var method = context.Request.Method;
            var path = context.Request.Path.Value ?? "";

            // Include metadata for errors, mutations, or sensitive operations
            return statusCode >= 400 ||
                   method != "GET" ||
                   path.Contains("/auth") ||
                   path.Contains("/admin");
        }

        /// <summary>
        /// Get user ID from claims
        /// </summary>
        private int? GetUserId(ClaimsPrincipal user)
        {
            var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier);
            return userIdClaim != null && int.TryParse(userIdClaim.Value, out var id) ? id : null;
        }

        /// <summary>
        /// Get user email from claims
        /// </summary>
        private string GetUserEmail(ClaimsPrincipal user)
        {
            return user.FindFirst(ClaimTypes.Email)?.Value ??
                   user.FindFirst(ClaimTypes.Name)?.Value ??
                   "Anonymous";
        }

        /// <summary>
        /// Get client IP address
        /// </summary>
        private string GetClientIpAddress(HttpContext context)
        {
            return context.Request.Headers["X-Forwarded-For"].FirstOrDefault() ??
                   context.Request.Headers["X-Real-IP"].FirstOrDefault() ??
                   context.Connection.RemoteIpAddress?.ToString() ??
                   "Unknown";
        }

        /// <summary>
        /// Get HTTP status description
        /// </summary>
        private string GetStatusDescription(int statusCode)
        {
            return statusCode switch
            {
                200 => "OK",
                201 => "Created",
                400 => "Bad Request",
                401 => "Unauthorized",
                403 => "Forbidden",
                404 => "Not Found",
                409 => "Conflict",
                500 => "Internal Server Error",
                _ => "Unknown"
            };
        }
    }
}