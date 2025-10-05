using System;

namespace Common.Exceptions
{
    /// <summary>
    /// Domain katmanında iş kuralı ihlalleri için özel exception sınıfı
    /// Örnek kullanım: Geçersiz IP aralığı, scope validasyonu hataları
    /// </summary>
    public class DomainException : Exception
    {
        /// <summary>
        /// Hata kodu - isteğe bağlı, error handling'de kategorize etmek için
        /// </summary>
        public string? ErrorCode { get; set; }

        /// <summary>
        /// Kullanıcıya gösterilecek Türkçe hata mesajı
        /// </summary>
        public string UserFriendlyMessage { get; set; }

        public DomainException(string message) : base(message)
        {
            UserFriendlyMessage = message;
        }

        public DomainException(string message, string errorCode) : base(message)
        {
            UserFriendlyMessage = message;
            ErrorCode = errorCode;
        }

        public DomainException(string message, Exception innerException)
            : base(message, innerException)
        {
            UserFriendlyMessage = message;
        }

        public DomainException(string message, string errorCode, Exception innerException)
            : base(message, innerException)
        {
            UserFriendlyMessage = message;
            ErrorCode = errorCode;
        }
    }
}