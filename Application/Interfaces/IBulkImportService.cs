using Application.DTOs;
using Microsoft.AspNetCore.Http;

namespace Application.Interfaces
{
    /// <summary>
    /// Bulk import service for reservation management
    /// </summary>
    public interface IBulkImportService
    {
        // CSV Operations
        Task<CsvValidationResult> ValidateCsvFileAsync(IFormFile csvFile, int scopeId);
        Task<BulkImportReservationsCommand> ParseCsvFileAsync(IFormFile csvFile, int scopeId, string importedBy);
        Task<BulkImportResult> ImportReservationsFromCsvAsync(IFormFile csvFile, int scopeId, string importedBy, bool ignoreWarnings = false);

        // Bulk Operations
        Task<BulkImportResult> ImportReservationsBulkAsync(BulkImportReservationsCommand command);
        Task<BulkImportResult> ValidateBulkImportAsync(BulkImportReservationsCommand command);

        // Template & Help
        Task<CsvTemplateInfo> GetCsvTemplateInfoAsync();
        Task<byte[]> GenerateCsvTemplateAsync();
        Task<byte[]> ExportSampleDataAsync(int scopeId, int maxRows = 10);

        // Import History & Status
        Task<IEnumerable<BulkImportResult>> GetImportHistoryAsync(int? scopeId = null, int maxResults = 50);
        Task<BulkImportResult?> GetImportResultAsync(string importId);
    }
}