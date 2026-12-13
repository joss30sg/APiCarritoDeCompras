using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using ShoppingCartApi.Domain.Exceptions;
using ShoppingCartApi.Presentation.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace ShoppingCartApi.Middleware
{
    /// <summary>
    /// Único lugar donde las excepciones se convierten en respuestas HTTP. Los controladores
    /// no capturan excepciones: las del dominio llegan aquí y salen con su código y el formato ApiResponse.
    /// </summary>
    public class ExceptionHandlingMiddleware
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionHandlingMiddleware>? _logger;

        public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware>? logger = null)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext httpContext)
        {
            try
            {
                await _next(httpContext);
            }
            catch (Exception ex)
            {
                await HandleExceptionAsync(httpContext, ex);
            }
        }

        // Traduce cada excepción del dominio a su código HTTP. Lo desconocido es un 500 sin detalles.
        public static (int StatusCode, string Message, List<string> Errors) Map(Exception exception) => exception switch
        {
            ValidationException e => (StatusCodes.Status400BadRequest, e.Message, e.Errors.Values.SelectMany(v => v).ToList()),
            InvalidCredentialsException e => (StatusCodes.Status401Unauthorized, e.Message, new List<string>()),
            PaymentDeclinedException e => (StatusCodes.Status402PaymentRequired, e.Message, new List<string>()),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Message, new List<string>()),
            ConflictException e => (StatusCodes.Status409Conflict, e.Message, e.Details.ToList()),
            IdempotencyKeyMismatchException e => (StatusCodes.Status422UnprocessableEntity, e.Message, new List<string>()),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.", new List<string>())
        };

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            var (statusCode, message, errors) = Map(exception);

            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                // El detalle queda en los registros del servidor, nunca en la respuesta
                _logger?.LogError(exception, "Error no controlado en {Method} {Path}", context.Request.Method, context.Request.Path);
            }

            if (context.Response.HasStarted)
            {
                return;
            }

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            var body = ApiResponse.ErrorResponse(message, statusCode, errors);
            await context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions));
        }
    }
}
