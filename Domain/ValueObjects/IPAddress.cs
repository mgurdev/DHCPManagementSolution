using System;
using System.Collections.Generic;
using System.Net;

namespace Domain.ValueObjects
{
    /// <summary>
    /// IP Adresi domain primitive'i. 
    /// Otomatik format validation ve type safety sağlar.
    /// </summary>
    public class IPAddress : ValueObject
    {
        public string Value { get; private set; }

        private IPAddress(string value)
        {
            if (!IsValidIPAddress(value))
                throw new ArgumentException($"Geçersiz IP adresi formatı: {value}");
            Value = value;
        }

        /// <summary>
        /// Factory method - IP adresi oluşturmanın tek yolu
        /// </summary>
        public static IPAddress Create(string value) => new IPAddress(value);

        /// <summary>
        /// String'e implicit conversion
        /// </summary>
        public static implicit operator string(IPAddress ip) => ip.Value;

        private static bool IsValidIPAddress(string ip)
        {
            return System.Net.IPAddress.TryParse(ip, out _);
        }

        protected override IEnumerable<object> GetEqualityComponents()
        {
            yield return Value;
        }

        public override string ToString() => Value;
    }
}