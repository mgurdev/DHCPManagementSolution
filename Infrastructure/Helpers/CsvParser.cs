using Application.DTOs;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Formats.Asn1;
using System.Globalization;
using System.Text;

namespace Infrastructure.Helpers
{
    /// <summary>
    /// CSV file parsing helper with robust error handling
    /// </summary>
    public class CsvParser
    {
        private readonly ILogger<CsvParser> _logger;

        public CsvParser(ILogger<CsvParser> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Parse CSV file to reservation items with validation
        /// </summary>
        public async Task<(List<BulkReservationItem> Items, CsvValidationResult Validation)> ParseReservationsCsvAsync(
            IFormFile csvFile, int scopeId)
        {
            var items = new List<BulkReservationItem>();
            var validation = new CsvValidationResult { TotalRows = 0, ValidRows = 0, InvalidRows = 0 };

            try
            {
                using var stream = csvFile.OpenReadStream();
                using var reader = new StreamReader(stream, Encoding.UTF8);

                var config = new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HasHeaderRecord = true,
                    MissingFieldFound = null,
                    HeaderValidated = null,
                    TrimOptions = TrimOptions.Trim,
                    IgnoreBlankLines = true
                };

                using var csv = new CsvReader(reader, config);

                // Read header
                await csv.ReadAsync();
                csv.ReadHeader();
                var headers = csv.HeaderRecord?.ToList() ?? new List<string>();
                validation.Headers = headers;

                // Validate required headers
                var requiredHeaders = new[] { "IPAddress", "MACAddress" };
                var missingHeaders = requiredHeaders.Where(h => !headers.Any(header =>
                    string.Equals(header, h, StringComparison.OrdinalIgnoreCase))).ToList();

                if (missingHeaders.Any())
                {
                    validation.IsValid = false;
                    validation.Errors.Add($"Gerekli sütunlar eksik: {string.Join(", ", missingHeaders)}");
                    return (items, validation);
                }

                // Process rows
                int rowNumber = 1; // Header is row 0
                while (await csv.ReadAsync())
                {
                    rowNumber++;
                    validation.TotalRows++;

                    try
                    {
                        var rowValidation = new CsvRowValidation
                        {
                            RowNumber = rowNumber,
                            Data = new Dictionary<string, string>()
                        };

                        // Extract data from row
                        var ipAddress = GetFieldValue(csv, "IPAddress");
                        var macAddress = GetFieldValue(csv, "MACAddress");
                        var hostName = GetFieldValue(csv, "HostName") ?? "";
                        var description = GetFieldValue(csv, "Description") ?? "";
                        var reservationType = GetFieldValue(csv, "ReservationType") ?? "Dhcp";
                        var clientType = GetFieldValue(csv, "ClientType") ?? "UnspecifiedClient";
                        var vendorClass = GetFieldValue(csv, "VendorClass");
                        var userClass = GetFieldValue(csv, "UserClass");

                        // Store raw data for validation feedback
                        rowValidation.Data["IPAddress"] = ipAddress ?? "";
                        rowValidation.Data["MACAddress"] = macAddress ?? "";
                        rowValidation.Data["HostName"] = hostName;
                        rowValidation.Data["Description"] = description;

                        // Validate required fields
                        if (string.IsNullOrWhiteSpace(ipAddress))
                        {
                            rowValidation.Errors.Add("IP adresi gereklidir");
                        }
                        else if (!System.Net.IPAddress.TryParse(ipAddress, out _))
                        {
                            rowValidation.Errors.Add($"Geçersiz IP adresi formatı: {ipAddress}");
                        }

                        if (string.IsNullOrWhiteSpace(macAddress))
                        {
                            rowValidation.Errors.Add("MAC adresi gereklidir");
                        }
                        else if (!IsValidMACAddress(macAddress))
                        {
                            rowValidation.Errors.Add($"Geçersiz MAC adresi formatı: {macAddress}");
                        }

                        // Validate hostname if provided
                        if (!string.IsNullOrWhiteSpace(hostName) && !IsValidHostName(hostName))
                        {
                            rowValidation.Errors.Add($"Geçersiz hostname formatı: {hostName}");
                        }

                        // Validate reservation type
                        var validReservationTypes = new[] { "Dhcp", "Bootp", "Both" };
                        if (!validReservationTypes.Contains(reservationType, StringComparer.OrdinalIgnoreCase))
                        {
                            rowValidation.Warnings.Add($"Bilinmeyen rezervasyon tipi: {reservationType}, Dhcp kullanılacak");
                            reservationType = "Dhcp";
                        }

                        // Check for very long descriptions
                        if (description.Length > 500)
                        {
                            rowValidation.Warnings.Add("Açıklama çok uzun, kısaltılacak");
                            description = description.Substring(0, 500);
                        }

                        rowValidation.IsValid = !rowValidation.Errors.Any();

                        if (rowValidation.IsValid)
                        {
                            validation.ValidRows++;

                            var item = new BulkReservationItem
                            {
                                RowNumber = rowNumber,
                                IPAddress = ipAddress!,
                                MACAddress = macAddress!,
                                HostName = hostName,
                                Description = description,
                                ReservationType = reservationType,
                                ClientType = clientType,
                                IsActive = true,
                                VendorClass = vendorClass,
                                UserClass = userClass
                            };

                            items.Add(item);
                        }
                        else
                        {
                            validation.InvalidRows++;
                        }

                        validation.RowValidations.Add(rowValidation);

                    }
                    catch (Exception ex)
                    {
                        validation.InvalidRows++;
                        validation.RowValidations.Add(new CsvRowValidation
                        {
                            RowNumber = rowNumber,
                            IsValid = false,
                            Errors = { $"Satır parse hatası: {ex.Message}" }
                        });

                        _logger.LogWarning(ex, "Error parsing CSV row {RowNumber}", rowNumber);
                    }
                }

                validation.IsValid = validation.InvalidRows == 0;

                if (validation.TotalRows == 0)
                {
                    validation.IsValid = false;
                    validation.Errors.Add("CSV dosyası boş");
                }

                _logger.LogInformation("CSV parsing completed. Total: {Total}, Valid: {Valid}, Invalid: {Invalid}",
                    validation.TotalRows, validation.ValidRows, validation.InvalidRows);

                return (items, validation);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fatal error parsing CSV file");
                validation.IsValid = false;
                validation.Errors.Add($"CSV dosyası okunamadı: {ex.Message}");
                return (items, validation);
            }
        }

