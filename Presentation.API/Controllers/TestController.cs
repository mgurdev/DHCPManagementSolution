using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Domain.ValueObjects;

namespace Presentation.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TestController : ControllerBase
    {
        private readonly ILogger<TestController> _logger;

        public TestController(ILogger<TestController> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Public endpoint - authentication gerekmez
        /// </summary>
        [HttpGet("public")]
        public IActionResult PublicEndpoint()
        {
            return Ok(new
            {
                message = "Bu endpoint herkese açık",
                timestamp = DateTime.UtcNow
            });
        }

        /// <summary>
        /// Authentication gerekli endpoint
        /// </summary>
        [HttpGet("authenticated")]
        [Authorize]
        public IActionResult AuthenticatedEndpoint()
        {
            var user = User.Identity?.Name ?? "Unknown";
            var roles = User.FindAll(System.Security.Claims.ClaimTypes.Role)
                .Select(c => c.Value).ToList();

            return Ok(new
            {
                message = "Bu endpoint authentication gerektirir",
                user = user,
                roles = roles,
                timestamp = DateTime.UtcNow
            });
        }

        /// <summary>
        /// Sadece Admin erişebilir
        /// </summary>
        [HttpGet("admin-only")]
        [Authorize(Policy = "AdminOnly")]
        public IActionResult AdminOnlyEndpoint()
        {
            var user = User.Identity?.Name ?? "Unknown";
            return Ok(new
            {
                message = "Bu endpoint sadece Admin kullanıcıları için",
                user = user,
                timestamp = DateTime.UtcNow
            });
        }

        /// <summary>
        /// Admin veya Viewer erişebilir
        /// </summary>
        [HttpGet("admin-or-viewer")]
        [Authorize(Policy = "ViewData")]
        public IActionResult AdminOrViewerEndpoint()
        {
            var user = User.Identity?.Name ?? "Unknown";
            var roles = User.FindAll(System.Security.Claims.ClaimTypes.Role)
                .Select(c => c.Value).ToList();

            return Ok(new
            {
                message = "Bu endpoint Admin veya Viewer kullanıcıları için",
                user = user,
                roles = roles,
                timestamp = DateTime.UtcNow
            });
        }

        /// <summary>
        /// ValueObject validation test endpoint
        /// </summary>
        [HttpPost("validate-ip")]
        [Authorize(Policy = "ViewData")]
        public IActionResult ValidateIP([FromBody] string ipAddress)
        {
            _logger.LogInformation("IP validation request received from user: {User}", User.Identity?.Name);

            // Bu satır ValueObjectValidationException fırlatabilir
            var validIP = IPAddress.Create(ipAddress);

            _logger.LogInformation("IP validation successful: {IP} by user: {User}",
                validIP.Value, User.Identity?.Name);

            return Ok(new
            {
                message = "IP adresi geçerli",
                ip = validIP.Value,
                validatedBy = User.Identity?.Name,
                timestamp = DateTime.UtcNow
            });
        }

        /// <summary>
        /// Dangerous operation - sadece Admin
        /// </summary>
        [HttpPost("dangerous-operation")]
        [Authorize(Policy = "AdminOnly")]
        public IActionResult DangerousOperation([FromBody] string operation)
        {
            _logger.LogWarning("Dangerous operation requested: {Operation} by admin: {Admin}",
                operation, User.Identity?.Name);

            return Ok(new
            {
                message = $"Tehlikeli işlem simülasyonu: {operation}",
                executedBy = User.Identity?.Name,
                warning = "Bu işlem sadece Admin kullanıcıları tarafından yapılabilir",
                timestamp = DateTime.UtcNow
            });
        }
    }
}