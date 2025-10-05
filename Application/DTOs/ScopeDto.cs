using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>
    /// Scope data transfer object - API responses için
    /// </summary>
    public class ScopeDto
    {
        public int Id { get; set; }
        public int ServerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Subnet { get; set; } = string.Empty;
        public string RangeStart { get; set; } = string.Empty;
        public string RangeEnd { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public string ScopeState { get; set; } = string.Empty;
        public int LeaseDuration { get; set; }
        public string? DnsServer1 { get; set; }
        public string? DnsServer2 { get; set; }
        public string? DefaultGateway { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastSyncAt { get; set; }

        // Server information
        public DhcpServerDto Server { get; set; } = new();

        // Calculated properties
        public int TotalIPCount { get; set; }
        public int UsedIPCount { get; set; }
        public int AvailableIPCount { get; set; }
        public double UtilizationPercentage { get; set; }
        public bool IsHighlyUtilized { get; set; }

        // Related data counts
        public int ReservationCount { get; set; }
        public int ActiveLeaseCount { get; set; }
    }

    /// <summary>
    /// DHCP Server DTO for scope responses
    /// </summary>
    public class DhcpServerDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    /// <summary>
    /// Scope list item DTO - listing için optimized
    /// </summary>
    public class ScopeListDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Subnet { get; set; } = string.Empty;
        public string RangeStart { get; set; } = string.Empty;
        public string RangeEnd { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public string ScopeState { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string ServerName { get; set; } = string.Empty;
        public int TotalIPCount { get; set; }
        public double UtilizationPercentage { get; set; }
        public bool IsHighlyUtilized { get; set; }
    }

    /// <summary>
    /// Create scope command
    /// </summary>
    public class CreateScopeCommand
    {
        public int ServerId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Subnet { get; set; } = string.Empty;
        public string RangeStart { get; set; } = string.Empty;
        public string RangeEnd { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsEnabled { get; set; } = true;
        public int LeaseDuration { get; set; } = 8;
        public string? DnsServer1 { get; set; }
        public string? DnsServer2 { get; set; }
        public string? DefaultGateway { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
    }

    /// <summary>
    /// Update scope command
    /// </summary>
    public class UpdateScopeCommand
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Subnet { get; set; }
        public string? RangeStart { get; set; }
        public string? RangeEnd { get; set; }
        public string? Description { get; set; }
        public bool? IsEnabled { get; set; }
        public int? LeaseDuration { get; set; }
        public string? DnsServer1 { get; set; }
        public string? DnsServer2 { get; set; }
        public string? DefaultGateway { get; set; }
        public string UpdatedBy { get; set; } = string.Empty;
    }

    /// <summary>
    /// Scope operation result
    /// </summary>
    public class ScopeOperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public ScopeDto? Scope { get; set; }
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
    }
}