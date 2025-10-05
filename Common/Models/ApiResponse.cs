using System.Text.Json.Serialization;

namespace Common.Models
{
    /// <summary>
    /// Standard API response wrapper - ASP.NET Core 8 best practice
    /// </summary>
    /// <typeparam name="T">Response data type</typeparam>
    public class ApiResponse<T>
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("data")]
        public T? Data { get; set; }

        [JsonPropertyName("errors")]
        public List<string> Errors { get; set; } = new();

        [JsonPropertyName("warnings")]
        public List<string> Warnings { get; set; } = new();

        [JsonPropertyName("metadata")]
        public Dictionary<string, object> Metadata { get; set; } = new();

        [JsonPropertyName("timestamp")]
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        [JsonPropertyName("traceId")]
        public string? TraceId { get; set; }

        /// <summary>
        /// Create successful response
        /// </summary>
        public static ApiResponse<T> SuccessResult(T data, string message = "Success")
        {
            return new ApiResponse<T>
            {
                Success = true,
                Message = message,
                Data = data
            };
        }

        /// <summary>
        /// Create error response
        /// </summary>
        public static ApiResponse<T> ErrorResult(string message, List<string>? errors = null)
        {
            return new ApiResponse<T>
            {
                Success = false,
                Message = message,
                Errors = errors ?? new List<string>()
            };
        }

        /// <summary>
        /// Create response with warnings
        /// </summary>
        public static ApiResponse<T> SuccessWithWarnings(T data, string message, List<string> warnings)
        {
            return new ApiResponse<T>
            {
                Success = true,
                Message = message,
                Data = data,
                Warnings = warnings
            };
        }
    }

    /// <summary>
    /// Non-generic API response for operations without return data
    /// </summary>
    public class ApiResponse : ApiResponse<object>
    {
        /// <summary>
        /// Create successful response without data
        /// </summary>
        public static ApiResponse CreateSuccess(string message = "Operation completed successfully")
        {
            return new ApiResponse
            {
                Success = true,
                Message = message
            };
        }


        /// <summary>
        /// Create error response without data
        /// </summary>
        public static new ApiResponse ErrorResult(string message, List<string>? errors = null)
        {
            return new ApiResponse
            {
                Success = false,
                Message = message,
                Errors = errors ?? new List<string>()
            };
        }
    }

    /// <summary>
    /// Paginated response wrapper
    /// </summary>
    /// <typeparam name="T">Data type</typeparam>
    public class PaginatedResponse<T> : ApiResponse<IEnumerable<T>>
    {
        // ✅ Bu property'leri ekle
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public bool HasPreviousPage => Page > 1;
        public bool HasNextPage => Page < TotalPages;

        // ✅ Helper method'ları ekle
        public static PaginatedResponse<T> Create(
            IEnumerable<T> data,
            int page,
            int pageSize,
            int totalCount,
            string message = "Data successfully retrieved")
        {
            return new PaginatedResponse<T>
            {
                Success = true,
                Message = message,
                Data = data,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                Errors = new List<string>(),
                Warnings = new List<string>(),
                Metadata = new Dictionary<string, object>()
            };
        }
    }

//public class PaginatedResponse<T> : ApiResponse<IEnumerable<T>>
//{
//    [JsonPropertyName("pagination")]
//    public PaginationInfo Pagination { get; set; } = new();
//    public int Page { get; set; }
//    public int PageSize { get; set; }
//    public int TotalCount { get; set; }
//    public int TotalPages { get; set; }

//    /// <summary>
//    /// Create successful paginated response
//    /// </summary>
//    public static PaginatedResponse<T> CreateSuccess(
//        IEnumerable<T> data,
//        int page,
//        int pageSize,
//        int totalCount,
//        string message = "Success")
//    {
//        return new PaginatedResponse<T>
//        {
//            Success = true,
//            Message = message,
//            Data = data,
//            Pagination = new PaginationInfo
//            {
//                Page = page,
//                PageSize = pageSize,
//                TotalCount = totalCount,
//                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
//                HasNext = page * pageSize < totalCount,
//                HasPrevious = page > 1
//            }
//        };
//    }
//}

/// <summary>
/// Pagination metadata
/// </summary>
public class PaginationInfo
    {
        [JsonPropertyName("page")]
        public int Page { get; set; }

        [JsonPropertyName("pageSize")]
        public int PageSize { get; set; }

        [JsonPropertyName("totalCount")]
        public int TotalCount { get; set; }

        [JsonPropertyName("totalPages")]
        public int TotalPages { get; set; }

        [JsonPropertyName("hasNext")]
        public bool HasNext { get; set; }

        [JsonPropertyName("hasPrevious")]
        public bool HasPrevious { get; set; }
    }
}