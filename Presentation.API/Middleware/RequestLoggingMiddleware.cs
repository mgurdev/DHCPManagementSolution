using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Presentation.API.Middleware
{
    /// <summary>
    /// HTTP request/response logging middleware
    /// Her API çağrısını correlation ID ile loglar
    /// </summary>
    public class RequestLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;

        public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var correlationId = context.TraceIdentifier;
            var stopwatch = Stopwatch.StartNew();
            var request = context.Request;

            // Sensitive data masking - IP/MAC adreslerini log'a yazmıyoruz
            var sanitizedPath = SanitizePath(request.Path);

            _logger.LogInformation(
                "HTTP Request Started: {Method} {Path} | CorrelationId: {CorrelationId} | UserAgent: {UserAgent}",
                request.Method,
                sanitizedPath,
                correlationId,
                request.Headers.UserAgent.ToString());

            try
            {
                await _next(context);
            }
            finally
            {
                stopwatch.Stop();
                var response = context.Response;

                var logLevel = response.StatusCode >= 500 ? LogLevel.Error :
                              response.StatusCode >= 400 ? LogLevel.Warning :
                              LogLevel.Information;

                _logger.Log(logLevel,
                    "HTTP Request Completed: {Method} {Path} | Status: {StatusCode} | Duration: {Duration}ms | CorrelationId: {CorrelationId}",
                    request.Method,
                    sanitizedPath,
                    response.StatusCode,
                    stopwatch.ElapsedMilliseconds,
                    correlationId);
            }
        }

        private static string SanitizePath(string path)
        {
            // IP adresi veya MAC adresi içeren path'leri sanitize et
            // Örnek: /api/reservations/192.168.1.100 -> /api/reservations/{ip}
            if (string.IsNullOrEmpty(path)) return path;

            // IP pattern masking
            var ipPattern = @"\b\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}\b";
            path = System.Text.RegularExpressions.Regex.Replace(path, ipPattern, "{ip}");

            // MAC pattern masking  
            var macPattern = @"\b[0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}[:-][0-9A-Fa-f]{2}\b";
            path = System.Text.RegularExpressions.Regex.Replace(path, macPattern, "{mac}");

            return path;
        }
    }
}