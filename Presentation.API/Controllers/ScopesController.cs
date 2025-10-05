using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Application.Interfaces;
using Application.DTOs;
using Infrastructure.Data;
using Domain.Entities;

namespace Presentation.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // Base authentication required
    public class ScopesController : ControllerBase
    {
        private readonly IScopeService _scopeService;
        private readonly ILogger<ScopesController> _logger;
        private readonly ApplicationDbContext _context;

        public ScopesController(
            IScopeService scopeService,
            ILogger<ScopesController> logger,
            ApplicationDbContext context)
        {
            _scopeService = scopeService;
            _logger = logger;
            _context = context;
        }

        /// <summary>
        /// Tüm scope'ları listele - Admin ve Viewer görebilir
        /// </summary>
        [HttpGet]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> GetScopes([FromQuery] int? serverId = null, [FromQuery] string? search = null)
        {
            _logger.LogInformation("Getting scopes list. ServerId: {ServerId}, Search: {Search}, User: {User}",
                serverId, search, User.Identity?.Name);

            try
            {
                IEnumerable<ScopeListDto> scopes;

                if (!string.IsNullOrEmpty(search))
                {
                    scopes = await _scopeService.SearchScopesAsync(search);
                }
                else if (serverId.HasValue)
                {
                    scopes = await _scopeService.GetScopesByServerAsync(serverId.Value);
                }
                else
                {
                    scopes = await _scopeService.GetAllScopesAsync();
                }

                return Ok(new
                {
                    data = scopes,
                    count = scopes.Count(),
                    highUtilizationCount = scopes.Count(s => s.IsHighlyUtilized)
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving scopes");
                return StatusCode(500, new { message = "Scope listesi alınırken hata oluştu" });
            }
        }

        /// <summary>
        /// Specific scope detayı - Admin ve Viewer görebilir
        /// </summary>
        [HttpGet("{id:int}")]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> GetScope(int id)
        {
            _logger.LogInformation("Getting scope details: {ScopeId}", id);

            try
            {
                var scope = await _scopeService.GetScopeByIdAsync(id);
                if (scope == null)
                {
                    return NotFound(new { message = $"Scope with ID {id} not found" });
                }

                return Ok(scope);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving scope: {ScopeId}", id);
                return StatusCode(500, new { message = "Scope detayları alınırken hata oluştu" });
            }
        }

        /// <summary>
        /// Yeni scope oluştur - Sadece Admin
        /// </summary>
        [HttpPost]
        [Authorize(Policy = "AdminOnly")]
        public async Task<IActionResult> CreateScope([FromBody] CreateScopeRequest request)
        {
            _logger.LogInformation("Creating new scope: {ScopeName} by admin: {AdminUser}",
                request.Name, User.Identity?.Name);

            try
            {
                var command = new CreateScopeCommand
                {
                    ServerId = request.ServerId,
                    Name = request.Name,
                    Subnet = request.Subnet,
                    RangeStart = request.RangeStart,
                    RangeEnd = request.RangeEnd,
                    Description = request.Description ?? string.Empty,
                    IsEnabled = request.IsEnabled,
                    LeaseDuration = request.LeaseDuration ?? 8,
                    DnsServer1 = request.DnsServer1,
                    DnsServer2 = request.DnsServer2,
                    DefaultGateway = request.DefaultGateway,
                    CreatedBy = User.Identity?.Name ?? "Unknown"
                };

                var result = await _scopeService.CreateScopeAsync(command);

                if (!result.Success)
                {
                    return BadRequest(new
                    {
                        message = result.Message,
                        errors = result.Errors,
                        warnings = result.Warnings
                    });
                }

                // Audit log
                await LogAuditAsync("SCOPE_CREATED", "Scope", result.Scope!.Id.ToString(),
                    $"Scope created: {result.Scope.Name} ({result.Scope.RangeStart}-{result.Scope.RangeEnd}) on server {result.Scope.Server.Name}");

                return CreatedAtAction(nameof(GetScope), new { id = result.Scope.Id },
                    new
                    {
                        message = result.Message,
                        scope = result.Scope,
                        warnings = result.Warnings
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope creation");
                return StatusCode(500, new { message = "Scope oluşturulurken beklenmedik hata oluştu" });
            }
        }

        /// <summary>
        /// Scope güncelle - Sadece Admin
        /// </summary>
        [HttpPut("{id:int}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<IActionResult> UpdateScope(int id, [FromBody] UpdateScopeRequest request)
        {
            _logger.LogInformation("Updating scope: {ScopeId} by admin: {AdminUser}",
                id, User.Identity?.Name);

            try
            {
                var command = new UpdateScopeCommand
                {
                    Id = id,
                    Name = request.Name,
                    Subnet = request.Subnet,
                    RangeStart = request.RangeStart,
                    RangeEnd = request.RangeEnd,
                    Description = request.Description,
                    IsEnabled = request.IsEnabled,
                    LeaseDuration = request.LeaseDuration,
                    DnsServer1 = request.DnsServer1,
                    DnsServer2 = request.DnsServer2,
                    DefaultGateway = request.DefaultGateway,
                    UpdatedBy = User.Identity?.Name ?? "Unknown"
                };

                var result = await _scopeService.UpdateScopeAsync(command);

                if (!result.Success)
                {
                    return BadRequest(new
                    {
                        message = result.Message,
                        errors = result.Errors,
                        warnings = result.Warnings
                    });
                }

                // Audit log
                await LogAuditAsync("SCOPE_UPDATED", "Scope", result.Scope!.Id.ToString(),
                    $"Scope updated: {result.Scope.Name}");

                return Ok(new
                {
                    message = result.Message,
                    scope = result.Scope,
                    warnings = result.Warnings
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope update");
                return StatusCode(500, new { message = "Scope güncellenirken beklenmedik hata oluştu" });
            }
        }

        /// <summary>
        /// Scope sil - Sadece Admin
        /// </summary>
        [HttpDelete("{id:int}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<IActionResult> DeleteScope(int id)
        {
            _logger.LogInformation("Deleting scope: {ScopeId} by admin: {AdminUser}",
                id, User.Identity?.Name);

            try
            {
                var result = await _scopeService.DeleteScopeAsync(id, User.Identity?.Name ?? "Unknown");

                if (!result.Success)
                {
                    if (result.Warnings.Any())
                    {
                        return Conflict(new
                        {
                            message = result.Message,
                            errors = result.Errors,
                            warnings = result.Warnings
                        });
                    }

                    return BadRequest(new
                    {
                        message = result.Message,
                        errors = result.Errors
                    });
                }

                // Audit log
                await LogAuditAsync("SCOPE_DELETED", "Scope", id.ToString(),
                    $"Scope deleted: ID {id}");

                return Ok(new { message = result.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope deletion");
                return StatusCode(500, new { message = "Scope silinirken beklenmedik hata oluştu" });
            }
        }

        /// <summary>
        /// Scope durumunu değiştir (Enable/Disable) - Sadece Admin
        /// </summary>
        [HttpPatch("{id:int}/toggle")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<IActionResult> ToggleScopeState(int id, [FromBody] ToggleScopeRequest request)
        {
            _logger.LogInformation("Toggling scope state: {ScopeId} to {State} by admin: {AdminUser}",
                id, request.IsEnabled, User.Identity?.Name);

            try
            {
                var result = await _scopeService.ToggleScopeStateAsync(id, request.IsEnabled, User.Identity?.Name ?? "Unknown");

                if (!result.Success)
                {
                    return BadRequest(new
                    {
                        message = result.Message,
                        errors = result.Errors
                    });
                }

                // Audit log
                await LogAuditAsync("SCOPE_STATE_CHANGED", "Scope", id.ToString(),
                    $"Scope state changed to: {(request.IsEnabled ? "Enabled" : "Disabled")}");

                return Ok(new
                {
                    message = result.Message,
                    scope = result.Scope
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope state toggle");
                return StatusCode(500, new { message = "Scope durumu değiştirilirken beklenmedik hata oluştu" });
            }
        }

        /// <summary>
        /// Scope'taki kullanılabilir IP'leri getir - Admin ve Viewer görebilir
        /// </summary>
        [HttpGet("{id:int}/available-ips")]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> GetAvailableIPs(int id, [FromQuery] int count = 10)
        {
            _logger.LogInformation("Getting available IPs for scope: {ScopeId}, count: {Count}", id, count);

            try
            {
                var availableIPs = await _scopeService.GetAvailableIPAddressesAsync(id, count);

                return Ok(new
                {
                    scopeId = id,
                    availableIPs = availableIPs,
                    count = availableIPs.Count()
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting available IPs for scope: {ScopeId}", id);
                return StatusCode(500, new { message = "Kullanılabilir IP'ler alınırken hata oluştu" });
            }
        }

        /// <summary>
        /// IP adresinin kullanılabilirliğini kontrol et - Admin ve Viewer kullanabilir
        /// </summary>
        [HttpGet("{id:int}/check-ip/{ipAddress}")]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> CheckIPAvailability(int id, string ipAddress)
        {
            _logger.LogInformation("Checking IP availability: {IPAddress} in scope: {ScopeId}", ipAddress, id);

            try
            {
                var isAvailable = await _scopeService.IsIPAddressAvailableAsync(id, ipAddress);

                return Ok(new
                {
                    scopeId = id,
                    ipAddress = ipAddress,
                    isAvailable = isAvailable,
                    message = isAvailable ? "IP adresi kullanılabilir" : "IP adresi kullanımda veya geçersiz"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking IP availability: {IPAddress} in scope: {ScopeId}", ipAddress, id);
                return StatusCode(500, new { message = "IP kontrol edilirken hata oluştu" });
            }
        }

        /// <summary>
        /// Audit log helper method
        /// </summary>
        private async Task LogAuditAsync(string action, string entityType, string entityId, string details)
        {
            try
            {
                var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
                var userId = userIdClaim != null && int.TryParse(userIdClaim.Value, out var id) ? id : (int?)null;
                var userEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "Unknown";

                var auditLog = new AuditLog
                {
                    UserId = userId,
                    UserEmail = userEmail,
                    Action = action,
                    EntityType = entityType,
                    EntityId = entityId,
                    Details = details,
                    IPAddress = GetClientIpAddress(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    Timestamp = DateTime.UtcNow,
                    IsSuccess = true
                };

                _context.AuditLogs.Add(auditLog);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to write audit log for action: {Action}", action);
            }
        }

        private string GetClientIpAddress()
        {
            return Request.Headers["X-Forwarded-For"].FirstOrDefault() ??
                   Request.Headers["X-Real-IP"].FirstOrDefault() ??
                   HttpContext.Connection.RemoteIpAddress?.ToString() ??
                   "Unknown";
        }
    }

    // Request models
    public class CreateScopeRequest
    {
        public int ServerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Subnet { get; set; } = string.Empty;
        public string RangeStart { get; set; } = string.Empty;
        public string RangeEnd { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsEnabled { get; set; } = true;
        public int? LeaseDuration { get; set; } = 8;
        public string? DnsServer1 { get; set; }
        public string? DnsServer2 { get; set; }
        public string? DefaultGateway { get; set; }
    }

    public class UpdateScopeRequest
    {
        public string? Name { get; set; }
        public string? Subnet { get; set; }
        public string? RangeStart { get; set; }
        public string? RangeEnd { get; set; }
        public string? Description { get; set; }
        public bool? IsEnabled { get; set; }
        public int? LeaseDuration { get; set; }
        public string? DnsServer1 { get; set; }
        public string? DnsServer2 { get; set; }
        public string? DefaultGateway { get; set; }
    }

    public class ToggleScopeRequest
    {
        public bool IsEnabled { get; set; }
    }
}