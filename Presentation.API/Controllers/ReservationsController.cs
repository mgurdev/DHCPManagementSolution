using Application.DTOs;
using Application.Interfaces;
using Common.Models;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Presentation.API.Models;
using Presentation.API.Validation;
using System.ComponentModel.DataAnnotations;
using System.Net;


namespace Presentation.API.Controllers
{
    /// <summary>
    /// DHCP Reservation Management API
    /// Provides comprehensive reservation management including bulk import
    /// </summary>
    [ApiController]
    [Route("api/v1/[controller]")]
    [Authorize]
    [Produces("application/json")]
    [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Forbidden)]
    public class ReservationsController : ControllerBase
    {
        private readonly IReservationService _reservationService;
        private readonly IBulkImportService _bulkImportService;
        private readonly ILogger<ReservationsController> _logger;
        private readonly ApplicationDbContext _context;

        public ReservationsController(
            IReservationService reservationService,
            IBulkImportService bulkImportService,
            ILogger<ReservationsController> logger,
            ApplicationDbContext context)
        {
            _reservationService = reservationService;
            _bulkImportService = bulkImportService;
            _logger = logger;
            _context = context;
        }

        /// <summary>
        /// Create a new DHCP reservation
        /// </summary>
        /// <param name="request">Reservation creation request</param>
        /// <returns>Created reservation details</returns>
        /// <response code="201">Reservation created successfully</response>
        /// <response code="400">Invalid request data or business rule violation</response>
        /// <response code="409">IP/MAC address conflict</response>
        [HttpPost]
        [Authorize(Policy = "AdminOnly")]
        [ProducesResponseType(typeof(ApiResponse<ReservationDto>), (int)HttpStatusCode.Created)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.Conflict)]
        public async Task<IActionResult> CreateReservation([FromBody] CreateReservationRequest request)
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

                _logger.LogInformation("Creating reservation: {IPAddress}/{MACAddress} by admin: {AdminUser}",
                    request.IPAddress, request.MACAddress, User.Identity?.Name);

                var command = new CreateReservationCommand
                {
                    ScopeId = request.ScopeId,
                    IPAddress = request.IPAddress,
                    MACAddress = request.MACAddress,
                    HostName = request.HostName ?? string.Empty,
                    Description = request.Description ?? string.Empty,
                    ReservationType = request.ReservationType ?? "Dhcp",
                    ClientType = request.ClientType ?? "UnspecifiedClient",
                    IsActive = request.IsActive,
                    VendorClass = request.VendorClass,
                    UserClass = request.UserClass,
                    CreatedBy = User.Identity?.Name ?? "Unknown",
                    IgnoreConflicts = request.IgnoreConflicts
                };

                var result = await _reservationService.CreateReservationAsync(command);

                if (!result.Success)
                {
                    var statusCode = result.ConflictDetails.Any() || result.Warnings.Any()
                        ? HttpStatusCode.Conflict
                        : HttpStatusCode.BadRequest;

                    var response = ApiResponse<ReservationDto>.ErrorResult(result.Message, result.Errors);
                    response.Warnings = result.Warnings;
                    response.TraceId = HttpContext.TraceIdentifier;
                    response.Metadata["conflictDetails"] = result.ConflictDetails;
                    //response.Metadata["suggestedAlternativeIP"] = result.SuggestedAlternativeIP;
                    // Eğer SuggestedAlternativeIP null ise, metadata'ya boş bir string ata
                    response.Metadata["suggestedAlternativeIP"] = result.SuggestedAlternativeIP ?? string.Empty;

                    return StatusCode((int)statusCode, response);
                }

                // Audit log
                await LogAuditAsync("RESERVATION_CREATED", "Reservation", result.Reservation!.Id.ToString(),
                    $"Reservation created: {result.Reservation.IPAddress}/{result.Reservation.MACAddress} - {result.Reservation.HostName}");

                var successResponse = result.Warnings.Any()
                    ? ApiResponse<ReservationDto>.SuccessWithWarnings(result.Reservation, result.Message, result.Warnings)
                    : ApiResponse<ReservationDto>.SuccessResult(result.Reservation, result.Message);

                successResponse.TraceId = HttpContext.TraceIdentifier;

                return CreatedAtAction(nameof(GetReservation), new { id = result.Reservation.Id }, successResponse);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during reservation creation");
                return StatusCode(500, ApiResponse.ErrorResult("Rezervasyon oluşturulurken beklenmedik hata oluştu"));
            }
        }

        /// <summary>
        /// Validate CSV file for bulk import
        /// </summary>
        /// <param name="scopeId">Target scope ID</param>
        /// <param name="csvFile">CSV file to validate</param>
        /// <returns>Validation result</returns>
        /// <response code="200">Validation completed</response>
        /// <response code="400">Invalid file or scope</response>
        [HttpPost("bulk-import/{scopeId:int}/validate")]
        [Authorize(Policy = "AdminOnly")]
        [ProducesResponseType(typeof(ApiResponse<CsvValidationResult>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> ValidateCsvFile(int scopeId, IFormFile csvFile)
        {
            try
            {
                _logger.LogInformation("Validating CSV file for bulk import. Scope: {ScopeId}, File: {FileName} by admin: {AdminUser}",
                    scopeId, csvFile?.FileName, User.Identity?.Name);

                if (csvFile == null)
                {
                    return BadRequest(ApiResponse.ErrorResult("CSV dosyası gereklidir"));
                }

                var validationResult = await _bulkImportService.ValidateCsvFileAsync(csvFile, scopeId);

                var response = ApiResponse<CsvValidationResult>.SuccessResult(
                    validationResult,
                    validationResult.IsValid ? "CSV dosyası geçerli" : "CSV dosyasında hatalar bulundu"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                response.Metadata["fileName"] = csvFile.FileName;
                response.Metadata["fileSize"] = csvFile.Length;

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating CSV file for scope: {ScopeId}", scopeId);
                return StatusCode(500, ApiResponse.ErrorResult("CSV validation sırasında hata oluştu"));
            }
        }

        /// <summary>
        /// Import reservations from CSV file
        /// </summary>
        /// <param name="scopeId">Target scope ID</param>
        /// <param name="csvFile">CSV file containing reservations</param>
        /// <param name="ignoreWarnings">Ignore warnings and proceed with import</param>
        /// <returns>Import result with detailed feedback</returns>
        /// <response code="200">Import completed (check result for success/failure details)</response>
        /// <response code="400">Invalid file or scope</response>
        [HttpPost("bulk-import/{scopeId:int}")]
        [Authorize(Policy = "AdminOnly")]
        [ProducesResponseType(typeof(ApiResponse<BulkImportResult>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.BadRequest)]
        public async Task<IActionResult> BulkImportFromCsv(
            int scopeId,
            IFormFile csvFile,
            [FromQuery] bool ignoreWarnings = false)
        {
            try
            {
                _logger.LogInformation("Starting bulk import from CSV. Scope: {ScopeId}, File: {FileName}, IgnoreWarnings: {IgnoreWarnings} by admin: {AdminUser}",
                    scopeId, csvFile?.FileName, ignoreWarnings, User.Identity?.Name);

                if (csvFile == null)
                {
                    return BadRequest(ApiResponse.ErrorResult("CSV dosyası gereklidir"));
                }

                var importResult = await _bulkImportService.ImportReservationsFromCsvAsync(
                    csvFile, scopeId, User.Identity?.Name ?? "Unknown", ignoreWarnings);

                // Audit log
                await LogAuditAsync("BULK_IMPORT", "Reservation", scopeId.ToString(),
                    $"Bulk import: {importResult.SuccessfulRows} successful, {importResult.FailedRows} failed from file {csvFile.FileName}");

                var response = ApiResponse<BulkImportResult>.SuccessResult(
                    importResult,
                    importResult.Message
                );

                response.TraceId = HttpContext.TraceIdentifier;
                response.Metadata["fileName"] = csvFile.FileName;
                response.Metadata["fileSize"] = csvFile.Length;
                response.Metadata["importId"] = importResult.ImportId;

                // Set appropriate status based on result
                var statusCode = importResult.Success ? HttpStatusCode.OK : HttpStatusCode.BadRequest;
                return StatusCode((int)statusCode, response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during bulk import for scope: {ScopeId}", scopeId);
                return StatusCode(500, ApiResponse.ErrorResult("Bulk import sırasında hata oluştu"));
            }
        }

        /// <summary>
        /// Get CSV template for bulk import
        /// </summary>
        /// <returns>CSV template file</returns>
        /// <response code="200">Returns CSV template</response>
        [HttpGet("bulk-import/template")]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> GetCsvTemplate()
        {
            try
            {
                _logger.LogInformation("Generating CSV template for user: {User}", User.Identity?.Name);

                var templateBytes = await _bulkImportService.GenerateCsvTemplateAsync();

                return File(templateBytes, "text/csv", "dhcp-reservations-template.csv");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating CSV template");
                return StatusCode(500, ApiResponse.ErrorResult("Template oluşturulurken hata oluştu"));
            }
        }

        /// <summary>
        /// Get CSV template information and instructions
        /// </summary>
        /// <returns>Template information</returns>
        /// <response code="200">Returns template information</response>
        [HttpGet("bulk-import/template-info")]
        [Authorize(Policy = "ViewData")]
        [ProducesResponseType(typeof(ApiResponse<CsvTemplateInfo>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetCsvTemplateInfo()
        {
            try
            {
                var templateInfo = await _bulkImportService.GetCsvTemplateInfoAsync();

                var response = ApiResponse<CsvTemplateInfo>.SuccessResult(
                    templateInfo,
                    "Template bilgileri başarıyla alındı"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting CSV template info");
                return StatusCode(500, ApiResponse.ErrorResult("Template bilgileri alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Get import history
        /// </summary>
        /// <param name="scopeId">Optional scope filter</param>
        /// <param name="maxResults">Maximum number of results</param>
        /// <returns>Import history</returns>
        /// <response code="200">Returns import history</response>
        [HttpGet("bulk-import/history")]
        [Authorize(Policy = "ViewData")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<BulkImportResult>>), (int)HttpStatusCode.OK)]
        public async Task<IActionResult> GetImportHistory(
            [FromQuery] int? scopeId = null,
            [FromQuery] int maxResults = 50)
        {
            try
            {
                _logger.LogInformation("Getting import history. ScopeId: {ScopeId}, MaxResults: {MaxResults} by user: {User}",
                    scopeId, maxResults, User.Identity?.Name);

                var history = await _bulkImportService.GetImportHistoryAsync(scopeId, maxResults);

                var response = ApiResponse<IEnumerable<BulkImportResult>>.SuccessResult(
                    history,
                    "Import geçmişi başarıyla alındı"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                response.Metadata["totalResults"] = history.Count();
                //response.Metadata["scopeFilter"] = scopeId;
                // Eğer scopeId null ise, metadata'ya -1 değerini ata (veya "All" gibi bir metin)
                response.Metadata["scopeFilter"] = scopeId ?? -1;

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting import history");
                return StatusCode(500, ApiResponse.ErrorResult("Import geçmişi alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Get specific import result details
        /// </summary>
        /// <param name="importId">Import ID</param>
        /// <returns>Import result details</returns>
        /// <response code="200">Returns import result</response>
        /// <response code="404">Import not found</response>
        [HttpGet("bulk-import/result/{importId}")]
        [Authorize(Policy = "ViewData")]
        [ProducesResponseType(typeof(ApiResponse<BulkImportResult>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetImportResult(string importId)
        {
            try
            {
                _logger.LogInformation("Getting import result: {ImportId} by user: {User}",
                    importId, User.Identity?.Name);

                var result = await _bulkImportService.GetImportResultAsync(importId);

                if (result == null)
                {
                    return NotFound(ApiResponse.ErrorResult($"Import ID {importId} bulunamadı"));
                }

                var response = ApiResponse<BulkImportResult>.SuccessResult(
                    result,
                    "Import sonucu başarıyla alındı"
                );

                response.TraceId = HttpContext.TraceIdentifier;
                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting import result: {ImportId}", importId);
                return StatusCode(500, ApiResponse.ErrorResult("Import sonucu alınırken hata oluştu"));
            }
        }

        /// <summary>
        /// Export sample data as CSV
        /// </summary>
        /// <param name="scopeId">Scope ID to export from</param>
        /// <param name="maxRows">Maximum rows to export</param>
        /// <returns>CSV file with sample data</returns>
        /// <response code="200">Returns CSV file</response>
        /// <response code="404">Scope not found</response>
        [HttpGet("bulk-import/{scopeId:int}/sample-export")]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> ExportSampleData(int scopeId, [FromQuery] int maxRows = 10)
        {
            try
            {
                _logger.LogInformation("Exporting sample data for scope: {ScopeId}, MaxRows: {MaxRows} by user: {User}",
                    scopeId, maxRows, User.Identity?.Name);

                var sampleBytes = await _bulkImportService.ExportSampleDataAsync(scopeId, maxRows);

                return File(sampleBytes, "text/csv", $"scope-{scopeId}-sample-data.csv");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting sample data for scope: {ScopeId}", scopeId);
                return StatusCode(500, ApiResponse.ErrorResult("Sample data export hatası"));
            }
        }

        /// <summary>
        /// Get reservation by ID with full details
        /// </summary>
        /// <param name="id">Reservation ID</param>
        /// <returns>Reservation details</returns>
        /// <response code="200">Returns the reservation details</response>
        /// <response code="404">Reservation not found</response>
        [HttpGet("{id:int}")] // Bu metot GetReservation olarak çağrılır
        [Authorize(Policy = "ViewData")]
        [ProducesResponseType(typeof(ApiResponse<ReservationDto>), (int)HttpStatusCode.OK)]
        [ProducesResponseType(typeof(ApiResponse), (int)HttpStatusCode.NotFound)]
        public async Task<IActionResult> GetReservation(int id)
        {
            try
            {
                _logger.LogInformation("Getting reservation details: {ReservationId} by user: {User}", id, User.Identity?.Name);

                var reservation = await _reservationService.GetReservationByIdAsync(id);

                if (reservation == null)
                {
                    return NotFound(ApiResponse.ErrorResult($"ID {id} ile rezervasyon bulunamadı"));
                }

                var response = ApiResponse<ReservationDto>.SuccessResult(reservation, "Rezervasyon detayları başarıyla alındı");
                response.TraceId = HttpContext.TraceIdentifier;

                return Ok(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving reservation: {ReservationId}", id);
                return StatusCode(500, ApiResponse.ErrorResult("Rezervasyon detayları alınırken beklenmedik hata oluştu"));
            }
        }



        // ... other existing methods (GetReservation, etc.) ...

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

    // Request models for single reservation
    public class CreateReservationRequest
    {
        /// <summary>
        /// Scope ID where reservation will be created
        /// </summary>
        [Required(ErrorMessage = "Scope ID gereklidir")]
        [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir Scope ID giriniz")]
        public int ScopeId { get; set; }

        /// <summary>
        /// IP address to reserve
        /// </summary>
        [Required(ErrorMessage = "IP adresi gereklidir")]
        [IPAddress(ErrorMessage = "Geçerli bir IP adresi giriniz")]
        public string IPAddress { get; set; } = string.Empty;

        /// <summary>
        /// MAC address of the device
        /// </summary>
        [Required(ErrorMessage = "MAC adresi gereklidir")]
        [RegularExpression(@"^[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}$",
            ErrorMessage = "Geçerli bir MAC adresi giriniz (örn: 00:11:22:33:44:55)")]
        public string MACAddress { get; set; } = string.Empty;

        /// <summary>
        /// Device hostname (optional)
        /// </summary>
        [StringLength(255, ErrorMessage = "Hostname maksimum 255 karakter olabilir")]
        public string? HostName { get; set; }

        /// <summary>
        /// Description (optional)
        /// </summary>
        [StringLength(500, ErrorMessage = "Açıklama maksimum 500 karakter olabilir")]
        public string? Description { get; set; }

        /// <summary>
        /// Reservation type
        /// </summary>
        [RegularExpression("^(Dhcp|Bootp|Both)$", ErrorMessage = "ReservationType Dhcp, Bootp veya Both olmalıdır")]
        public string? ReservationType { get; set; } = "Dhcp";

        /// <summary>
        /// Client type
        /// </summary>
        public string? ClientType { get; set; } = "UnspecifiedClient";

        /// <summary>
        /// Enable reservation immediately
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Vendor class (optional)
        /// </summary>
        [StringLength(255, ErrorMessage = "VendorClass maksimum 255 karakter olabilir")]
        public string? VendorClass { get; set; }

        /// <summary>
        /// User class (optional)
        /// </summary>
        [StringLength(255, ErrorMessage = "UserClass maksimum 255 karakter olabilir")]
        public string? UserClass { get; set; }

        /// <summary>
        /// Ignore conflicts and warnings
        /// </summary>
        public bool IgnoreConflicts { get; set; } = false;
    }
}