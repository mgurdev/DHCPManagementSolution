using System;

namespace Common.Exceptions
{
    /// <summary>
    /// ValueObject validation hatalarını temsil eder (IP/MAC format hataları)
    /// </summary>
    public class ValueObjectValidationException : DomainException
    {
        public string PropertyName { get; }
        public string InvalidValue { get; }

        public ValueObjectValidationException(string propertyName, string invalidValue, string message)
            : base(message)
        {
            PropertyName = propertyName;
            InvalidValue = invalidValue;
        }

        public ValueObjectValidationException(string propertyName, string invalidValue, string message, Exception innerException)
            : base(message, innerException)
        {
            PropertyName = propertyName;
            InvalidValue = invalidValue;
        }
    }
}