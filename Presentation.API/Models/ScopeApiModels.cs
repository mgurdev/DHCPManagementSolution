using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Presentation.API.Validation;

namespace Presentation.API.Models
{
    /// <summary>
    /// Create scope request model with validation
    /// </summary>
    public class CreateScopeRequest
    {
        /// <summary>
        /// DHCP Server ID
        /// </summary>
        [Required(ErrorMessage = "Server ID gereklidir")]
        [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir Server ID giriniz")]
        [JsonPropertyName("serverId")]
        public int ServerId { get; set; }

        /// <summary>
        /// Scope name (unique within server)
        /// </summary>
        [Required(ErrorMessage = "Scope adı gereklidir")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Scope adı 2-100 karakter arasında olmalıdır")]
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Subnet in CIDR notation (e.g., 192.168.1.0/24)
        /// </summary>
        [Required(ErrorMessage = "Subnet bilgisi gereklidir")]
        [Subnet(ErrorMessage = "Geçerli bir subnet formatı giriniz (örn: 192.168.1.0/24)")]
        [JsonPropertyName("subnet")]
        public string Subnet { get; set; } = string.Empty;

        /// <summary>
        /// IP range start address
        /// </summary>
        [Required(ErrorMessage = "Başlangıç IP adresi gereklidir")]
        [IPAddress(ErrorMessage = "Geçerli bir başlangıç IP adresi giriniz")]
        [JsonPropertyName("rangeStart")]
        public string RangeStart { get; set; } = string.Empty;

        /// <summary>
        /// IP range end address
        /// </summary>
        [Required(ErrorMessage = "Bitiş IP adresi gereklidir")]
        [IPAddress(ErrorMessage = "Geçerli bir bitiş IP adresi giriniz")]
        [JsonPropertyName("rangeEnd")]
        public string RangeEnd { get; set; } = string.Empty;

        /// <summary>
        /// Optional description
        /// </summary>
        [StringLength(500, ErrorMessage = "Açıklama maksimum 500 karakter olabilir")]
        [JsonPropertyName("description")]
        public string? Description { get; set; }

        /// <summary>
        /// Enable scope immediately
        /// </summary>
        [JsonPropertyName("isEnabled")]
        public bool IsEnabled { get; set; } = true;

        /// <summary>
        /// Lease duration in days (1-365)
        /// </summary>
        [Range(1, 365, ErrorMessage = "Lease süresi 1-365 gün arasında olmalıdır")]
        [JsonPropertyName("leaseDuration")]
        public int LeaseDuration { get; set; } = 8;

        /// <summary>
        /// Primary DNS server
        /// </summary>
        [IPAddress(ErrorMessage = "Geçerli bir DNS server adresi giriniz")]
        [JsonPropertyName("dnsServer1")]
        public string? DnsServer1 { get; set; }

        /// <summary>
        /// Secondary DNS server
        /// </summary>
        [IPAddress(ErrorMessage = "Geçerli bir DNS server adresi giriniz")]
        [JsonPropertyName("dnsServer2")]
        public string? DnsServer2 { get; set; }

        /// <summary>
        /// Default gateway address
        /// </summary>
        [IPAddress(ErrorMessage = "Geçerli bir gateway adresi giriniz")]
        [JsonPropertyName("defaultGateway")]
        public string? DefaultGateway { get; set; }
    }

    /// <summary>
    /// Update scope request model
    /// </summary>
    public class UpdateScopeRequest
    {
        /// <summary>
        /// Updated scope name
        /// </summary>
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Scope adı 2-100 karakter arasında olmalıdır")]
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        /// <summary>
        /// Updated subnet
        /// </summary>
        [Subnet(ErrorMessage = "Geçerli bir subnet formatı giriniz")]
        [JsonPropertyName("subnet")]
        public string? Subnet { get; set; }

        /// <summary>
        /// Updated range start
        /// </summary>
        [IPAddress(ErrorMessage = "Geçerli bir IP adresi giriniz")]
        [JsonPropertyName("rangeStart")]
        public string? RangeStart { get; set; }

        /// <summary>
        /// Updated range end
        /// </summary>
        [IPAddress(ErrorMessage = "Geçerli bir IP adresi giriniz")]
        [JsonPropertyName("rangeEnd")]
        public string? RangeEnd { get; set; }

        /// <summary>
        /// Updated description
        /// </summary>
        [StringLength(500, ErrorMessage = "Açıklama maksimum 500 karakter olabilir")]
        [JsonPropertyName("description")]
        public string? Description { get; set; }

        /// <summary>
        /// Enable/disable scope
        /// </summary>
        [JsonPropertyName("isEnabled")]
        public bool? IsEnabled { get; set; }

        /// <summary>
        /// Updated lease duration
        /// </summary>
        [Range(1, 365, ErrorMessage = "Lease süresi 1-365 gün arasında olmalıdır")]
        [JsonPropertyName("leaseDuration")]
        public int? LeaseDuration { get; set; }

        /// <summary>
        /// Updated primary DNS
        /// </summary>
        [IPAddress(ErrorMessage = "Geçerli bir DNS server adresi giriniz")]
        [JsonPropertyName("dnsServer1")]
        public string? DnsServer1 { get; set; }

        /// <summary>
        /// Updated secondary DNS
        /// </summary>
        [IPAddress(ErrorMessage = "Geçerli bir DNS server adresi giriniz")]
        [JsonPropertyName("dnsServer2")]
        public string? DnsServer2 { get; set; }

        /// <summary>
        /// Updated default gateway
        /// </summary>
        [IPAddress(ErrorMessage = "Geçerli bir gateway adresi giriniz")]
        [JsonPropertyName("defaultGateway")]
        public string? DefaultGateway { get; set; }
    }

    /// <summary>
    /// Toggle scope state request
    /// </summary>
    public class ToggleScopeRequest
    {
        /// <summary>
        /// New enabled state
        /// </summary>
        [JsonPropertyName("isEnabled")]
        public bool IsEnabled { get; set; }

        /// <summary>
        /// Optional reason for state change
        /// </summary>
        [StringLength(200, ErrorMessage = "Açıklama maksimum 200 karakter olabilir")]
        [JsonPropertyName("reason")]
        public string? Reason { get; set; }
    }

    /// <summary>
    /// Scope query parameters
    /// </summary>
    public class ScopeQueryParameters
    {
        /// <summary>
        /// Filter by server ID
        /// </summary>
        [JsonPropertyName("serverId")]
        public int? ServerId { get; set; }

        /// <summary>
        /// Search term for name, subnet, or description
        /// </summary>
        [StringLength(100, ErrorMessage = "Arama terimi maksimum 100 karakter olabilir")]
        [JsonPropertyName("search")]
        public string? Search { get; set; }

        /// <summary>
        /// Filter by enabled state
        /// </summary>
        [JsonPropertyName("isEnabled")]
        public bool? IsEnabled { get; set; }

        /// <summary>
        /// Filter by high utilization (>90%)
        /// </summary>
        [JsonPropertyName("highUtilization")]
        public bool? HighUtilization { get; set; }

        /// <summary>
        /// Page number (1-based)
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "Sayfa numarası 1 veya daha büyük olmalıdır")]
        [JsonPropertyName("page")]
        public int Page { get; set; } = 1;

        /// <summary>
        /// Page size (max 100)
        /// </summary>
        [Range(1, 100, ErrorMessage = "Sayfa boyutu 1-100 arasında olmalıdır")]
        [JsonPropertyName("pageSize")]
        public int PageSize { get; set; } = 20;

        /// <summary>
        /// Sort field
        /// </summary>
        [JsonPropertyName("sortBy")]
        public string SortBy { get; set; } = "name";

        /// <summary>
        /// Sort direction
        /// </summary>
        [JsonPropertyName("sortDesc")]
        public bool SortDesc { get; set; } = false;
    }
}