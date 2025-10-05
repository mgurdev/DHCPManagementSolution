using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Application.Interfaces;
using Application.DTOs;
using Common.Models;
using Presentation.API.Models;
using Infrastructure.Data;
using Domain.Entities;
using System.Net;

namespace Presentation.API.Controllers
{
    /// <summary>
    /// DHCP Scope Management API
    /// Provides comprehensive scope management for remote Windows DHCP servers
    /// </summary>
    [ApiController]
    [Route("api/v1/[controller]")]
    [Authorize]
    [Produces("application/json")]
    [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Forbidden)]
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
        /// Get all scopes with optional filtering and pagination
        /// </summary>
        /// <param name="parameters">Query parameters for filtering and pagination</param>
        /// <returns>Paginated list of scopes</returns>
        /// <response code="200">Returns the paginated scope list</response>
        /// <response code="400">Invalid query parameters</response>
        [HttpGet]
        [Authorize(Policy = "ViewData")]
        [ProducesResponseType(typeof(PaginatedResponse<ScopeListDto>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> GetScopes([FromQuery] ScopeQueryParameters parameters)
        {
            try
            {
                _logger.LogInformation("Getting scopes with parameters: {@Parameters} by user: {User}",
                    parameters, User.Identity?.Name);

                var traceId = HttpContext.TraceIdentifier;

                IEnumerable<ScopeListDto> scopes;

                // Apply filters
                if (!string.IsNullOrEmpty(parameters.Search))
                {
                    scopes = await _scopeService.SearchScopesAsync(parameters.Search);
                }
                else if (parameters.ServerId.HasValue)
                {
                    scopes = await _scopeService.GetScopesByServerAsync(parameters.ServerId.Value);
                }
                else
                {
                    scopes = await _scopeService.GetAllScopesAsync();
                }

                // Apply additional filters
                if (parameters.IsEnabled.HasValue)
                {
                    scopes = scopes.Where(s => s.IsEnabled == parameters.IsEnabled.Value);
                }

                if (parameters.HighUtilization == true)
                {
                    scopes = scopes.Where(s => s.IsHighlyUtilized);
                }

                // Apply sorting
                scopes = parameters.SortBy.ToLower() switch
                {
                    "name" => parameters.SortDesc ? scopes.OrderByDescending(s => s.Name) : scopes.OrderBy(s => s.Name),
                    "server" => parameters.SortDesc ? scopes.OrderByDescending(s => s.ServerName) : scopes.OrderBy(s => s.ServerName),
                    "utilization" => parameters.SortDesc ? scopes.OrderByDescending(s => s.UtilizationPercentage) : scopes.OrderBy(s => s.UtilizationPercentage),
                    "created" => parameters.SortDesc ? scopes.OrderByDescending(s => s.CreatedAt) : scopes.OrderBy(s => s.CreatedAt),
                    _ => scopes.OrderBy(s => s.Name)
                };

                // Apply pagination
                var totalCount = scopes.Count();
                var pagedScopes = scopes
                    .Skip((parameters.Page - 1) * parameters.PageSize)
                    .Take(parameters.PageSize)
                    .ToList();

                // ✅ Doğru kullanım
                var response = new PaginatedResponse<ScopeListDto>
                {
                    Success = true,
                    Message = "Scope listesi başarıyla alındı",
                    Data = pagedScopes,
                    Page = parameters.Page,
                    PageSize = parameters.PageSize,
                    TotalCount = totalCount,
                    TotalPages = (int)Math.Ceiling(totalCount / (double)parameters.PageSize),
                    TraceId = traceId
                };

                response.Metadata["highUtilizationCount"] = scopes.Count(s => s.IsHighlyUtilized);
                response.Metadata["filters"] = new
                {
                    parameters.ServerId,
                    parameters.Search,
                    parameters.IsEnabled,
                    parameters.HighUtilization
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving scopes");
                return StatusCode(500, ApiResponse.ErrorResult(
                    "Scope listesi alınırken hata oluştu",
                    new List<string> { "Sistem yöneticisi ile iletişime geçiniz" }
                ));
            }
        }

        /// <summary>
        /// Get scope by ID with full details
        /// </summary>
        /// <param name="id">Scope ID</param>
        /// <returns>Scope details</returns>
        /// <response code="200">Returns the scope details</response>
        /// <response code="404">Scope not found</response>
        [HttpGet("{id:int}")]
        [Authorize(Policy = "ViewData")]
        [ProducesResponseType(typeof(ApiResponse<ScopeDto>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetScope(int id)
        {
            try
            {
                _logger.LogInformation("Getting scope details: {ScopeId} by user: {User}", id, User.Identity?.Name);

                var scope = await _scopeService.GetScopeByIdAsync(id);
                if (scope == null)
                {
                    return NotFound(ApiResponse.ErrorResult($"ID {id} ile scope bulunamadı"));
                }

                var response = ApiResponse<ScopeDto>.SuccessResult(scope, "Scope detayları başarıyla alındı");
                response.TraceId = HttpContext.TraceIdentifier;

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving scope: {ScopeId}", id);
                return StatusCode(500, ApiResponse.ErrorResult("Scope detayları alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Create a new DHCP scope
        /// </summary>
        /// <param name="request">Scope creation request</param>
        /// <returns>Created scope details</returns>
        /// <response code="201">Scope created successfully</response>
        /// <response code="400">Invalid request data or business rule violation</response>
        /// <response code="409">Scope name conflict or IP range overlap</response>
        [HttpPost]
        [Authorize(Policy = "AdminOnly")]
        [ProducesResponseType(typeof(ApiResponse<ScopeDto>), (int)HttpStatusCode.Created)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Conflict)]
        public async Task<IActionResult> CreateScope([FromBody] CreateScopeRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values
                        .SelectMany(v => v.Errors)
                        .Select(e => e.ErrorMessage)
                        .ToList();

                    return BadRequest(ApiResponse.ErrorResult("Validation hatası", errors));
                }

                _logger.LogInformation("Creating new scope: {ScopeName} by admin: {AdminUser}",
                    request.Name, User.Identity?.Name);

                var command = new CreateScopeCommand
                {
                    ServerId = request.ServerId,
                    Name = request.Name,
                    Subnet = request.Subnet,
                    RangeStart = request.RangeStart,
                    RangeEnd = request.RangeEnd,
                    Description = request.Description ?? string.Empty,
                    IsEnabled = request.IsEnabled,
                    LeaseDuration = request.LeaseDuration,
                    DnsServer1 = request.DnsServer1,
                    DnsServer2 = request.DnsServer2,
                    DefaultGateway = request.DefaultGateway,
                    CreatedBy = User.Identity?.Name ?? "Unknown"
                };

                var result = await _scopeService.CreateScopeAsync(command);

                if (!result.Success)
                {
                    var statusCode = result.Errors.Any(e => e.Contains("çakış") || e.Contains("mevcut"))
                        ? HttpStatusCode.Conflict
                        : HttpStatusCode.BadRequest;

                    //var response = result.Warnings.Any()
                    //    ? ApiResponse<ScopeDto>.SuccessWithWarnings(null, result.Message, result.Warnings)
                    //    : ApiResponse<ScopeDto>.ErrorResult(result.Message, result.Errors);
                    var response = result.Warnings.Any()
    ? ApiResponse<ScopeDto>.SuccessWithWarnings((ScopeDto?)null, result.Message, result.Warnings)
    : ApiResponse<ScopeDto>.ErrorResult(result.Message, result.Errors);

                    response.TraceId = HttpContext.TraceIdentifier;
                    return StatusCode((int)statusCode, response);
                }

                // Audit log
                await LogAuditAsync("SCOPE_CREATED", "Scope", result.Scope!.Id.ToString(),
                    $"Scope created: {result.Scope.Name} ({result.Scope.RangeStart}-{result.Scope.RangeEnd}) on server {result.Scope.Server.Name}");

                var successResponse = result.Warnings.Any()
                    ? ApiResponse<ScopeDto>.SuccessWithWarnings(result.Scope, result.Message, result.Warnings)
                    : ApiResponse<ScopeDto>.SuccessResult(result.Scope, result.Message);

                successResponse.TraceId = HttpContext.TraceIdentifier;
                successResponse.Metadata["totalIPs"] = result.Scope.TotalIPCount;
                successResponse.Metadata["utilizationPercentage"] = 0.0;

                return CreatedAtAction(nameof(GetScope), new { id = result.Scope.Id }, successResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope creation");
                return StatusCode(500, ApiResponse.ErrorResult("Scope oluşturulurken beklenmedik hata oluştu"));
            }
        }

    
        [HttpPut("{id:int}")]
        [Authorize(Policy = "AdminOnly")]
        [ProducesResponseType(typeof(ApiResponse<ScopeDto>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Conflict)]
        public async Task<IActionResult> UpdateScope(int id, [FromBody] UpdateScopeRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values
                        .SelectMany(v => v.Errors)
                        .Select(e => e.ErrorMessage)
                        .ToList();

                    return BadRequest(ApiResponse.ErrorResult("Validation hatası", errors));
                }

                _logger.LogInformation("Updating scope: {ScopeId} by admin: {AdminUser}",
                    id, User.Identity?.Name);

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
                    if (result.Message.Contains("bulunamadı"))
                    {
                        return NotFound(ApiResponse.ErrorResult(result.Message, result.Errors));
                    }

                    var statusCode = result.Errors.Any(e => e.Contains("çakış"))
                        ? HttpStatusCode.Conflict
                        : HttpStatusCode.BadRequest;

                    var response = ApiResponse<ScopeDto>.ErrorResult(result.Message, result.Errors);
                    response.TraceId = HttpContext.TraceIdentifier;
                    return StatusCode((int)statusCode, response);
                }

                // Audit log
                await LogAuditAsync("SCOPE_UPDATED", "Scope", result.Scope!.Id.ToString(),
                    $"Scope updated: {result.Scope.Name}");

                var successResponse = result.Warnings.Any()
                    ? ApiResponse<ScopeDto>.SuccessWithWarnings(result.Scope, result.Message, result.Warnings)
                    : ApiResponse<ScopeDto>.SuccessResult(result.Scope, result.Message);

                successResponse.TraceId = HttpContext.TraceIdentifier;
                return Ok(successResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope update");
                return StatusCode(500, ApiResponse.ErrorResult("Scope güncellenirken beklenmedik hata oluştu"));
            }
        }

        /// <summary>
        /// Delete a DHCP scope
        /// </summary>
        /// <param name="id">Scope ID</param>
        /// <returns>Deletion result</returns>
        /// <response code="200">Scope deleted successfully</response>
        /// <response code="404">Scope not found</response>
        /// <response code="409">Scope has active reservations or leases</response>
        [HttpDelete("{id:int}")]
        [Authorize(Policy = "AdminOnly")]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Conflict)]
        public async Task<IActionResult> DeleteScope(int id)
        {
            try
            {
                _logger.LogInformation("Deleting scope: {ScopeId} by admin: {AdminUser}",
                    id, User.Identity?.Name);

                var result = await _scopeService.DeleteScopeAsync(id, User.Identity?.Name ?? "Unknown");

                if (!result.Success)
                {
                    if (result.Message.Contains("bulunamadı"))
                    {
                        return NotFound(ApiResponse.ErrorResult(result.Message, result.Errors));
                    }

                    if (result.Warnings.Any())
                    {
                        var conflictResponse = ApiResponse.ErrorResult(result.Message, result.Errors);
                        conflictResponse.Warnings = result.Warnings;
                        conflictResponse.TraceId = HttpContext.TraceIdentifier;
                        return Conflict(conflictResponse);
                    }

                    return BadRequest(ApiResponse.ErrorResult(result.Message, result.Errors));
                }

                // Audit log
                await LogAuditAsync("SCOPE_DELETED", "Scope", id.ToString(),
                    $"Scope deleted: ID {id}");

                // ✅ Doğru kullanım
                var response = new ApiResponse
                {
                    Success = true,
                    Message = result.Message,
                    TraceId = HttpContext.TraceIdentifier
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope deletion");
                return StatusCode(500, ApiResponse.ErrorResult("Scope silinirken beklenmedik hata oluştu"));
            }
        }

        /// <summary>
        /// Toggle scope enabled/disabled state
        /// </summary>
        /// <param name="id">Scope ID</param>
        /// <param name="request">Toggle request</param>
        /// <returns>Updated scope state</returns>
        /// <response code="200">Scope state updated successfully</response>
        /// <response code="400">Invalid request</response>
        /// <response code="404">Scope not found</response>
        [HttpPatch("{id:int}/toggle")]
        [Authorize(Policy = "AdminOnly")]
        [ProducesResponseType(typeof(ApiResponse<ScopeDto>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> ToggleScopeState(int id, [FromBody] ToggleScopeRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values
                        .SelectMany(v => v.Errors)
                        .Select(e => e.ErrorMessage)
                        .ToList();

                    return BadRequest(ApiResponse.ErrorResult("Validation hatası", errors));
                }

                _logger.LogInformation("Toggling scope state: {ScopeId} to {State} by admin: {AdminUser}",
                    id, request.IsEnabled, User.Identity?.Name);

                var result = await _scopeService.ToggleScopeStateAsync(id, request.IsEnabled, User.Identity?.Name ?? "Unknown");

                if (!result.Success)
                {
                    if (result.Message.Contains("bulunamadı"))
                    {
                        return NotFound(ApiResponse.ErrorResult(result.Message, result.Errors));
                    }

                    return BadRequest(ApiResponse.ErrorResult(result.Message, result.Errors));
                }

                // Audit log
                var auditDetails = string.IsNullOrEmpty(request.Reason)
                    ? $"Scope state changed to: {(request.IsEnabled ? "Enabled" : "Disabled")}"
                    : $"Scope state changed to: {(request.IsEnabled ? "Enabled" : "Disabled")} - Reason: {request.Reason}";

                await LogAuditAsync("SCOPE_STATE_CHANGED", "Scope", id.ToString(), auditDetails);

                var response = ApiResponse<ScopeDto>.SuccessResult(result.Scope!, result.Message);
                response.TraceId = HttpContext.TraceIdentifier;
                response.Metadata["previousState"] = !request.IsEnabled;
                response.Metadata["newState"] = request.IsEnabled;
                response.Metadata["reason"] = request.Reason ?? "No reason provided";

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during scope state toggle");
                return StatusCode(500, ApiResponse.ErrorResult("Scope durumu değiştirilirken beklenmedik hata oluştu"));
            }
        }

        /// <summary>
        /// Get available IP addresses in scope
        /// </summary>
        /// <param name="id">Scope ID</param>
        /// <param name="count">Number of IPs to return (max 50)</param>
        /// <returns>List of available IP addresses</returns>
        /// <response code="200">Returns available IP addresses</response>
        /// <response code="400">Invalid count parameter</response>
        /// <response code="404">Scope not found</response>
        [HttpGet("{id:int}/available-ips")]
        [Authorize(Policy = "ViewData")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<string>>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetAvailableIPs(int id, [FromQuery] int count = 10)
        {
            try
            {
                if (count < 1 || count > 50)
                {
                    return BadRequest(ApiResponse.ErrorResult("Count parametresi 1-50 arasında olmalıdır"));
                }

                _logger.LogInformation("Getting available IPs for scope: {ScopeId}, count: {Count} by user: {User}",
                    id, count, User.Identity?.Name);

                var availableIPs = await _scopeService.GetAvailableIPAddressesAsync(id, count);

                if (!availableIPs.Any() && await _scopeService.GetScopeByIdAsync(id) == null)
                {
                    return NotFound(ApiResponse.ErrorResult($"ID {id} ile scope bulunamadı"));
                }

                var response = ApiResponse<IEnumerable<string>>.SuccessResult(
                    availableIPs,
                    $"{availableIPs.Count()} kullanılabilir IP adresi bulundu"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                response.Metadata["scopeId"] = id;
                response.Metadata["requestedCount"] = count;
                response.Metadata["actualCount"] = availableIPs.Count();

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting available IPs for scope: {ScopeId}", id);
                return StatusCode(500, ApiResponse.ErrorResult("Kullanılabilir IP'ler alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Check if an IP address is available in scope
        /// </summary>
        /// <param name="id">Scope ID</param>
        /// <param name="ipAddress">IP address to check</param>
        /// <returns>IP availability status</returns>
        /// <response code="200">Returns IP availability status</response>
        /// <response code="400">Invalid IP address format</response>
        /// <response code="404">Scope not found</response>
        [HttpGet("{id:int}/check-ip/{ipAddress}")]
        [Authorize(Policy = "ViewData")]
        [ProducesResponseType(typeof(ApiResponse<object>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> CheckIPAvailability(int id, string ipAddress)
        {
            try
            {
                // Validate IP address format
                if (!System.Net.IPAddress.TryParse(ipAddress, out _))
                {
                    return BadRequest(ApiResponse.ErrorResult("Geçersiz IP adresi formatı"));
                }

                _logger.LogInformation("Checking IP availability: {IPAddress} in scope: {ScopeId} by user: {User}",
                    ipAddress, id, User.Identity?.Name);

                var isAvailable = await _scopeService.IsIPAddressAvailableAsync(id, ipAddress);
                var scope = await _scopeService.GetScopeByIdAsync(id);

                if (scope == null)
                {
                    return NotFound(ApiResponse.ErrorResult($"ID {id} ile scope bulunamadı"));
                }

                var resultData = new
                {
                    ScopeId = id,
                    ScopeName = scope.Name,
                    IPAddress = ipAddress,
                    IsAvailable = isAvailable,
                    IsInRange = scope.RangeStart.CompareTo(ipAddress) <= 0 && scope.RangeEnd.CompareTo(ipAddress) >= 0,
                    CheckedAt = DateTime.UtcNow
                };

                var message = isAvailable
                    ? "IP adresi kullanılabilir"
                    : "IP adresi kullanımda veya kapsam dışında";

                var response = ApiResponse<object>.SuccessResult(resultData, message);
                response.TraceId = HttpContext.TraceIdentifier;

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking IP availability: {IPAddress} in scope: {ScopeId}", ipAddress, id);
                return StatusCode(500, ApiResponse.ErrorResult("IP kontrol edilirken hata oluştu"));
            }
        }

        /// <summary>
        /// Get scope statistics and metrics
        /// </summary>
        /// <param name="id">Scope ID</param>
        /// <returns>Scope statistics</returns>
        /// <response code="200">Returns scope statistics</response>
        /// <response code="404">Scope not found</response>
        [HttpGet("{id:int}/statistics")]
        [Authorize(Policy = "ViewData")]
        [ProducesResponseType(typeof(ApiResponse<object>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetScopeStatistics(int id)
        {
            try
            {
                _logger.LogInformation("Getting scope statistics: {ScopeId} by user: {User}",
                    id, User.Identity?.Name);

                var scope = await _scopeService.GetScopeByIdAsync(id);
                if (scope == null)
                {
                    return NotFound(ApiResponse.ErrorResult($"ID {id} ile scope bulunamadı"));
                }

                var statistics = new
                {
                    ScopeId = scope.Id,
                    ScopeName = scope.Name,
                    ServerName = scope.Server.Name,
                    IPRange = new
                    {
                        Start = scope.RangeStart,
                        End = scope.RangeEnd,
                        Total = scope.TotalIPCount
                    },
                    Usage = new
                    {
                        TotalIPs = scope.TotalIPCount,
                        UsedIPs = scope.UsedIPCount,
                        AvailableIPs = scope.AvailableIPCount,
                        UtilizationPercentage = Math.Round(scope.UtilizationPercentage, 2),
                        IsHighlyUtilized = scope.IsHighlyUtilized
                    },
                    Reservations = new
                    {
                        Count = scope.ReservationCount,
                        Percentage = scope.TotalIPCount > 0
                            ? Math.Round((double)scope.ReservationCount / scope.TotalIPCount * 100, 2)
                            : 0
                    },
                    ActiveLeases = new
                    {
                        Count = scope.ActiveLeaseCount,
                        Percentage = scope.TotalIPCount > 0
                            ? Math.Round((double)scope.ActiveLeaseCount / scope.TotalIPCount * 100, 2)
                            : 0
                    },
                    Health = new
                    {
                        Status = scope.IsEnabled ? "Active" : "Inactive",
                        State = scope.ScopeState,
                        UtilizationLevel = scope.UtilizationPercentage switch
                        {
                            >= 90 => "Critical",
                            >= 80 => "Warning",
                            >= 60 => "Normal",
                            _ => "Low"
                        }
                    },
                    Timestamps = new
                    {
                        CreatedAt = scope.CreatedAt,
                        LastSyncAt = scope.LastSyncAt,
                        StatisticsGeneratedAt = DateTime.UtcNow
                    }
                };

                var response = ApiResponse<object>.SuccessResult(statistics, "Scope istatistikleri başarıyla alındı");
                response.TraceId = HttpContext.TraceIdentifier;

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting scope statistics: {ScopeId}", id);
                return StatusCode(500, ApiResponse.ErrorResult("Scope istatistikleri alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Validate scope configuration without creating
        /// </summary>
        /// <param name="request">Scope configuration to validate</param>
        /// <returns>Validation result</returns>
        /// <response code="200">Validation completed</response>
        /// <response code="400">Validation errors found</response>
        [HttpPost("validate")]
        [Authorize(Policy = "AdminOnly")]
        [ProducesResponseType(typeof(ApiResponse<object>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> ValidateScopeConfiguration([FromBody] CreateScopeRequest request)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values
                        .SelectMany(v => v.Errors)
                        .Select(e => e.ErrorMessage)
                        .ToList();

                    return BadRequest(ApiResponse.ErrorResult("Validation hatası", errors));
                }

                _logger.LogInformation("Validating scope configuration: {ScopeName} by admin: {AdminUser}",
                    request.Name, User.Identity?.Name);

                var command = new CreateScopeCommand
                {
                    ServerId = request.ServerId,
                    Name = request.Name,
                    Subnet = request.Subnet,
                    RangeStart = request.RangeStart,
                    RangeEnd = request.RangeEnd,
                    Description = request.Description ?? string.Empty,
                    IsEnabled = request.IsEnabled,
                    LeaseDuration = request.LeaseDuration,
                    DnsServer1 = request.DnsServer1,
                    DnsServer2 = request.DnsServer2,
                    DefaultGateway = request.DefaultGateway,
                    CreatedBy = User.Identity?.Name ?? "Unknown"
                };

                var result = await _scopeService.ValidateScopeConfigurationAsync(command);

                var validationResult = new
                {
                    IsValid = result.Success,
                    ValidationErrors = result.Errors,
                    ValidationWarnings = result.Warnings,
                    ValidatedAt = DateTime.UtcNow
                };

                if (result.Success)
                {
                    var response = ApiResponse<object>.SuccessWithWarnings(
                        validationResult,
                        "Scope konfigürasyonu geçerli",
                        result.Warnings
                    );
                    response.TraceId = HttpContext.TraceIdentifier;
                    return Ok(response);
                }
                else
                {
                    var response = ApiResponse<object>.ErrorResult(result.Message, result.Errors);
                    response.Data = validationResult;
                    response.TraceId = HttpContext.TraceIdentifier;
                    return BadRequest(response);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating scope configuration");
                return StatusCode(500, ApiResponse.ErrorResult("Scope validation sırasında hata oluştu"));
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

        /// <summary>
        /// Get client IP address helper
        /// </summary>
        private string GetClientIpAddress()
        {
            return Request.Headers["X-Forwarded-For"].FirstOrDefault() ??
                   Request.Headers["X-Real-IP"].FirstOrDefault() ??
                   HttpContext.Connection.RemoteIpAddress?.ToString() ??
                   "Unknown";
        }
    }
}