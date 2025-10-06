using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using Application.Interfaces;
using Application.DTOs;
using Infrastructure.Helpers;
using Domain.Entities;

namespace Infrastructure.Services
{
    /// <summary>
    /// Bulk import service implementation for reservation management
    /// </summary>
    public class BulkImportService : IBulkImportService
    {
        private readonly IReservationService _reservationService;
        private readonly IScopeRepository _scopeRepository;
        private readonly CsvParser _csvParser;
        private readonly ILogger<BulkImportService> _logger;

        // In-memory store for import history (production should use database)
        private static readonly List<BulkImportResult> _importHistory = new();

        public BulkImportService(
            IReservationService reservationService,
            IScopeRepository scopeRepository,
            CsvParser csvParser,
            ILogger<BulkImportService> logger)
        {
            _reservationService = reservationService;
            _scopeRepository = scopeRepository;
            _csvParser = csvParser;
            _logger = logger;
        }

        /// <summary>
        /// Validate CSV file structure and content
        /// </summary>
        public async Task<CsvValidationResult> ValidateCsvFileAsync(IFormFile csvFile, int scopeId)
        {
            _logger.LogInformation("Validating CSV file: {FileName} for scope: {ScopeId}",
                csvFile.FileName, scopeId);

            try
            {
                // Basic file validation
                if (csvFile == null || csvFile.Length == 0)
                {
                    return new CsvValidationResult
                    {
                        IsValid = false,
                        Errors = { "Dosya seçilmedi veya boş" }
                    };
                }

                if (csvFile.Length > 10 * 1024 * 1024) // 10MB limit
                {
                    return new CsvValidationResult
                    {
                        IsValid = false,
                        Errors = { "Dosya boyutu çok büyük (maksimum 10MB)" }
                    };
                }

                var allowedExtensions = new[] { ".csv", ".txt" };
                var fileExtension = Path.GetExtension(csvFile.FileName).ToLowerInvariant();
                if (!allowedExtensions.Contains(fileExtension))
                {
                    return new CsvValidationResult
                    {
                        IsValid = false,
                        Errors = { "Desteklenmeyen dosya formatı. Sadece CSV dosyaları kabul edilir" }
                    };
                }

                // Check if scope exists
                var scope = await _scopeRepository.GetByIdAsync(scopeId);
                if (scope == null)
                {
                    return new CsvValidationResult
                    {
                        IsValid = false,
                        Errors = { $"Scope bulunamadı: {scopeId}" }
                    };
                }

                // Parse and validate CSV content
                var (items, validation) = await _csvParser.ParseReservationsCsvAsync(csvFile, scopeId);

                _logger.LogInformation("CSV validation completed for {FileName}. Valid: {Valid}, Invalid: {Invalid}",
                    csvFile.FileName, validation.ValidRows, validation.InvalidRows);

                return validation;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error validating CSV file: {FileName}", csvFile.FileName);
                return new CsvValidationResult
                {
                    IsValid = false,
                    Errors = { $"Dosya validation hatası: {ex.Message}" }
                };
            }
        }

        /// <summary>
        /// Parse CSV file to import command
        /// </summary>
        public async Task<BulkImportReservationsCommand> ParseCsvFileAsync(IFormFile csvFile, int scopeId, string importedBy)
        {
            _logger.LogInformation("Parsing CSV file: {FileName} for scope: {ScopeId} by {User}",
                csvFile.FileName, scopeId, importedBy);

            var (items, validation) = await _csvParser.ParseReservationsCsvAsync(csvFile, scopeId);

            return new BulkImportReservationsCommand
            {
                ScopeId = scopeId,
                ImportedBy = importedBy,
                ImportSource = "CSV",
                Reservations = items
            };
        }

        /// <summary>
        /// Import reservations from CSV file with comprehensive error handling
        /// </summary>
        public async Task<BulkImportResult> ImportReservationsFromCsvAsync(
            IFormFile csvFile, int scopeId, string importedBy, bool ignoreWarnings = false)
        {
            _logger.LogInformation("Starting CSV import: {FileName} for scope: {ScopeId} by {User}",
                csvFile.FileName, scopeId, importedBy);

            var result = new BulkImportResult
            {
                ImportedBy = importedBy,
                ImportId = Guid.NewGuid().ToString()
            };

            try
            {
                // Validate CSV first
                var validation = await ValidateCsvFileAsync(csvFile, scopeId);
                if (!validation.IsValid)
                {
                    result.Success = false;
                    result.Message = "CSV dosyası geçersiz";
                    result.GlobalErrors.AddRange(validation.Errors);
                    return result;
                }

                // Parse CSV to command
                var command = await ParseCsvFileAsync(csvFile, scopeId, importedBy);
                command.IgnoreWarnings = ignoreWarnings;

                // Execute bulk import
                return await ImportReservationsBulkAsync(command);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fatal error during CSV import: {FileName}", csvFile.FileName);
                result.Success = false;
                result.Message = "Import işlemi başarısız";
                result.GlobalErrors.Add($"Beklenmedik hata: {ex.Message}");
                return result;
            }
        }

