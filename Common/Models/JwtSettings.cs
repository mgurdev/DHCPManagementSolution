namespace Common.Models
{
    /// <summary>
    /// JWT token ayarları - configuration'dan okunur
    /// </summary>
    public class JwtSettings
    {
        public string Issuer { get; set; } = string.Empty;
        public string Audience { get; set; } = string.Empty;
        public string Key { get; set; } = string.Empty;
        public int ExpiresMinutes { get; set; } = 15;
        public int RefreshTokenExpiresHours { get; set; } = 24;
    }
}