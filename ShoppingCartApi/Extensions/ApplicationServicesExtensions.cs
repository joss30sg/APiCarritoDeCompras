using System;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using ShoppingCartApi.Application.Services;
using ShoppingCartApi.Application.UseCases.PlaceOrder;
using ShoppingCartApi.Domain.Interfaces;
using ShoppingCartApi.Infrastructure.Concurrency;
using ShoppingCartApi.Infrastructure.Demo;
using ShoppingCartApi.Infrastructure.Payments;
using ShoppingCartApi.Infrastructure.Repositories;
using ShoppingCartApi.Middleware;

namespace ShoppingCartApi.Extensions
{
    // Casos de uso, repositorios y servicios propios de la tienda
    public static class ApplicationServicesExtensions
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));
            services.AddScoped<IAuthenticationService, AuthenticationService>();

            // Datos en memoria: se pierden al reiniciar (una sola instancia en Azure)
            services.AddSingleton<IShoppingCartRepository, InMemoryShoppingCartRepository>();
            services.AddSingleton<InMemoryProductRepository>();
            services.AddSingleton<IProductRepository>(sp => sp.GetRequiredService<InMemoryProductRepository>());
            services.AddSingleton<IStockReplenisher>(sp => sp.GetRequiredService<InMemoryProductRepository>());
            services.AddSingleton<IUserRepository, InMemoryUserRepository>();
            services.AddSingleton<IOrderRepository, InMemoryOrderRepository>();

            // Un pago a la vez por proceso; con varias instancias se usaría un lock distribuido
            services.AddSingleton<IPaymentLock, InMemoryPaymentLock>();

            // Pasarela de pago: para cobrar de verdad se reemplaza por Stripe, Culqi o Mercado Pago
            services.AddSingleton<IPaymentProcessor, DemoPaymentProcessor>();
            return services;
        }

        // Seguimiento del envío; OrderTracking:StepSeconds fija cuánto dura cada etapa en la demo.
        public static IServiceCollection AddOrderTracking(this IServiceCollection services, IConfiguration configuration)
        {
            var seconds = configuration.GetValue("OrderTracking:StepSeconds", 120);
            services.AddSingleton(new OrderTrackingOptions { StepDuration = TimeSpan.FromSeconds(Math.Max(1, seconds)) });
            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton<IOrderTracker, OrderTracker>();
            return services;
        }

        // Demo pública: el stock vuelve a su valor inicial cada Demo:StockResetMinutes (0 lo desactiva).
        public static IServiceCollection AddDemoStockReplenishment(this IServiceCollection services, IConfiguration configuration)
        {
            var minutes = configuration.GetValue("Demo:StockResetMinutes", 60);
            services.AddSingleton(new DemoOptions { StockResetInterval = TimeSpan.FromMinutes(Math.Max(0, minutes)) });
            services.TryAddSingleton(TimeProvider.System);
            services.AddHostedService<StockReplenishmentService>();
            return services;
        }

        public static IServiceCollection AddRateLimiting(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddSingleton(new RateLimitOptions
            {
                LoginAttempts = configuration.GetValue("RateLimit:LoginAttempts", 5),
                RegisterAttempts = configuration.GetValue("RateLimit:RegisterAttempts", 3),
                GeneralLimit = configuration.GetValue("RateLimit:GeneralLimit", 100),
                WindowSizeMinutes = configuration.GetValue("RateLimit:WindowSizeMinutes", 1)
            });
            services.TryAddSingleton(TimeProvider.System);
            return services;
        }
    }
}