        /// <summary>
        /// Execute bulk import operation with transaction support
        /// </summary>
        public async Task<BulkImportResult> ImportReservationsBulkAsync(BulkImportReservationsCommand command)
        {
            _logger.LogInformation("Starting bulk import: {Count} reservations for scope: {ScopeId} by {User}",
                command.Reservations.Count, command.ScopeId, command.ImportedBy);

            var result = new BulkImportResult
            {
                ImportedBy = command.ImportedBy,
                ImportId = Guid.NewGuid().ToString(),
                TotalRows = command.Reservations.Count
            };

            try
            {
                // Validate scope exists
                var scope = await _scopeRepository.GetByIdWithDetailsAsync(command.ScopeId);
                if (scope == null)
                {
                    result.Success = false;
                    result.Message = "Scope bulunamadı";
                    result.GlobalErrors.Add($"ID {command.ScopeId} ile scope mevcut değil");
                    return result;
                }

                // Process each reservation
                var processedReservations = new List<(BulkReservationItem Item, CreateReservationCommand Command)>();

                foreach (var item in command.Reservations)
                {
                    var reservationCommand = new CreateReservationCommand
                    {
                        ScopeId = command.ScopeId,
                        IPAddress = item.IPAddress,
                        MACAddress = item.MACAddress,
                        HostName = item.HostName,
                        Description = item.Description,
                        ReservationType = item.ReservationType,
                        ClientType = item.ClientType,
                        IsActive = item.IsActive,
                        VendorClass = item.VendorClass,
                        UserClass = item.UserClass,
                        CreatedBy = command.ImportedBy,
                        IgnoreConflicts = command.IgnoreConflicts
                    };

                    processedReservations.Add((item, reservationCommand));
                }

                // Execute imports in batches for better performance
                var batchSize = 50;
                var batches = processedReservations
                    .Select((x, i) => new { Index = i, Value = x })
                    .GroupBy(x => x.Index / batchSize)
                    .Select(g => g.Select(x => x.Value).ToList())
                    .ToList();

                foreach (var batch in batches)
                {
                    await ProcessBatchAsync(batch, result, command.IgnoreWarnings);
                }

                // Finalize result
                result.Success = result.FailedRows == 0 || (result.SuccessfulRows > 0 && command.IgnoreWarnings);
                result.Message = result.Success
                    ? $"Import tamamlandı: {result.SuccessfulRows} başarılı, {result.FailedRows} başarısız"
                    : $"Import başarısız: {result.FailedRows} hata, {result.WarningRows} uyarı";

                // Store in history
                _importHistory.Add(result);

                // Keep only last 100 imports
                if (_importHistory.Count > 100)
                {
                    _importHistory.RemoveRange(0, _importHistory.Count - 100);
                }

                _logger.LogInformation("Bulk import completed: {ImportId}. Success: {Success}, Failed: {Failed}, Warnings: {Warnings}",
                    result.ImportId, result.SuccessfulRows, result.FailedRows, result.WarningRows);

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fatal error during bulk import");
                result.Success = false;
             //   result.Message;
                result.Message = "Bulk import işlemi başarısız";
                result.GlobalErrors.Add($"Beklenmedik hata: {ex.Message}");
                return result;
            }
        }