        /// <summary>
        /// Generate CSV template with sample data
        /// </summary>
        public async Task<byte[]> GenerateCsvTemplateAsync()
        {
            try
            {
                using var memoryStream = new MemoryStream();
                using var writer = new StreamWriter(memoryStream, Encoding.UTF8);
                using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);

                // Write headers
                var headers = new[]
                {
                    "IPAddress", "MACAddress", "HostName", "Description",
                    "ReservationType", "ClientType", "VendorClass", "UserClass"
                };

                foreach (var header in headers)
                {
                    csv.WriteField(header);
                }
                await csv.NextRecordAsync();

                // Write sample rows
                var sampleData = new[]
                {
                    new[] { "192.168.1.10", "00:11:22:33:44:55", "PRINTER-01", "Office printer", "Dhcp", "DhcpClient", "HP", "Printer" },
                    new[] { "192.168.1.11", "00:11:22:33:44:66", "CAMERA-01", "Security camera", "Dhcp", "UnspecifiedClient", "Hikvision", "Security" },
                    new[] { "192.168.1.12", "00:11:22:33:44:77", "SERVER-01", "File server", "Both", "DhcpClient", "Dell", "Server" }
                };

                foreach (var row in sampleData)
                {
                    foreach (var field in row)
                    {
                        csv.WriteField(field);
                    }
                    await csv.NextRecordAsync();
                }

                await writer.FlushAsync();
                return memoryStream.ToArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating CSV template");
                throw;
            }
        }

        /// <summary>
        /// Export reservations to CSV
        /// </summary>
        public async Task<byte[]> ExportReservationsToCsvAsync(IEnumerable<ReservationListDto> reservations)
        {
            try
            {
                using var memoryStream = new MemoryStream();
                using var writer = new StreamWriter(memoryStream, Encoding.UTF8);
                using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);

                // Write headers
                var headers = new[]
                {
                    "IPAddress", "MACAddress", "HostName", "Description",
                    "ReservationType", "Status", "ScopeName", "ServerName", "CreatedAt"
                };

                foreach (var header in headers)
                {
                    csv.WriteField(header);
                }
                await csv.NextRecordAsync();

                // Write data
                foreach (var reservation in reservations)
                {
                    csv.WriteField(reservation.IPAddress);
                    csv.WriteField(reservation.MACAddress);
                    csv.WriteField(reservation.HostName);
                    csv.WriteField(reservation.Description);
                    csv.WriteField(reservation.ReservationType);
                    csv.WriteField(reservation.Status);
                    csv.WriteField(reservation.ScopeName);
                    csv.WriteField(reservation.ServerName);
                    csv.WriteField(reservation.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));

                    await csv.NextRecordAsync();
                }

                await writer.FlushAsync();
                return memoryStream.ToArray();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting reservations to CSV");
                throw;
            }
        }

        /// <summary>
        /// Get field value with case-insensitive lookup
        /// </summary>
        private string? GetFieldValue(CsvReader csv, string fieldName)
        {
            try
            {
                // Try exact match first
                if (csv.TryGetField(fieldName, out string? value))
                {
                    return value;
                }

                // Try case-insensitive match
                var headers = csv.HeaderRecord ?? Array.Empty<string>();
                var matchingHeader = headers.FirstOrDefault(h =>
                    string.Equals(h, fieldName, StringComparison.OrdinalIgnoreCase));

                if (matchingHeader != null && csv.TryGetField(matchingHeader, out value))
                {
                    return value;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Validate MAC address format
        /// </summary>
        private bool IsValidMACAddress(string macAddress)
        {
            if (string.IsNullOrWhiteSpace(macAddress))
                return false;

            var pattern = @"^[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}[:-]?[0-9A-Fa-f]{2}$";
            return System.Text.RegularExpressions.Regex.IsMatch(macAddress, pattern);
        }

        /// <summary>
        /// Validate hostname format
        /// </summary>
        private bool IsValidHostName(string hostName)
        {
            if (string.IsNullOrWhiteSpace(hostName) || hostName.Length > 255)
                return false;

            if (hostName.StartsWith("-") || hostName.EndsWith("-"))
                return false;

            return hostName.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '.');
        }
    }
}