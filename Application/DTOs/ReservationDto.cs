using System;
using System.Text.Json.Serialization;

namespace Application.DTOs
{
    /// <summary>
    /// Reservation data transfer object - API responses için
    /// </summary>
    public class ReservationDto
    {
        public int Id { get; set; }
        public int ScopeId { get; set; }
        public string IPAddress { get; set; } = string.Empty;
        public string MACAddress { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string CreatedBy { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? LastModifiedAt { get; set; }
        public string? LastModifiedBy { get; set; }

        // Remote DHCP server specific fields
        public string ReservationType { get; set; } = string.Empty;
        public string ClientType { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime? LastSeenAt { get; set; }
        public string? VendorClass { get; set; }
        public string? UserClass { get; set; }

        // Scope information
        public ScopeBasicDto Scope { get; set; } = new();

        // Calculated properties
        public bool IsRecentlyActive { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public bool IsConflicted { get; set; }
        public List<string> ConflictReasons { get; set; } = new();

        // Network information
        public bool IsInScopeRange { get; set; }
        public string Status { get; set; } = string.Empty; // Active, Inactive, Conflicted
    }

    /// <summary>
    /// Basic scope information for reservation responses
    /// </summary>
    public class ScopeBasicDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Subnet { get; set; } = string.Empty;
        public string RangeStart { get; set; } = string.Empty;
        public string RangeEnd { get; set; } = string.Empty;
        public string ServerName { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
    }

    /// <summary>
    /// Reservation list item DTO - listing için optimized
    /// </summary>
    public class ReservationListDto
    {
        public int Id { get; set; }
        public string IPAddress { get; set; } = string.Empty;
        public string MACAddress { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ReservationType { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastSeenAt { get; set; }
        public string ScopeName { get; set; } = string.Empty;
        public string ServerName { get; set; } = string.Empty;
        public bool IsRecentlyActive { get; set; }
        public bool IsConflicted { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    /// <summary>
    /// Create reservation command
    /// </summary>
    public class CreateReservationCommand
    {
        public int ScopeId { get; set; }
        public string IPAddress { get; set; } = string.Empty;
        public string MACAddress { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ReservationType { get; set; } = "Dhcp";
        public string ClientType { get; set; } = "UnspecifiedClient";
        public bool IsActive { get; set; } = true;
        public string? VendorClass { get; set; }
        public string? UserClass { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public bool IgnoreConflicts { get; set; } = false; // Force creation despite warnings
    }

    /// <summary>
    /// Update reservation command
    /// </summary>
    public class UpdateReservationCommand
    {
        public int Id { get; set; }
        public string? IPAddress { get; set; }
        public string? MACAddress { get; set; }
        public string? HostName { get; set; }
        public string? Description { get; set; }
        public string? ReservationType { get; set; }
        public string? ClientType { get; set; }
        public bool? IsActive { get; set; }
        public string? VendorClass { get; set; }
        public string? UserClass { get; set; }
        public string ModifiedBy { get; set; } = string.Empty;
        public bool IgnoreConflicts { get; set; } = false;
    }

    /// <summary>
    /// Reservation operation result
    /// </summary>
    public class ReservationOperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public ReservationDto? Reservation { get; set; }
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<string> ConflictDetails { get; set; } = new();
        public string? SuggestedAlternativeIP { get; set; }

        // Additional metadata
        public bool HasConflicts => ConflictDetails.Any();
        public bool RequiresConfirmation => Warnings.Any() || HasConflicts;
    }

    /// <summary>
    /// Reservation validation result
    /// </summary>
    public class ReservationValidationResult
    {
        public bool IsValid { get; set; }
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<string> ConflictDetails { get; set; } = new();
        public string? SuggestedAlternativeIP { get; set; }
        public bool CanProceedWithWarnings { get; set; }
    }
}