using System;

namespace Common.Exceptions
{
    /// <summary>
    /// Infrastructure katmanında teknik hatalar için kullanılır
    /// Örnek kullanım: DHCP sunucu bağlantı hatası, database hataları
    /// </summary>
    public class InfrastructureException : Exception
    {
        public string? ErrorCode { get; set; }
        public string UserFriendlyMessage { get; set; }

        public InfrastructureException(string message) : base(message)
        {
            UserFriendlyMessage = message;
        }

        public InfrastructureException(string message, string errorCode) : base(message)
        {
            UserFriendlyMessage = message;
            ErrorCode = errorCode;
        }

        public InfrastructureException(string message, Exception innerException)
            : base(message, innerException)
        {
            UserFriendlyMessage = message;
        }
    }
}