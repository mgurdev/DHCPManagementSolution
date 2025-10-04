using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Domain.Entities;
using Infrastructure.Data;
using System.Text.Json;

namespace Presentation.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // Base authorization - tüm endpoint'ler authentication gerektirir
    public class UsersController : ControllerBase
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly RoleManager<AppRole> _roleManager;
        private readonly ILogger<UsersController> _logger;
        private readonly ApplicationDbContext _context;

        public UsersController(
            UserManager<AppUser> userManager,
            RoleManager<AppRole> roleManager,
            ILogger<UsersController> logger,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
            _context = context;
        }

        /// <summary>
        /// Tüm kullanıcıları listele - Admin ve Viewer görebilir
        /// </summary>
        [HttpGet]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> GetUsers()
        {
            _logger.LogInformation("Getting users list requested by: {User}", User.Identity?.Name);

            var users = await _userManager.Users
                .Where(u => u.IsActive)
                .Select(u => new
                {
                    u.Id,
                    u.Email,
                    u.FirstName,
                    u.LastName,
                    u.DisplayName,
                    u.Department,
                    u.CreatedAt,
                    u.LastLoginAt,
                    u.IsActive
                })
                .ToListAsync();

            return Ok(users);
        }

        /// <summary>
        /// Kullanıcı detayı getir - Admin ve Viewer görebilir
        /// </summary>
        [HttpGet("{id:int}")]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> GetUser(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                return NotFound($"User with ID {id} not found");
            }

            var roles = await _userManager.GetRolesAsync(user);

            // Scope permissions parse et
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

            var userDto = new
            {
                user.Id,
                user.Email,
                user.FirstName,
                user.LastName,
                user.DisplayName,
                user.Department,
                user.Notes,
                user.CreatedAt,
                user.LastLoginAt,
                user.IsActive,
                AssignedScopeIds = assignedScopeIds,
                Roles = roles
            };

            return Ok(userDto);
        }

        /// <summary>
        /// Tüm rolleri listele - Admin ve Viewer görebilir  
        /// </summary>
        [HttpGet("roles")]
        [Authorize(Policy = "ViewData")]
        public async Task<IActionResult> GetRoles()
        {
            var roles = await _roleManager.Roles
                .Select(r => new
                {
                    r.Id,
                    r.Name,
                    r.Description,
                    r.IsSystemRole,
                    r.CreatedAt
                })
                .ToListAsync();

            return Ok(roles);
        }

        /// <summary>
        /// Kullanıcı oluştur - Sadece Admin
        /// </summary>
        [HttpPost]
        [Authorize(Policy = "UserManagement")]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
            _logger.LogInformation("Creating new user: {Email} by admin: {AdminUser}",
                request.Email, User.Identity?.Name);

            // Email uniqueness check
            var existingUser = await _userManager.FindByEmailAsync(request.Email);
            if (existingUser != null)
            {
                return BadRequest(new { message = "Bu email adresi zaten kullanımda" });
            }

            var user = new AppUser
            {
                UserName = request.Email,
                Email = request.Email,
                FirstName = request.FirstName,
                LastName = request.LastName,
                Department = request.Department,
                IsActive = true,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow,
                AssignedScopeIds = JsonSerializer.Serialize(request.AssignedScopeIds ?? new List<int>())
            };

            var result = await _userManager.CreateAsync(user, request.Password);

            if (result.Succeeded)
            {
                // Role assignment
                var roleToAssign = !string.IsNullOrEmpty(request.Role) &&
                                   await _roleManager.RoleExistsAsync(request.Role)
                                   ? request.Role : "Viewer";

                await _userManager.AddToRoleAsync(user, roleToAssign);

                // Audit log
                await LogAuditAsync("USER_CREATED", "User", user.Id.ToString(),
                    $"User created with role: {roleToAssign}");

                _logger.LogInformation("User created successfully: {Email} with ID: {UserId} and role: {Role}",
                    request.Email, user.Id, roleToAssign);

                return Ok(new
                {
                    message = "Kullanıcı başarıyla oluşturuldu",
                    userId = user.Id,
                    assignedRole = roleToAssign
                });
            }

            var errors = result.Errors.Select(e => e.Description).ToArray();
            return BadRequest(new { message = "Kullanıcı oluşturma başarısız", errors });
        }

        /// <summary>
        /// Kullanıcı güncelle - Sadece Admin
        /// </summary>
        [HttpPut("{id:int}")]
        [Authorize(Policy = "UserManagement")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserRequest request)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                return NotFound($"User with ID {id} not found");
            }

            _logger.LogInformation("Updating user: {UserId} by admin: {AdminUser}",
                id, User.Identity?.Name);

            // Update basic properties
            user.FirstName = request.FirstName;
            user.LastName = request.LastName;
            user.Department = request.Department;
            user.Notes = request.Notes ?? string.Empty;
            user.IsActive = request.IsActive;
            user.AssignedScopeIds = JsonSerializer.Serialize(request.AssignedScopeIds ?? new List<int>());

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                return BadRequest(new
                {
                    message = "Kullanıcı güncelleme başarısız",
                    errors = updateResult.Errors.Select(e => e.Description)
                });
            }

            // Role update if requested
            if (!string.IsNullOrEmpty(request.Role))
            {
                var currentRoles = await _userManager.GetRolesAsync(user);
                if (!currentRoles.Contains(request.Role))
                {
                    await _userManager.RemoveFromRolesAsync(user, currentRoles);
                    await _userManager.AddToRoleAsync(user, request.Role);
                }
            }

            // Audit log
            await LogAuditAsync("USER_UPDATED", "User", user.Id.ToString(),
                $"User updated: {request.FirstName} {request.LastName}");

            return Ok(new { message = "Kullanıcı başarıyla güncellendi" });
        }

        /// <summary>
        /// Kullanıcı sil (deaktive et) - Sadece Admin
        /// </summary>
        [HttpDelete("{id:int}")]
        [Authorize(Policy = "UserManagement")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                return NotFound($"User with ID {id} not found");
            }

            // Admin kullanıcısının kendisini silmesini engelle
            var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (currentUserId == id.ToString())
            {
                return BadRequest(new { message = "Kendi hesabınızı silemezsiniz" });
            }

            _logger.LogWarning("Deactivating user: {UserId} ({Email}) by admin: {AdminUser}",
                id, user.Email, User.Identity?.Name);

            // Soft delete - IsActive = false
            user.IsActive = false;
            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                // Audit log
                await LogAuditAsync("USER_DEACTIVATED", "User", user.Id.ToString(),
                    $"User deactivated: {user.Email}");

                return Ok(new { message = "Kullanıcı başarıyla deaktive edildi" });
            }

            return BadRequest(new { message = "Kullanıcı silme işlemi başarısız" });
        }

        /// <summary>
        /// Kullanıcı şifre sıfırlama - Sadece Admin
        /// </summary>
        [HttpPost("{id:int}/reset-password")]
        [Authorize(Policy = "UserManagement")]
        public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordRequest request)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                return NotFound($"User with ID {id} not found");
            }

            _logger.LogInformation("Password reset for user: {UserId} by admin: {AdminUser}",
                id, User.Identity?.Name);

            // Generate password reset token
            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var result = await _userManager.ResetPasswordAsync(user, resetToken, request.NewPassword);

            if (result.Succeeded)
            {
                // Audit log
                await LogAuditAsync("PASSWORD_RESET", "User", user.Id.ToString(),
                    $"Password reset by admin for user: {user.Email}");

                return Ok(new { message = "Şifre başarıyla sıfırlandı" });
            }

            var errors = result.Errors.Select(e => e.Description).ToArray();
            return BadRequest(new { message = "Şifre sıfırlama başarısız", errors });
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

    // Request models
    public class CreateUserRequest
    {
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Role { get; set; } = "Viewer"; // Default role
        public List<int>? AssignedScopeIds { get; set; }
    }

    public class UpdateUserRequest
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Role { get; set; }
        public List<int>? AssignedScopeIds { get; set; }
    }

    public class ResetPasswordRequest
    {
        public string NewPassword { get; set; } = string.Empty;
    }
}