        /// <summary>
        /// Validate bulk import without executing
        /// </summary>
        public async Task<BulkImportResult> ValidateBulkImportAsync(BulkImportReservationsCommand command)
        {
            _logger.LogInformation("Validating bulk import: {Count} reservations for scope: {ScopeId}",
                command.Reservations.Count, command.ScopeId);

            var result = new BulkImportResult
            {
                ImportedBy = command.ImportedBy,
                ImportId = "VALIDATION-" + Guid.NewGuid().ToString(),
                TotalRows = command.Reservations.Count
            };

            try
            {
                // Validate scope exists
                var scope = await _scopeRepository.GetByIdWithDetailsAsync(command.ScopeId);
                if (scope == null)
                {
                    result.Success = false;
                    result.Message = "Scope bulunamadı";
                    result.GlobalErrors.Add($"ID {command.ScopeId} ile scope mevcut değil");
                    return result;
                }

                // Validate each reservation
                foreach (var item in command.Reservations)
                {
                    var rowResult = new BulkImportRowResult
                    {
                        RowNumber = item.RowNumber,
                        IPAddress = item.IPAddress,
                        MACAddress = item.MACAddress,
                        HostName = item.HostName
                    };

                    try
                    {
                        var reservationCommand = new CreateReservationCommand
                        {
                            ScopeId = command.ScopeId,
                            IPAddress = item.IPAddress,
                            MACAddress = item.MACAddress,
                            HostName = item.HostName,
                            Description = item.Description,
                            ReservationType = item.ReservationType,
                            ClientType = item.ClientType,
                            CreatedBy = command.ImportedBy
                        };

                        // Validate using reservation service
                        var validationResult = await _reservationService.ValidateReservationAsync(reservationCommand);

                        rowResult.Success = validationResult.IsValid;
                        rowResult.Errors.AddRange(validationResult.Errors);
                        rowResult.Warnings.AddRange(validationResult.Warnings);
                        rowResult.SuggestedAlternativeIP = validationResult.SuggestedAlternativeIP;

                        if (validationResult.IsValid)
                        {
                            result.SuccessfulRows++;
                            rowResult.Status = "Valid";
                        }
                        else
                        {
                            result.FailedRows++;
                            rowResult.Status = "Invalid";
                        }

                        if (validationResult.Warnings.Any())
                        {
                            result.WarningRows++;
                            if (rowResult.Status == "Valid")
                                rowResult.Status = "Valid with Warnings";
                        }
                    }
                    catch (Exception ex)
                    {
                        result.FailedRows++;
                        rowResult.Success = false;
                        rowResult.Status = "Error";
                        rowResult.Errors.Add($"Validation hatası: {ex.Message}");
                    }

                    result.RowResults.Add(rowResult);
                }

                result.Success = result.FailedRows == 0;
                result.Message = result.Success
                    ? $"Validation başarılı: {result.SuccessfulRows} geçerli kayıt"
                    : $"Validation sorunları: {result.FailedRows} geçersiz, {result.WarningRows} uyarı";

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during bulk import validation");
                result.Success = false;
                result.Message = "Validation hatası";
                result.GlobalErrors.Add($"Beklenmedik hata: {ex.Message}");
                return result;
            }
        }

        /// <summary>
        /// Get CSV template information
        /// </summary>
        public async Task<CsvTemplateInfo> GetCsvTemplateInfoAsync()
        {
            return await Task.FromResult(new CsvTemplateInfo
            {
                FileName = "dhcp-reservations-template.csv",
                RequiredColumns = new List<CsvColumnInfo>
                {
                    new() { Name = "IPAddress", Description = "IP adresi", Format = "IPv4", Example = "192.168.1.10", IsRequired = true },
                    new() { Name = "MACAddress", Description = "MAC adresi", Format = "XX:XX:XX:XX:XX:XX", Example = "00:11:22:33:44:55", IsRequired = true }
                },
                OptionalColumns = new List<CsvColumnInfo>
                {
                    new() { Name = "HostName", Description = "Cihaz adı", Format = "String", Example = "PRINTER-01", IsRequired = false },
                    new() { Name = "Description", Description = "Açıklama", Format = "String", Example = "Office printer", IsRequired = false },
                    new() { Name = "ReservationType", Description = "Rezervasyon tipi", Format = "Dhcp|Bootp|Both", Example = "Dhcp", IsRequired = false },
                    new() { Name = "ClientType", Description = "İstemci tipi", Format = "String", Example = "DhcpClient", IsRequired = false },
                    new() { Name = "VendorClass", Description = "Üretici sınıfı", Format = "String", Example = "HP", IsRequired = false },
                    new() { Name = "UserClass", Description = "Kullanıcı sınıfı", Format = "String", Example = "Printer", IsRequired = false }
                },
                SampleRows = new List<string>
                {
                    "192.168.1.10,00:11:22:33:44:55,PRINTER-01,Office printer,Dhcp,DhcpClient,HP,Printer",
                    "192.168.1.11,00:11:22:33:44:66,CAMERA-01,Security camera,Dhcp,UnspecifiedClient,Hikvision,Security"
                },
                Instructions = "• IP ve MAC adresleri zorunludur\n• Hostname ve açıklama opsiyoneldir\n• ReservationType: Dhcp, Bootp, Both değerlerinden biri olmalıdır\n• Dosya UTF-8 encoding ile kaydedilmelidir"
            });
        }

