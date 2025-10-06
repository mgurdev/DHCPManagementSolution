using System;
using System.Text.Json.Serialization;

namespace Application.DTOs
{
    /// <summary>
    /// Bulk import operation command
    /// </summary>
    public class BulkImportReservationsCommand
    {
        public int ScopeId { get; set; }
        public string ImportedBy { get; set; } = string.Empty;
        public bool IgnoreWarnings { get; set; } = false;
        public bool IgnoreConflicts { get; set; } = false;
        public bool CreateBackup { get; set; } = true;
        public string ImportSource { get; set; } = "CSV"; // CSV, Excel, API
        public List<BulkReservationItem> Reservations { get; set; } = new();
    }

    /// <summary>
    /// Individual reservation item for bulk import
    /// </summary>
    public class BulkReservationItem
    {
        public int RowNumber { get; set; } // For error reporting
        public string IPAddress { get; set; } = string.Empty;
        public string MACAddress { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ReservationType { get; set; } = "Dhcp";
        public string ClientType { get; set; } = "UnspecifiedClient";
        public bool IsActive { get; set; } = true;
        public string? VendorClass { get; set; }
        public string? UserClass { get; set; }
    }

    /// <summary>
    /// Bulk import operation result
    /// </summary>
    public class BulkImportResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int TotalRows { get; set; }
        public int SuccessfulRows { get; set; }
        public int FailedRows { get; set; }
        public int WarningRows { get; set; }
        public List<BulkImportRowResult> RowResults { get; set; } = new();
        public List<string> GlobalErrors { get; set; } = new();
        public List<string> GlobalWarnings { get; set; } = new();
        public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
        public string ImportedBy { get; set; } = string.Empty;
        public string ImportId { get; set; } = Guid.NewGuid().ToString();

        // Summary statistics
        public double SuccessRate => TotalRows > 0 ? (double)SuccessfulRows / TotalRows * 100 : 0;
        public bool HasPartialSuccess => SuccessfulRows > 0 && FailedRows > 0;
        public bool RequiresReview => WarningRows > 0 || HasPartialSuccess;
    }

    /// <summary>
    /// Individual row import result
    /// </summary>
    public class BulkImportRowResult
    {
        public int RowNumber { get; set; }
        public bool Success { get; set; }
        public string IPAddress { get; set; } = string.Empty;
        public string MACAddress { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public int? CreatedReservationId { get; set; }
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public string Status { get; set; } = string.Empty; // Success, Failed, Warning, Skipped
        public string? SuggestedAlternativeIP { get; set; }
    }

    /// <summary>
    /// CSV file validation result
    /// </summary>
    public class CsvValidationResult
    {
        public bool IsValid { get; set; }
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public int TotalRows { get; set; }
        public int ValidRows { get; set; }
        public int InvalidRows { get; set; }
        public List<string> Headers { get; set; } = new();
        public List<CsvRowValidation> RowValidations { get; set; } = new();
    }

    /// <summary>
    /// Individual CSV row validation
    /// </summary>
    public class CsvRowValidation
    {
        public int RowNumber { get; set; }
        public bool IsValid { get; set; }
        public Dictionary<string, string> Data { get; set; } = new();
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
    }

    /// <summary>
    /// CSV template information
    /// </summary>
    public class CsvTemplateInfo
    {
        public string FileName { get; set; } = "dhcp-reservations-template.csv";
        public List<CsvColumnInfo> RequiredColumns { get; set; } = new();
        public List<CsvColumnInfo> OptionalColumns { get; set; } = new();
        public List<string> SampleRows { get; set; } = new();
        public string Instructions { get; set; } = string.Empty;
    }

    /// <summary>
    /// CSV column information
    /// </summary>
    public class CsvColumnInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Format { get; set; } = string.Empty;
        public string Example { get; set; } = string.Empty;
        public bool IsRequired { get; set; }
    }
}