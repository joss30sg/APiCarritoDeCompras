using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ShoppingCartApi.Domain.Interfaces;
using ShoppingCartApi.Infrastructure.Repositories;
using Xunit;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Net;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using System.Net.Http.Json;

namespace ShoppingCartApi.Tests
{
    public class ProgramTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;

        public ProgramTests(WebApplicationFactory<Program> factory)
        {
            _factory = factory;
        }

        [Fact]
        public void ConfigureServices_RegistersRepositories()
        {
            // Arrange
            var services = new ServiceCollection();
            // Provide a dummy JWT key for the configuration to prevent "Jwt:Key not found" error
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    {"Jwt:Key", "supersecretkeyforjwttesting"}
                })
                .Build();

            var builder = WebApplication.CreateBuilder();
            builder.Configuration.AddConfiguration(configuration);
            builder.Services.AddSingleton<IConfiguration>(configuration); // Add IConfiguration

            // Act
            var startup = new Startup(configuration); // Create an instance of Startup with configuration
            startup.ConfigureServices(builder.Services); // Call ConfigureServices

            // Assert
            builder.Services.Should().Contain(s => s.ServiceType == typeof(IShoppingCartRepository) && s.ImplementationType == typeof(InMemoryShoppingCartRepository));
            builder.Services.Should().Contain(s => s.ServiceType == typeof(IUserRepository) && s.ImplementationType == typeof(InMemoryUserRepository));

            // El catálogo y la reposición de stock de la demo comparten la misma instancia
            using var provider = builder.Services.BuildServiceProvider();
            var products = provider.GetRequiredService<IProductRepository>();
            products.Should().BeOfType<InMemoryProductRepository>();
            provider.GetRequiredService<IStockReplenisher>().Should().BeSameAs(products);
        }

        [Fact]
        public async Task JwtAuthentication_IsConfiguredCorrectly()
        {
            // Arrange: la app con su configuración JWT real
            var client = _factory.CreateClient();

            // Act: acceder a un endpoint protegido sin token
            var response = await client.GetAsync("/api/v1/shopping-cart");

            // Assert: el esquema JWT rechaza la petición
            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await response.Content.ReadAsStringAsync()).Should().Contain("Token no proporcionado o inválido");
        }
    }

}
