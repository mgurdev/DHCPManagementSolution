using System;

namespace Common.Exceptions
{
    /// <summary>
    /// Domain katmanından gelen business rule ihlalleri için base exception
    /// </summary>
    public abstract class DomainException : Exception
    {
        protected DomainException(string message) : base(message)
        {
        }

        protected DomainException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}