using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

using System;
using System.Text;

namespace ShoppingCartApi.Extensions
{
    // Autenticación JWT, CORS, proxy de Azure y encabezados de seguridad
    public static class SecurityExtensions
    {
        public const string CorsPolicyName = "AllowSpecificOrigin";

        // Política de contenido para el frontend: solo scripts propios e imágenes del catálogo (Unsplash).
        private const string ContentSecurityPolicy =
            "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data: https://images.unsplash.com; connect-src 'self'; font-src 'self'; " +
            "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

        /// <summary>Configura JWT. Devuelve true si no había Jwt:Key y se generó una temporal.</summary>
        public static bool AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
        {
            var keyGenerated = false;
            // Configuración de autenticación JWT
            // La clave se define con Jwt__Key (variable de entorno o user-secrets).
            // Si falta, se genera una clave aleatoria temporal: los tokens dejan de valer al reiniciar.
            // En producción falta de clave es un error (ver Configure).
            var jwtSecret = configuration["Jwt:Key"];
            if (string.IsNullOrWhiteSpace(jwtSecret))
            {
                keyGenerated = true;
                jwtSecret = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));
                configuration["Jwt:Key"] = jwtSecret; // la usa también AuthenticationService
                Console.WriteLine("[JWT] Jwt__Key no está definido; se generó una clave temporal para esta ejecución");
            }
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = configuration["Jwt:Issuer"],
                        ValidAudience = configuration["Jwt:Audience"],
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret))
                    };

                    // Manejar errores de autenticación - retornar 401 en lugar de 500
                    options.Events = new JwtBearerEvents
                    {
                        OnChallenge = async context =>
                        {
                            context.HandleResponse();
                            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                            context.Response.ContentType = "application/json";

                            var response = new
                            {
                                statusCode = 401,
                                message = "Token no proporcionado o inválido",
                                error = context.ErrorDescription ?? "Unauthorized access"
                            };

                            await context.Response.WriteAsJsonAsync(response);
                        },
                        OnAuthenticationFailed = async context =>
                        {
                            context.NoResult();
                            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                            context.Response.ContentType = "application/json";

                            var response = new
                            {
                                statusCode = 401,
                                message = "Autenticación fallida",
                                error = "Authentication failed" // el detalle de la excepción no se envía al cliente
                            };

                            await context.Response.WriteAsJsonAsync(response);
                        }
                    };
                });
            services.AddAuthorization();
            return keyGenerated;
        }

        /// <summary>Registra la política CORS. Devuelve true si hay orígenes configurados.</summary>
        public static bool AddCorsPolicy(this IServiceCollection services, IConfiguration configuration)
        {
            // Orígenes permitidos desde Cors:AllowedOrigins (en Azure: Cors__AllowedOrigins__0, __1...).
            // Si el frontend se sirve desde la misma API no hace falta ninguno.
            var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
            services.AddCors(options =>
            {
                options.AddPolicy(CorsPolicyName,
                    builder =>
                    {
                        builder.WithOrigins(allowedOrigins)
                               .AllowAnyHeader()
                               .AllowAnyMethod()
                               .AllowCredentials();
                    });
            });
            return allowedOrigins.Length > 0;
        }

        // Devuelve si la app está detrás de un proxy de confianza (hay que llamar a UseForwardedHeaders).
        public static bool AddProxySupport(this IServiceCollection services, IConfiguration configuration)
        {
            // Azure App Service define WEBSITE_SITE_NAME y Container Apps, CONTAINER_APP_NAME.
            // ReverseProxy:Enabled lo fuerza para otro proxy (o lo apaga).
            var behindProxy = configuration.GetValue<bool?>("ReverseProxy:Enabled")
                ?? (!string.IsNullOrEmpty(configuration["WEBSITE_SITE_NAME"]) || !string.IsNullOrEmpty(configuration["CONTAINER_APP_NAME"]));
            if (!behindProxy) return false;

            // Detrás del proxy de Azure la API debe ver la IP real del cliente (para el rate limiting)
            // y saber que la petición llegó por HTTPS. El proxy agrega la IP real al final de
            // X-Forwarded-For y solo se toma ese último valor: lo que invente el cliente se ignora.
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = 1;
#if NET10_0_OR_GREATER
                options.KnownIPNetworks.Clear();
#else
                options.KnownNetworks.Clear();
#endif
                options.KnownProxies.Clear();
            });
            return true;
        }

        public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, IWebHostEnvironment env)
        {
            // Encabezados de seguridad (OWASP) en todas las respuestas, también en los archivos estáticos.
            // La CSP no se aplica en desarrollo porque Swagger UI usa scripts en línea.
            return app.Use(async (context, next) =>
            {
                context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
                context.Response.Headers.Append("X-Frame-Options", "DENY");
                context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");
                context.Response.Headers.Append("Permissions-Policy", "geolocation=(), microphone=(), camera=()");
                if (!env.IsDevelopment())
                {
                    context.Response.Headers.Append("Content-Security-Policy", ContentSecurityPolicy);
                }
                await next();
            });
        }
    }
}
