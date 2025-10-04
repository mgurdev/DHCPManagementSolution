using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Domain.ValueObjects
{
    /// <summary>
    /// MAC Adresi domain primitive'i.
    /// Otomatik format validation ve normalizasyon sağlar.
    /// </summary>
    public class MACAddress : ValueObject
    {
        public string Value { get; private set; }

        private MACAddress(string value)
        {
            if (!IsValidMACAddress(value))
                throw new ArgumentException($"Geçersiz MAC adresi formatı: {value}");
            Value = NormalizeFormat(value);
        }

        /// <summary>
        /// Factory method - MAC adresi oluşturmanın tek yolu
        /// </summary>
        public static MACAddress Create(string value) => new MACAddress(value);

        /// <summary>
        /// String'e implicit conversion
        /// </summary>
        public static implicit operator string(MACAddress mac) => mac.Value;

        private static bool IsValidMACAddress(string mac)
        {
            // MAC adresi regex validation: XX:XX:XX:XX:XX:XX veya XX-XX-XX-XX-XX-XX
            var regex = new Regex(@"^[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}$");
            return regex.IsMatch(mac);
        }

        private static string NormalizeFormat(string mac)
        {
            // XX:XX:XX:XX:XX:XX formatına normalize et
            return mac.Replace("-", ":").ToUpperInvariant();
        }

        protected override IEnumerable<object> GetEqualityComponents()
        {
            yield return Value;
        }

        public override string ToString() => Value;
    }
}