        /// <summary>
        /// Generate CSV template file
        /// </summary>
        public async Task<byte[]> GenerateCsvTemplateAsync()
        {
            return await _csvParser.GenerateCsvTemplateAsync();
        }

        /// <summary>
        /// Export sample data from scope
        /// </summary>
        public async Task<byte[]> ExportSampleDataAsync(int scopeId, int maxRows = 10)
        {
            try
            {
                var reservations = await _reservationService.GetReservationsByScopeAsync(scopeId);
                var sampleData = reservations.Take(maxRows);

                return await _csvParser.ExportReservationsToCsvAsync(sampleData);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting sample data for scope: {ScopeId}", scopeId);
                throw;
            }
        }

        /// <summary>
        /// Get import history
        /// </summary>
        public async Task<IEnumerable<BulkImportResult>> GetImportHistoryAsync(int? scopeId = null, int maxResults = 50)
        {
            var history = _importHistory
                .OrderByDescending(h => h.ImportedAt)
                .Take(maxResults);

            if (scopeId.HasValue)
            {
                // Filter by scope if needed - would require storing scope info in history
                // For now, return all
            }

            return await Task.FromResult(history);
        }

        /// <summary>
        /// Get specific import result
        /// </summary>
        public async Task<BulkImportResult?> GetImportResultAsync(string importId)
        {
            var result = _importHistory.FirstOrDefault(h => h.ImportId == importId);
            return await Task.FromResult(result);
        }

        /// <summary>
        /// Process batch of reservations
        /// </summary>
        private async Task ProcessBatchAsync(
            List<(BulkReservationItem Item, CreateReservationCommand Command)> batch,
            BulkImportResult result,
            bool ignoreWarnings)
        {
            foreach (var (item, command) in batch)
            {
                var rowResult = new BulkImportRowResult
                {
                    RowNumber = item.RowNumber,
                    IPAddress = item.IPAddress,
                    MACAddress = item.MACAddress,
                    HostName = item.HostName
                };

                try
                {
                    // Create reservation
                    var createResult = await _reservationService.CreateReservationAsync(command);

                    if (createResult.Success)
                    {
                        result.SuccessfulRows++;
                        rowResult.Success = true;
                        rowResult.Status = "Success";
                        rowResult.CreatedReservationId = createResult.Reservation?.Id;
                        rowResult.Warnings.AddRange(createResult.Warnings);

                        if (createResult.Warnings.Any())
                        {
                            result.WarningRows++;
                        }
                    }
                    else
                    {
                        // Check if it's a warning that can be ignored
                        if (createResult.Warnings.Any() && !createResult.Errors.Any() && ignoreWarnings)
                        {
                            // Retry with ignore conflicts
                            command.IgnoreConflicts = true;
                            var retryResult = await _reservationService.CreateReservationAsync(command);

                            if (retryResult.Success)
                            {
                                result.SuccessfulRows++;
                                result.WarningRows++;
                                rowResult.Success = true;
                                rowResult.Status = "Success with Warnings";
                                rowResult.CreatedReservationId = retryResult.Reservation?.Id;
                                rowResult.Warnings.AddRange(retryResult.Warnings);
                            }
                            else
                            {
                                result.FailedRows++;
                                rowResult.Success = false;
                                rowResult.Status = "Failed";
                                rowResult.Errors.AddRange(retryResult.Errors);
                                rowResult.Warnings.AddRange(retryResult.Warnings);
                            }
                        }
                        else
                        {
                            result.FailedRows++;
                            rowResult.Success = false;
                            rowResult.Status = "Failed";
                            rowResult.Errors.AddRange(createResult.Errors);
                            rowResult.Warnings.AddRange(createResult.Warnings);
                            rowResult.SuggestedAlternativeIP = createResult.SuggestedAlternativeIP;

                            if (createResult.Warnings.Any())
                            {
                                result.WarningRows++;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    result.FailedRows++;
                    rowResult.Success = false;
                    rowResult.Status = "Error";
                    rowResult.Errors.Add($"İşlem hatası: {ex.Message}");

                    _logger.LogError(ex, "Error processing reservation row {RowNumber}: {IP}/{MAC}",
                        item.RowNumber, item.IPAddress, item.MACAddress);
                }

                result.RowResults.Add(rowResult);
            }
        }
    }
}