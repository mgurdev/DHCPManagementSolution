using Microsoft.AspNetCore.Mvc;
using Application.Interfaces;
using Domain.Entities;
using System.Security.Claims;

namespace Presentation.API.Controllers
{
    /// <summary>
    /// Base controller with audit logging helpers
    /// </summary>
    public abstract class BaseController : ControllerBase
    {
        protected readonly IAuditService _auditService;

        protected BaseController(IAuditService auditService)
        {
            _auditService = auditService;
        }

        /// <summary>
        /// Log successful action
        /// </summary>
        protected async Task LogSuccessAsync(string action, string entityType, string? entityId = null, string details = "")
        {
            await _auditService.LogSuccessAsync(
                action: action,
                entityType: entityType,
                entityId: entityId,
                details: details,
                userId: GetCurrentUserId(),
                userEmail: GetCurrentUserEmail(),
                ipAddress: GetClientIpAddress(),
                userAgent: GetUserAgent(),
                correlationId: HttpContext.TraceIdentifier
            );
        }

        /// <summary>
        /// Log failed action
        /// </summary>
        protected async Task LogFailureAsync(string action, string entityType, string errorMessage, string? entityId = null, string details = "")
        {
            await _auditService.LogFailureAsync(
                action: action,
                entityType: entityType,
                errorMessage: errorMessage,
                entityId: entityId,
                details: details,
                userId: GetCurrentUserId(),
                userEmail: GetCurrentUserEmail(),
                ipAddress: GetClientIpAddress(),
                userAgent: GetUserAgent(),
                correlationId: HttpContext.TraceIdentifier
            );
        }

        /// <summary>
        /// Log data change with before/after tracking
        /// </summary>
        protected async Task LogDataChangeAsync(string action, string entityType, string? entityId, string details, object? dataBefore, object? dataAfter)
        {
            await _auditService.LogDataChangeAsync(
                action: action,
                entityType: entityType,
                entityId: entityId,
                details: details,
                dataBefore: dataBefore,
                dataAfter: dataAfter,
                userId: GetCurrentUserId(),
                userEmail: GetCurrentUserEmail(),
                ipAddress: GetClientIpAddress(),
                correlationId: HttpContext.TraceIdentifier
            );
        }

        /// <summary>
        /// Get current user ID
        /// </summary>
        protected int? GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            return userIdClaim != null && int.TryParse(userIdClaim.Value, out var id) ? id : null;
        }

        /// <summary>
        /// Get current user email
        /// </summary>
        protected string GetCurrentUserEmail()
        {
            return User.FindFirst(ClaimTypes.Email)?.Value ??
                   User.FindFirst(ClaimTypes.Name)?.Value ??
                   "Unknown";
        }

        /// <summary>
        /// Get client IP address
        /// </summary>
        protected string GetClientIpAddress()
        {
            return Request.Headers["X-Forwarded-For"].FirstOrDefault() ??
                   Request.Headers["X-Real-IP"].FirstOrDefault() ??
                   HttpContext.Connection.RemoteIpAddress?.ToString() ??
                   "Unknown";
        }

        /// <summary>
        /// Get user agent
        /// </summary>
        protected string GetUserAgent()
        {
            return Request.Headers.UserAgent.ToString();
        }
    }
}