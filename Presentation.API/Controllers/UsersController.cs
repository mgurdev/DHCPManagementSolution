using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Domain.Entities;

namespace Presentation.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController : ControllerBase
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly RoleManager<AppRole> _roleManager;
        private readonly ILogger<UsersController> _logger;

        public UsersController(
            UserManager<AppUser> userManager,
            RoleManager<AppRole> roleManager,
            ILogger<UsersController> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _logger = logger;
        }

        /// <summary>
        /// Tüm kullanıcıları listele
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _userManager.Users
                .Where(u => u.IsActive)
                .Select(u => new
                {
                    u.Id,  // Artık INT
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
        /// Kullanıcı detayı getir (roles ile birlikte)
        /// </summary>
        [HttpGet("{id:int}")]  // INT route constraint
        public async Task<IActionResult> GetUser(int id)
        {
            var user = await _userManager.FindByIdAsync(id.ToString());
            if (user == null)
            {
                return NotFound($"User with ID {id} not found");
            }

            var roles = await _userManager.GetRolesAsync(user);

            var userDto = new
            {
                user.Id,  // INT
                user.Email,
                user.FirstName,
                user.LastName,
                user.DisplayName,
                user.Department,
                user.Notes,
                user.CreatedAt,
                user.LastLoginAt,
                user.IsActive,
                user.AssignedScopeIds,
                Roles = roles
            };

            return Ok(userDto);
        }

        /// <summary>
        /// Tüm rolleri listele
        /// </summary>
        [HttpGet("roles")]
        public async Task<IActionResult> GetRoles()
        {
            var roles = await _roleManager.Roles
                .Select(r => new
                {
                    r.Id,  // Artık INT
                    r.Name,
                    r.Description,
                    r.IsSystemRole,
                    r.CreatedAt
                })
                .ToListAsync();

            return Ok(roles);
        }

        /// <summary>
        /// Kullanıcı oluştur (test endpoint)
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
        {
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
                AssignedScopeIds = "[]"
            };

            var result = await _userManager.CreateAsync(user, request.Password);

            if (result.Succeeded)
            {
                // Default role atama
                await _userManager.AddToRoleAsync(user, "Viewer");

                _logger.LogInformation("User created successfully: {Email} with ID: {UserId}", request.Email, user.Id);

                return Ok(new { message = "User created successfully", userId = user.Id });
            }

            var errors = result.Errors.Select(e => e.Description).ToArray();
            return BadRequest(new { message = "User creation failed", errors });
        }
    }

    public class CreateUserRequest
    {
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
}