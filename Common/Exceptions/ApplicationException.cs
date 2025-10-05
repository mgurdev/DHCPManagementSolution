using System;

namespace Common.Exceptions
{
    /// <summary>
    /// Application katmanında service/use case hatalarında kullanılır
    /// Örnek kullanım: Yetkilendirme hatası, business flow hataları
    /// </summary>
    public class ApplicationException : Exception
    {
        public string? ErrorCode { get; set; }
        public string UserFriendlyMessage { get; set; }

        public ApplicationException(string message) : base(message)
        {
            UserFriendlyMessage = message;
        }

        public ApplicationException(string message, string errorCode) : base(message)
        {
            UserFriendlyMessage = message;
            ErrorCode = errorCode;
        }

        public ApplicationException(string message, Exception innerException)
            : base(message, innerException)
        {
            UserFriendlyMessage = message;
        }
    }
}