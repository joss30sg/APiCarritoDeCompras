using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi.Models;

using System;
using System.IO;
using System.Linq;

namespace ShoppingCartApi.Extensions
{
    // Documentación OpenAPI / Swagger UI (solo se publica en desarrollo, ver Startup.Configure)
    public static class SwaggerExtensions
    {
        public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services)
        {
            services.AddEndpointsApiExplorer(); // Required for Swagger/OpenAPI
            services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo
                {
                    Title = "Shopping Cart API",
                    Version = "v1.0.0",
                    Description = @"
# API RESTful Profesional para Carrito de Compras

## Descripción General
Esta API proporciona funcionalidades completas para:
- **Autenticación**: Registro e inicio de sesión con JWT Bearer tokens
- **Carrito de Compras**: CRUD completo de productos con atributos personalizados
- **Seguridad**: Protección contra ataques, validación de tokens, bloqueo por intentos fallidos
- **Respuestas Estandardizadas**: Estructura uniforme en todas las respuestas

## Características Principales
✅ Autenticación con JWT (7 días de validez)
✅ Protección contra fuerza bruta (bloqueo 15 min / 5 intentos)
✅ Carrito de compras con productos y atributos
✅ Validación de datos en request/response
✅ Errores detallados y mensajes claros
✅ Endpoints ordenados por versión (v1)
✅ Documentación exhaustiva con ejemplos

## Status Codes Utilizados
- **200 OK**: Operación exitosa con datos
- **201 Created**: Recurso creado exitosamente
- **204 No Content**: Operación exitosa sin contenido
- **400 Bad Request**: Errores de validación o datos inválidos
- **401 Unauthorized**: Autenticación requerida o falló
- **403 Forbidden**: Acceso denegado (ej: cuenta bloqueada)
- **500 Internal Server Error**: Error inesperado
",
                    Contact = new OpenApiContact
                    {
                        Name = "Equipo de Desarrollo",
                        Email = "support@shoppingcart.com",
                        Url = new Uri("https://github.com/ShoppingCartAPI")
                    },
                    License = new OpenApiLicense
                    {
                        Name = "MIT License",
                        Url = new Uri("https://opensource.org/licenses/MIT")
                    }
                });

                // Definir esquema de seguridad Bearer para JWT
                c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Description = @"Autenticación JWT usando Bearer token. 
Incluya el token en el header Authorization:
Example: 'Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...'

OBTENER TOKEN:
1. POST /api/v1/auth/register - Registrar nuevo usuario
2. POST /api/v1/auth/login - Login usuario existente
3. Guardar token en Authorization header para futuras requests",
                    Name = "Authorization",
                    In = ParameterLocation.Header,
                    Type = SecuritySchemeType.ApiKey,
                    Scheme = "Bearer",
                    BearerFormat = "JWT"
                });

                // Requerir Bearer scheme en endpoints autenticados
                c.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    },
                    Array.Empty<string>()
                }
                });

                // Agrupar endpoints por tags (Auth, Cart, etc.)
                c.TagActionsBy(api =>
                {
                    if (api?.ActionDescriptor is ControllerActionDescriptor controllerAction)
                    {
                        return new[] { controllerAction.ControllerName };
                    }
                    return new[] { "Undefined" };
                });

                // Incluir comentarios XML para mejorar documentación
                var xmlFile = $"{typeof(Program).Assembly.GetName().Name}.xml";
                var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
                if (File.Exists(xmlPath))
                {
                    c.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
                }

                // Configurar para que Swagger UI muestre los comentarios de resoluciones
                c.ResolveConflictingActions(apiDescriptions => apiDescriptions.First());

                // Ordenar endpoints por nombre de controlador
                c.OrderActionsBy(e => e.RelativePath);
            });
            return services;
        }

        public static IApplicationBuilder UseSwaggerDocumentation(this IApplicationBuilder app)
        {
            app.UseSwagger();

            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "Shopping Cart API v1.0.0");
                c.RoutePrefix = "swagger"; // Swagger en /swagger
                c.DocumentTitle = "Shopping Cart API - Documentación Profesional";
                c.DefaultModelsExpandDepth(1);
                c.DefaultModelExpandDepth(1);
                c.EnableFilter();
                c.DisplayRequestDuration();
                c.EnableDeepLinking();
            });
            return app;
        }
    }
}
