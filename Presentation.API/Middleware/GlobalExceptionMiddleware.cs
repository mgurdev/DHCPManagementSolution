using System;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Common.Exceptions;
using Common.Models;

namespace Presentation.API.Middleware
{
    /// <summary>
    /// Global exception handling middleware
    /// Tüm unhandled exception'ları yakalar ve standardize edilmiş JSON response döner
    /// </summary>
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;

        public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception occurred. TraceId: {TraceId}", context.TraceIdentifier);
                await HandleExceptionAsync(context, ex);
            }
        }

        private static async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            context.Response.ContentType = "application/json";

            var response = exception switch
            {
                ValueObjectValidationException voEx => ErrorResponse.Create(
                    title: "Validation Error",
                    detail: voEx.Message,
                    status: (int)HttpStatusCode.BadRequest,
                    traceId: context.TraceIdentifier),

                DomainException domainEx => ErrorResponse.Create(
                    title: "Business Rule Violation",
                    detail: domainEx.Message,
                    status: (int)HttpStatusCode.BadRequest,
                    traceId: context.TraceIdentifier),

                ArgumentException argEx => ErrorResponse.Create(
                    title: "Invalid Argument",
                    detail: argEx.Message,
                    status: (int)HttpStatusCode.BadRequest,
                    traceId: context.TraceIdentifier),

                UnauthorizedAccessException => ErrorResponse.Create(
                    title: "Unauthorized",
                    detail: "You are not authorized to perform this action",
                    status: (int)HttpStatusCode.Unauthorized,
                    traceId: context.TraceIdentifier),

                _ => ErrorResponse.Create(
                    title: "Internal Server Error",
                    detail: "An unexpected error occurred. Please try again later.",
                    status: (int)HttpStatusCode.InternalServerError,
                    traceId: context.TraceIdentifier)
            };

            // ValueObject validation hatalarında ek detay
            if (exception is ValueObjectValidationException voException)
            {
                response.Errors.Add("property", voException.PropertyName);
                response.Errors.Add("invalidValue", voException.InvalidValue);
            }

            context.Response.StatusCode = response.Status;

            var jsonResponse = JsonSerializer.Serialize(response, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true
            });

            await context.Response.WriteAsync(jsonResponse);
        }
    }
}