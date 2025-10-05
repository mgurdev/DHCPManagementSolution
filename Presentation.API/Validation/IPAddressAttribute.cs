using System.ComponentModel.DataAnnotations;
using System.Net;

namespace Presentation.API.Validation
{
    /// <summary>
    /// Custom validation attribute for IP addresses
    /// </summary>
    public class IPAddressAttribute : ValidationAttribute
    {
        public override bool IsValid(object? value)
        {
            if (value == null) return true; // Let [Required] handle null checks

            if (value is string ipString)
            {
                return IPAddress.TryParse(ipString, out _);
            }

            return false;
        }

        public override string FormatErrorMessage(string name)
        {
            return $"{name} alanı geçerli bir IP adresi formatında olmalıdır";
        }
    }

    /// <summary>
    /// Custom validation attribute for subnet CIDR notation
    /// </summary>
    public class SubnetAttribute : ValidationAttribute
    {
        public override bool IsValid(object? value)
        {
            if (value == null) return true;

            if (value is string subnet)
            {
                if (!subnet.Contains('/')) return false;

                var parts = subnet.Split('/');
                if (parts.Length != 2) return false;

                // Validate IP part
                if (!IPAddress.TryParse(parts[0], out _)) return false;

                // Validate CIDR prefix
                if (!int.TryParse(parts[1], out var prefix) || prefix < 8 || prefix > 30)
                    return false;

                return true;
            }

            return false;
        }

        public override string FormatErrorMessage(string name)
        {
            return $"{name} alanı geçerli CIDR formatında olmalıdır (örn: 192.168.1.0/24)";
        }
    }
}