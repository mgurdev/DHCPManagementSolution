using System;
using System.Collections.Generic;

namespace Common.Models
{
    /// <summary>
    /// API error response standardı
    /// </summary>
    public class ErrorResponse
    {
        public string Title { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public int Status { get; set; }
        public string TraceId { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public Dictionary<string, object> Errors { get; set; } = new();

        public static ErrorResponse Create(string title, string detail, int status, string traceId)
        {
            return new ErrorResponse
            {
                Title = title,
                Detail = detail,
                Status = status,
                TraceId = traceId,
                Timestamp = DateTime.UtcNow
            };
        }
    }
}