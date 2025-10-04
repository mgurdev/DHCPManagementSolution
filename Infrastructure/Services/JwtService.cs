using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Application.Interfaces;
using Common.Models;
using Domain.Entities;
using System.Text.Json;

namespace Infrastructure.Services
{
    /// <summary>
    /// JWT token generation ve validation implementasyonu
    /// </summary>
    public class JwtService : IJwtService
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly JwtSettings _jwtSettings;
        private readonly SymmetricSecurityKey _key;

        public JwtService(UserManager<AppUser> userManager, IOptions<JwtSettings> jwtSettings)
        {
            _userManager = userManager;
            _jwtSettings = jwtSettings.Value;
            _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Key));
        }

        /// <summary>
        /// User için JWT access token oluşturur
        /// </summary>
        public async Task<string> GenerateAccessTokenAsync(AppUser user, IList<string> roles)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Email, user.Email ?? string.Empty),
                new(ClaimTypes.Name, user.DisplayName),
                new("firstName", user.FirstName),
                new("lastName", user.LastName),
                new("department", user.Department),
                new("assignedScopeIds", user.AssignedScopeIds),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
            };

            // Role claims ekle
            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            var credentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256);
            var expires = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiresMinutes);

            var token = new JwtSecurityToken(
                issuer: _jwtSettings.Issuer,
                audience: _jwtSettings.Audience,
                claims: claims,
                expires: expires,
                signingCredentials: credentials
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        /// <summary>
        /// Güvenli refresh token oluşturur
        /// </summary>
        public string GenerateRefreshToken()
        {
            var randomBytes = new byte[32];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomBytes);
            return Convert.ToBase64String(randomBytes);
        }

        /// <summary>
        /// JWT token'ı validate eder
        /// </summary>
        public async Task<TokenValidationResponse> ValidateTokenAsync(string token)
        {
            try
            {
                var tokenHandler = new JwtSecurityTokenHandler();
                var validationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = _key,
                    ValidateIssuer = true,
                    ValidIssuer = _jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = _jwtSettings.Audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                };

                var principal = tokenHandler.ValidateToken(token, validationParameters, out var validatedToken);

                var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier);
                var emailClaim = principal.FindFirst(ClaimTypes.Email);
                var roleClaims = principal.FindAll(ClaimTypes.Role);

                if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
                {
                    return new TokenValidationResponse { IsValid = false, ErrorMessage = "Invalid user ID in token" };
                }

                return new TokenValidationResponse
                {
                    IsValid = true,
                    UserId = userId,
                    Email = emailClaim?.Value ?? string.Empty,
                    Roles = roleClaims.Select(r => r.Value).ToList()
                };
            }
            catch (SecurityTokenExpiredException)
            {
                return new TokenValidationResponse { IsValid = false, ErrorMessage = "Token has expired" };
            }
            catch (SecurityTokenException ex)
            {
                return new TokenValidationResponse { IsValid = false, ErrorMessage = $"Token validation failed: {ex.Message}" };
            }
            catch (Exception ex)
            {
                return new TokenValidationResponse { IsValid = false, ErrorMessage = $"Unexpected error: {ex.Message}" };
            }
        }

        /// <summary>
        /// Refresh token ile yeni access token oluşturur
        /// TODO: Refresh token storage (Redis/Database) implementasyonu
        /// </summary>
        public async Task<LoginResponse> RefreshTokenAsync(string refreshToken)
        {
            // Bu MVP implementation - production'da refresh token'lar database/Redis'te saklanmalı
            // Şimdilik basit implementasyon

            return new LoginResponse
            {
                Success = false,
                Message = "Refresh token functionality will be implemented in next iteration"
            };
        }
    }
}