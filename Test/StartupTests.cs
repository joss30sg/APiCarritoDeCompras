using Xunit;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using System.Linq;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Diagnostics;

namespace ShoppingCartApi.Tests
{
    public class StartupTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;

        public StartupTests(WebApplicationFactory<Program> factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task Configure_ShouldUseSwaggerInDevelopmentAndNotTesting()
        {
            // Arrange
            var client = _factory.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((context, conf) =>
                {
                    conf.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        {"ASPNETCORE_ENVIRONMENT", "Development"}
                    });
                });
            }).CreateClient();

            // Act
            var response = await client.GetAsync("/swagger");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public async Task Configure_ShouldNotUseSwaggerInProduction()
        {
            // Arrange
            var client = _factory.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.ConfigureAppConfiguration((context, conf) =>
                {
                    conf.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        {"ASPNETCORE_ENVIRONMENT", "Production"},
                        {"Jwt:Key", "clave-de-prueba-solo-para-tests-0123456789"}
                    });
                });
            }).CreateClient();

            // Act
            var response = await client.GetAsync("/swagger");

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.NotFound); // Or other appropriate status if not found
        }

        [Fact]
        public async Task Configure_ShouldAddSecurityHeaders()
        {
            // Arrange
            var client = _factory.CreateClient();

            // Act
            var response = await client.GetAsync("/"); // Cualquier endpoint para obtener una respuesta

            // Assert
            response.Headers.Should().ContainKey("X-Content-Type-Options").WhoseValue.Should().Contain("nosniff");
            response.Headers.Should().ContainKey("X-Frame-Options").WhoseValue.Should().Contain("DENY");
            response.Headers.Should().ContainKey("Referrer-Policy").WhoseValue.Should().Contain("strict-origin-when-cross-origin");
            response.Headers.Should().ContainKey("Permissions-Policy").WhoseValue.Should().Contain("geolocation=(), microphone=(), camera=()");
        }

        // Si el 429 sale sin cabeceras CORS, el navegador lo muestra como bloqueo de CORS
        // y el frontend no puede leer el error real.
        [Fact]
        public async Task RateLimitResponse_IncludesCorsHeaders()
        {
            var client = _factory.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((context, conf) =>
                {
                    conf.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        { "RateLimit:LoginAttempts", "1" },
                        { "Cors:AllowedOrigins:0", "http://localhost:4200" }
                    });
                });
            }).CreateClient();

            HttpResponseMessage? limited = null;
            for (var i = 0; i < 10 && limited == null; i++)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
                {
                    Content = JsonContent.Create(new { username = "testuser", password = "incorrecta" })
                };
                request.Headers.Add("Origin", "http://localhost:4200");
                var response = await client.SendAsync(request);
                if (response.StatusCode == HttpStatusCode.TooManyRequests) limited = response;
            }

            limited.Should().NotBeNull();
            limited!.Headers.Should().ContainKey("Access-Control-Allow-Origin")
                .WhoseValue.Should().Contain("http://localhost:4200");
        }

        [Fact]
        public async Task Products_ReturnsCatalogWithoutToken()
        {
            var client = _factory.WithWebHostBuilder(b => b.UseEnvironment("Testing")).CreateClient();

            var body = await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/products");

            var products = body.GetProperty("data").EnumerateArray().ToList();
            products.Should().HaveCount(24);
            products[0].GetProperty("name").GetString().Should().Be("Laptop Dell XPS 13");
            products.Should().ContainSingle(p => p.GetProperty("stock").GetInt32() == 0);
        }

        [Fact]
        public async Task Health_Returns200()
        {
            var client = _factory.WithWebHostBuilder(b => b.UseEnvironment("Testing")).CreateClient();

            var response = await client.GetAsync("/health");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Fact]
        public void Production_WithoutJwtKey_FailsAtStartup()
        {
            var factory = _factory.WithWebHostBuilder(b =>
            {
                b.UseEnvironment("Production");
                b.ConfigureAppConfiguration((context, conf) =>
                    conf.AddInMemoryCollection(new Dictionary<string, string?> { { "Jwt:Key", "" } }));
            });

            var act = () => factory.CreateClient();

            act.Should().Throw<System.InvalidOperationException>().WithMessage("*Jwt:Key*");
        }

        [Fact]
        public async Task Production_SendsContentSecurityPolicy()
        {
            var client = _factory.WithWebHostBuilder(b =>
            {
                b.UseEnvironment("Production");
                b.ConfigureAppConfiguration((context, conf) =>
                    conf.AddInMemoryCollection(new Dictionary<string, string?> { { "Jwt:Key", "clave-de-prueba-solo-para-tests-0123456789" } }));
            }).CreateClient();

            var response = await client.GetAsync("/api/v1/products");

            response.Headers.Should().ContainKey("Content-Security-Policy")
                .WhoseValue.Should().ContainSingle(v => v.Contains("frame-ancestors 'none'") && v.Contains("https://images.unsplash.com"));
        }

        [Theory]
        [InlineData("Production", false)]
        [InlineData("Development", true)]
        public void GeneratedSeedPassword_IsLoggedOnlyOutsideProduction(string environmentName, bool shouldAppear)
        {
            var logger = new ListLogger();
            var environment = new Moq.Mock<IHostEnvironment>();
            environment.SetupGet(e => e.EnvironmentName).Returns(environmentName);

            _ = new ShoppingCartApi.Infrastructure.Repositories.InMemoryUserRepository(
                new ConfigurationBuilder().Build(), logger, environment.Object);

            logger.Messages.Should().HaveCount(2);
            logger.Messages.Any(m => m.Contains("Aa1!")).Should().Be(shouldAppear);
        }

        private sealed class ListLogger : Microsoft.Extensions.Logging.ILogger<ShoppingCartApi.Infrastructure.Repositories.InMemoryUserRepository>
        {
            public List<string> Messages { get; } = new List<string>();
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
            public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => Messages.Add(formatter(state, exception));
        }
    }
}
