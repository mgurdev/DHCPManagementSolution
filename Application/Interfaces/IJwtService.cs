using Common.Models;
using Domain.Entities;

namespace Application.Interfaces
{
    /// <summary>
    /// JWT token generation ve validation servisi
    /// </summary>
    public interface IJwtService
    {
        /// <summary>
        /// User için access token oluşturur
        /// </summary>
        Task<string> GenerateAccessTokenAsync(AppUser user, IList<string> roles);

        /// <summary>
        /// User için refresh token oluşturur
        /// </summary>
        string GenerateRefreshToken();

        /// <summary>
        /// Token'ı validate eder ve user bilgilerini döndürür
        /// </summary>
        Task<TokenValidationResponse> ValidateTokenAsync(string token);

        /// <summary>
        /// Refresh token ile yeni access token alır
        /// </summary>
        Task<LoginResponse> RefreshTokenAsync(string refreshToken);
    }
}