using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Application.Interfaces;
using Common.Models;
using Domain.Entities;
using Infrastructure.Data;
using System.Text.Json;

namespace Presentation.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly SignInManager<AppUser> _signInManager;
        private readonly IJwtService _jwtService;
        private readonly ILogger<AuthController> _logger;
        private readonly ApplicationDbContext _context;

        public AuthController(
            UserManager<AppUser> userManager,
            SignInManager<AppUser> signInManager,
            IJwtService jwtService,
            ILogger<AuthController> logger,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _jwtService = jwtService;
            _logger = logger;
            _context = context;
        }

        /// <summary>
        /// Kullanıcı girişi - JWT token döndürür
        /// </summary>
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            _logger.LogInformation("Login attempt for email: {Email}", request.Email);

            // Model validation
            if (!ModelState.IsValid)
            {
                return BadRequest(new LoginResponse
                {
                    Success = false,
                    Message = "Geçersiz giriş bilgileri",
                });
            }

            // User'ı email ile bul
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                _logger.LogWarning("Login failed: User not found for email: {Email}", request.Email);
                await LogAuditAsync(null, "LOGIN_FAILED", "User", request.Email, "User not found");

                return Unauthorized(new LoginResponse
                {
                    Success = false,
                    Message = "Email veya şifre hatalı"
                });
            }

            // User aktif mi kontrol et
            if (!user.IsActive)
            {
                _logger.LogWarning("Login failed: Inactive user attempted login: {Email}", request.Email);
                await LogAuditAsync(user.Id, "LOGIN_FAILED", "User", user.Id.ToString(), "Inactive user");

                return Unauthorized(new LoginResponse
                {
                    Success = false,
                    Message = "Hesabınız devre dışı bırakılmış"
                });
            }

            // Password doğrulama
            var result = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);

            if (!result.Succeeded)
            {
                var errorMessage = result.IsLockedOut ? "Hesabınız geçici olarak kilitlenmiştir" :
                                  result.IsNotAllowed ? "Giriş izni bulunmamaktadır" :
                                  "Email veya şifre hatalı";

                _logger.LogWarning("Login failed for user {Email}: {Reason}", request.Email, result);
                await LogAuditAsync(user.Id, "LOGIN_FAILED", "User", user.Id.ToString(), errorMessage);

                return Unauthorized(new LoginResponse
                {
                    Success = false,
                    Message = errorMessage
                });
            }

            // Başarılı login - JWT token oluştur
            var roles = await _userManager.GetRolesAsync(user);
            var accessToken = await _jwtService.GenerateAccessTokenAsync(user, roles);
            var refreshToken = _jwtService.GenerateRefreshToken();

            // Last login güncelle
            user.LastLoginAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            // AssignedScopeIds parse et
            var assignedScopeIds = new List<int>();
            try
            {
                if (!string.IsNullOrEmpty(user.AssignedScopeIds))
                {
                    assignedScopeIds = JsonSerializer.Deserialize<List<int>>(user.AssignedScopeIds) ?? new List<int>();
                }
            }
            catch (JsonException ex)
            {
                _logger.LogWarning("Failed to parse AssignedScopeIds for user {UserId}: {Error}", user.Id, ex.Message);
            }

            // Başarılı login audit log
            await LogAuditAsync(user.Id, "LOGIN_SUCCESS", "User", user.Id.ToString(), $"Successful login from {GetClientIpAddress()}");

            _logger.LogInformation("Successful login for user: {Email} (ID: {UserId})", user.Email, user.Id);

            var response = new LoginResponse
            {
                Success = true,
                Message = "Giriş başarılı",
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                ExpiresAt = DateTime.UtcNow.AddMinutes(15), // JWT settings'ten alınabilir
                User = new UserInfo
                {
                    Id = user.Id,
                    Email = user.Email ?? string.Empty,
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    DisplayName = user.DisplayName,
                    Department = user.Department,
                    Roles = roles.ToList(),
                    AssignedScopeIds = assignedScopeIds
                }
            };

            return Ok(response);
        }

        /// <summary>
        /// Token refresh endpoint
        /// </summary>
        [HttpPost("refresh")]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
        {
            var result = await _jwtService.RefreshTokenAsync(request.RefreshToken);

            if (!result.Success)
            {
                return Unauthorized(result);
            }

            return Ok(result);
        }

        /// <summary>
        /// Current user bilgilerini döndürür (token gerekli)
        /// </summary>
        [HttpGet("me")]
        [Authorize]
        public async Task<IActionResult> GetCurrentUser()
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
            {
                return Unauthorized("Invalid token");
            }

            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null)
            {
                return NotFound("User not found");
            }

            var roles = await _userManager.GetRolesAsync(user);

            // AssignedScopeIds parse et
            var assignedScopeIds = new List<int>();
            try
            {
                if (!string.IsNullOrEmpty(user.AssignedScopeIds))
                {
                    assignedScopeIds = JsonSerializer.Deserialize<List<int>>(user.AssignedScopeIds) ?? new List<int>();
                }
            }
            catch (JsonException)
            {
                // Parse hatası durumunda boş liste döndür
            }

            var userInfo = new UserInfo
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FirstName = user.FirstName,
                LastName = user.LastName,
                DisplayName = user.DisplayName,
                Department = user.Department,
                Roles = roles.ToList(),
                AssignedScopeIds = assignedScopeIds
            };

            return Ok(userInfo);
        }

        /// <summary>
        /// Logout endpoint (token blacklist için future implementation)
        /// </summary>
        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            var userIdClaim = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
            if (userIdClaim != null && int.TryParse(userIdClaim.Value, out var userId))
            {
                await LogAuditAsync(userId, "LOGOUT", "User", userId.ToString(), "User logged out");
            }

            // TODO: Token blacklisting implementation
            return Ok(new { message = "Logout successful" });
        }

        /// <summary>
        /// Audit log helper method
        /// </summary>
        private async Task LogAuditAsync(int? userId, string action, string entityType, string entityId, string details)
        {
            try
            {
                var auditLog = new AuditLog
                {
                    UserId = userId,
                    UserEmail = userId.HasValue ? (await _userManager.FindByIdAsync(userId.ToString()))?.Email ?? "Unknown" : "Anonymous",
                    Action = action,
                    EntityType = entityType,
                    EntityId = entityId,
                    Details = details,
                    IPAddress = GetClientIpAddress(),
                    UserAgent = Request.Headers.UserAgent.ToString(),
                    Timestamp = DateTime.UtcNow,
                    IsSuccess = action.Contains("SUCCESS")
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
        /// Client IP address helper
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