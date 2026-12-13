using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ShoppingCartApi.Extensions;
using ShoppingCartApi.Middleware;

public partial class Program
{
    public static void Main(string[] args)
    {
        CreateHostBuilder(args).Build().Run();
    }

    public static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .ConfigureWebHostDefaults(webBuilder =>
            {
                webBuilder.UseStartup<Startup>();
                // No anunciar el servidor web en cada respuesta
                webBuilder.ConfigureKestrel(options => options.AddServerHeader = false);
            });
}

/// <summary>
/// Arma la aplicación. Cada bloque de configuración vive en su método de extensión (carpeta Extensions).
/// </summary>
public class Startup
{
    public IConfiguration Configuration { get; }

    private bool _jwtKeyGenerated;
    private bool _corsEnabled;
    private bool _behindProxy;

    public Startup(IConfiguration configuration)
    {
        Configuration = configuration;
    }

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddControllers();
        services.AddSwaggerDocumentation();
        services.AddApplicationServices();
        services.AddOrderTracking(Configuration);
        services.AddDemoStockReplenishment(Configuration);
        services.AddRateLimiting(Configuration);
        services.AddHealthChecks();
        _behindProxy = services.AddProxySupport(Configuration);
        _corsEnabled = services.AddCorsPolicy(Configuration);
        _jwtKeyGenerated = services.AddJwtAuthentication(Configuration);
    }

    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        // Con una clave aleatoria, cada reinicio o instancia de Azure invalidaría las sesiones.
        if (env.IsProduction() && _jwtKeyGenerated)
        {
            throw new InvalidOperationException("Jwt:Key is required in Production. Set the Jwt__Key app setting (at least 32 characters).");
        }

        // Solo detrás del proxy de Azure: sin proxy, cualquiera podría inventar su IP con X-Forwarded-For.
        if (_behindProxy)
        {
            app.UseForwardedHeaders();
        }

        // CORS va primero: así también los errores y el 429 del rate limiting llevan sus cabeceras
        // y el navegador muestra el error real en vez de un bloqueo de CORS.
        if (_corsEnabled)
        {
            app.UseCors(SecurityExtensions.CorsPolicyName);
        }

        // Convierte las excepciones en respuestas HTTP (400, 402, 404, 409, 422, 500)
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseMiddleware<RateLimitingMiddleware>(app.ApplicationServices.GetRequiredService<RateLimitOptions>());

        if (env.IsDevelopment() && !env.IsEnvironment("Testing"))
        {
            app.UseSwaggerDocumentation();
        }
        else
        {
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseSecurityHeaders(env);
        app.UseStaticFiles(); // el build de Angular en wwwroot

        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();

        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
            endpoints.MapHealthChecks("/health");
            endpoints.MapSpaFallback(env);
        });
    }
}
