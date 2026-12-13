using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

using System.IO;

namespace ShoppingCartApi.Extensions
{
    public static class SpaExtensions
    {
        public static IEndpointRouteBuilder MapSpaFallback(this IEndpointRouteBuilder endpoints, IWebHostEnvironment env)
        {
            // El build de Angular se copia a wwwroot (lo hace el Dockerfile). En desarrollo no existe
            // y el frontend corre aparte con ng serve.
            var spaIndex = Path.Combine(env.WebRootPath ?? string.Empty, "index.html");

            // Las rutas que no son de la API las resuelve Angular
            endpoints.MapFallback(async context =>
            {
                if (!context.Request.Path.StartsWithSegments("/api") &&
                    !context.Request.Path.StartsWithSegments("/swagger") &&
                    File.Exists(spaIndex))
                {
                    context.Response.ContentType = "text/html";
                    await context.Response.SendFileAsync(spaIndex);
                }
                else
                {
                    // Rutas de API o Swagger inexistentes: 404 en lugar de 200 vacío
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                }
            });
            return endpoints;
        }
    }
}
