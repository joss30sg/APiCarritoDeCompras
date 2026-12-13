using FluentAssertions;
using Microsoft.AspNetCore.Http;
using ShoppingCartApi.Domain.Exceptions;
using ShoppingCartApi.Middleware;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace ShoppingCartApi.Tests
{
    // El middleware es el único lugar que convierte excepciones en respuestas HTTP
    public class ExceptionHandlingMiddlewareTests
    {
        private static async Task<(int Status, JsonElement Body)> Run(Exception exception)
        {
            var context = new DefaultHttpContext();
            context.Response.Body = new MemoryStream();
            var middleware = new ExceptionHandlingMiddleware(_ => throw exception);

            await middleware.InvokeAsync(context);

            context.Response.Body.Position = 0;
            var body = await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);
            return (context.Response.StatusCode, body);
        }

        [Fact]
        public async Task Validation_Returns400_WithErrors()
        {
            var (status, body) = await Run(new ValidationException(new[] { "Product 999 does not exist." }));

            status.Should().Be(400);
            body.GetProperty("success").GetBoolean().Should().BeFalse();
            body.GetProperty("errors")[0].GetString().Should().Be("Product 999 does not exist.");
        }

        [Fact]
        public async Task InvalidCredentials_Returns401_WithGenericMessage()
        {
            var (status, body) = await Run(new InvalidCredentialsException());

            status.Should().Be(401);
            body.GetProperty("message").GetString().Should().Be("Invalid credentials");
        }

        [Fact]
        public async Task PaymentDeclined_Returns402()
        {
            var (status, _) = await Run(new PaymentDeclinedException("The card was declined."));

            status.Should().Be(402);
        }

        [Fact]
        public async Task NotFound_Returns404()
        {
            var (status, body) = await Run(new NotFoundException("Cart not found"));

            status.Should().Be(404);
            body.GetProperty("message").GetString().Should().Be("Cart not found");
        }

        [Fact]
        public async Task Conflict_Returns409_WithDetails()
        {
            var (status, body) = await Run(new ConflictException("already purchased", new[] { "1: Laptop" }));

            status.Should().Be(409);
            body.GetProperty("errors")[0].GetString().Should().Be("1: Laptop");
        }

        [Fact]
        public async Task IdempotencyKeyMismatch_Returns422()
        {
            var (status, _) = await Run(new IdempotencyKeyMismatchException());

            status.Should().Be(422);
        }

        [Fact]
        public async Task UnexpectedError_Returns500_WithoutInternalDetails()
        {
            var (status, body) = await Run(new InvalidOperationException("connection string leaked: Server=db;Password=x"));

            status.Should().Be(500);
            body.GetRawText().Should().NotContain("Password");
            body.GetProperty("message").GetString().Should().Be("An unexpected error occurred.");
        }
    }
}
