using Common.Exceptions;
using Domain.Entities;
using Domain.Services;
using Domain.ValueObjects;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Presentation.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // Base authentication required
    public class ScopesController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ScopesController> _logger;

        public ScopesController(ApplicationDbContext context, ILogger<ScopesController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Tüm scope'ları listele - Admin ve Viewer görebilir
        /// </summary>
        [HttpGet]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> GetScopes()
        {
            _logger.LogInformation("Getting scopes list requested by: {User}", User.Identity?.Name);

            var scopes = await _context.Scopes
                .Include(s => s.Server)
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Subnet,
                    RangeStart = s.RangeStart.Value,
                    RangeEnd = s.RangeEnd.Value,
                    s.Description,
                    s.IsEnabled,
                    s.CreatedAt,
                    Server = new
                    {
                        s.Server.Id,
                        s.Server.Name,
                        s.Server.HostName
                    },
                    ReservationCount = s.Reservations.Count,
                    LeaseCount = s.Leases.Count
                })
                .ToListAsync();

            return Ok(scopes);
        }

        /// <summary>
        /// Specific scope detayı - Admin ve Viewer görebilir
        /// </summary>
        [HttpGet("{id:int}")]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> GetScope(int id)
        {
            var scope = await _context.Scopes
                .Include(s => s.Server)
                .Include(s => s.Reservations)
                .Include(s => s.Leases)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (scope == null)
            {
                return NotFound($"Scope with ID {id} not found");
            }

            var scopeDto = new
            {
                scope.Id,
                scope.Name,
                scope.Subnet,
                RangeStart = scope.RangeStart.Value,
                RangeEnd = scope.RangeEnd.Value,
                scope.Description,
                scope.IsEnabled,
                scope.CreatedAt,
                scope.LastSyncAt,
                Server = new
                {
                    scope.Server.Id,
                    scope.Server.Name,
                    scope.Server.HostName
                },
                Reservations = scope.Reservations.Select(r => new
                {
                    r.Id,
                    IPAddress = r.IPAddress.Value,
                    MACAddress = r.MACAddress.Value,
                    r.HostName,
                    r.Description,
                    r.CreatedAt
                }),
                ActiveLeases = scope.Leases.Where(l => !l.IsExpired).Select(l => new
                {
                    l.Id,
                    IPAddress = l.IPAddress.Value,
                    MACAddress = l.MACAddress.Value,
                    l.ClientName,
                    l.Status,
                    l.LeaseEnd,
                    IsExpiringSoon = l.IsExpiringSoon
                })
            };

            return Ok(scopeDto);
        }

        /// <summary>
        /// Yeni scope oluştur - Sadece Admin
        /// </summary>
        // CreateScope method'u güncelle (business rules ile)
        [HttpPost]
        [Authorize(Policy = "AdminOnly")]
        public async Task<IActionResult> CreateScope([FromBody] CreateScopeRequest request)
        {
            _logger.LogInformation("Creating new scope: {ScopeName} by admin: {AdminUser}",
                request.Name, User.Identity?.Name);

            // Server existence check
            var server = await _context.DhcpServers.FindAsync(request.ServerId);
            if (server == null)
            {
                return BadRequest(new { message = "Belirtilen DHCP sunucusu bulunamadı" });
            }

            // Get existing scopes for validation
            var existingScopes = await _context.Scopes
                .Where(s => s.ServerId == request.ServerId)
                .ToListAsync();

            try
            {
                // Create scope using domain factory method (includes validation)
                var scope = Scope.Create(
                    serverId: request.ServerId,
                    name: request.Name,
                    subnet: request.Subnet,
                    rangeStart: request.RangeStart,
                    rangeEnd: request.RangeEnd,
                    description: request.Description ?? string.Empty,
                    isEnabled: request.IsEnabled,
                    leaseDuration: request.LeaseDuration ?? 8
                );

                // Business rule validations
                var scopeValidationService = HttpContext.RequestServices.GetRequiredService<IScopeValidationService>();

                // Name uniqueness check
                if (!scopeValidationService.IsNameUniqueWithinServer(scope.Name, scope.ServerId, existingScopes))
                {
                    return BadRequest(new { message = "Bu sunucuda aynı isimle scope zaten mevcut" });
                }

                // Overlap check
                if (await scopeValidationService.HasOverlapWithExistingScopesAsync(scope, existingScopes))
                {
                    var overlapping = await scopeValidationService.GetOverlappingScopesAsync(scope, existingScopes);
                    var overlappingNames = string.Join(", ", overlapping.Select(s => s.Name));

                    return BadRequest(new
                    {
                        message = "IP aralığı mevcut scope'larla çakışıyor",
                        overlappingScopes = overlappingNames
                    });
                }

                _context.Scopes.Add(scope);
                await _context.SaveChangesAsync();

                // Audit log
                await LogAuditAsync("SCOPE_CREATED", "Scope", scope.Id.ToString(),
                    $"Scope created: {scope.Name} ({scope.RangeStart.Value}-{scope.RangeEnd.Value}) on server {server.Name}");

                _logger.LogInformation("Scope created successfully: {ScopeId} - {ScopeName} with range {RangeStart}-{RangeEnd}",
                    scope.Id, scope.Name, scope.RangeStart.Value, scope.RangeEnd.Value);

                return CreatedAtAction(nameof(GetScope), new { id = scope.Id },
                    new
                    {
                        message = "Scope başarıyla oluşturuldu",
                        scopeId = scope.Id,
                        totalIPs = scope.TotalIPCount,
                        utilizationPercentage = 0.0
                    });
            }
            catch (ValueObjectValidationException ex) // 🎯 Önce daha spesifik olanı!
            {
                _logger.LogWarning("ValueObject validation failed for scope creation: {Error}", ex.Message);
                return BadRequest(new
                {
                    message = ex.Message,
                    property = ex.PropertyName,
                    invalidValue = ex.InvalidValue
                });
            }
            catch (DomainException ex)
            {
                _logger.LogWarning("Domain validation failed for scope creation: {Error}", ex.Message);
                return BadRequest(new { message = ex.Message });
            }
        }

        /// <summary>
        /// Scope güncelle - Sadece Admin
        /// </summary>
        [HttpPut("{id:int}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<IActionResult> UpdateScope(int id, [FromBody] UpdateScopeRequest request)
        {
            var scope = await _context.Scopes.Include(s => s.Server).FirstOrDefaultAsync(s => s.Id == id);
            if (scope == null)
            {
                return NotFound($"Scope with ID {id} not found");
            }

            _logger.LogInformation("Updating scope: {ScopeId} by admin: {AdminUser}",
                id, User.Identity?.Name);

            // Update ValueObjects with validation
            try
            {
                if (!string.IsNullOrEmpty(request.RangeStart))
                    scope.RangeStart = IPAddress.Create(request.RangeStart);
                if (!string.IsNullOrEmpty(request.RangeEnd))
                    scope.RangeEnd = IPAddress.Create(request.RangeEnd);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = $"IP adresi formatı hatalı: {ex.Message}" });
            }

            // Update other properties
            if (!string.IsNullOrEmpty(request.Name))
                scope.Name = request.Name;
            if (!string.IsNullOrEmpty(request.Subnet))
                scope.Subnet = request.Subnet;
            if (!string.IsNullOrEmpty(request.Description))
                scope.Description = request.Description;

            scope.IsEnabled = request.IsEnabled;

            await _context.SaveChangesAsync();

            // Audit log
            await LogAuditAsync("SCOPE_UPDATED", "Scope", scope.Id.ToString(),
                $"Scope updated: {scope.Name}");

            return Ok(new { message = "Scope başarıyla güncellendi" });
        }

        /// <summary>
        /// Scope sil - Sadece Admin
        /// </summary>
        [HttpDelete("{id:int}")]
        [Authorize(Policy = "AdminOnly")]
        public async Task<IActionResult> DeleteScope(int id)
        {
            var scope = await _context.Scopes
                .Include(s => s.Reservations)
                .Include(s => s.Leases)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (scope == null)
            {
                return NotFound($"Scope with ID {id} not found");
            }

            // Check for active reservations/leases
            if (scope.Reservations.Any() || scope.Leases.Any(l => !l.IsExpired))
            {
                return BadRequest(new
                {
                    message = "Aktif rezervasyon veya kiralama bulunan scope silinemez",
                    reservationCount = scope.Reservations.Count,
                    activeLeaseCount = scope.Leases.Count(l => !l.IsExpired)
                });
            }

            _logger.LogWarning("Deleting scope: {ScopeId} - {ScopeName} by admin: {AdminUser}",
                id, scope.Name, User.Identity?.Name);

            _context.Scopes.Remove(scope);
            await _context.SaveChangesAsync();

            // Audit log
            await LogAuditAsync("SCOPE_DELETED", "Scope", scope.Id.ToString(),
                $"Scope deleted: {scope.Name}");

            return Ok(new { message = "Scope başarıyla silindi" });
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
        public bool IsEnabled { get; set; } = true;
    }
}