using Microsoft.AspNetCore.Mvc;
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
        /// ValueObject validation test endpoint
        /// </summary>
        [HttpPost("validate-ip")]
        public IActionResult ValidateIP([FromBody] string ipAddress)
        {
            _logger.LogInformation("IP validation request received");

            // Bu satır ValueObjectValidationException fırlatabilir
            var validIP = IPAddress.Create(ipAddress);

            _logger.LogInformation("IP validation successful: {IP}", validIP.Value);

            return Ok(new
            {
                message = "IP adresi geçerli",
                ip = validIP.Value,
                timestamp = DateTime.UtcNow
            });
        }

        /// <summary>
        /// MAC address validation test endpoint
        /// </summary>
        [HttpPost("validate-mac")]
        public IActionResult ValidateMAC([FromBody] string macAddress)
        {
            _logger.LogInformation("MAC validation request received");

            // Bu satır ValueObjectValidationException fırlatabilir
            var validMAC = MACAddress.Create(macAddress);

            _logger.LogInformation("MAC validation successful: {MAC}", validMAC.Value);

            return Ok(new
            {
                message = "MAC adresi geçerli",
                mac = validMAC.Value,
                normalized = validMAC.Value,
                timestamp = DateTime.UtcNow
            });
        }

        /// <summary>
        /// Genel exception test endpoint
        /// </summary>
        [HttpGet("simulate-error")]
        public IActionResult SimulateError()
        {
            _logger.LogWarning("Simulating an error for testing purposes");
            throw new InvalidOperationException("Bu bir test hatası - normal bir durum değil");
        }
    }
}