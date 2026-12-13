# 📊 Reporte de pruebas y cobertura

**Fecha:** 22 de diciembre de 2026
**Proyecto:** Carrito de compras: API ASP.NET Core (.NET 8, 9 y 10) + Angular 21
**Herramientas:** xUnit, Moq, FluentAssertions y Coverlet (backend) · Vitest (frontend) · Playwright (E2E)

---

## Resumen

| Suite | Pruebas | Resultado |
|---|---|---|
| Backend (xUnit), en .NET 8, 9 y 10 | 202 por framework | ✅ 202/202 en los tres |
| Frontend unitarias (Vitest) | 53 | ✅ 53/53 |
| End-to-end (Playwright sobre la imagen Docker de producción) | 13 | ✅ 13/13 |

| Cobertura del backend (Coverlet) | Valor | Mínimo exigido en el CI |
|---|---|---|
| **Líneas** | **90,2%** (1549 de 1718) | 70% |
| **Ramas** | **83,7%** (328 de 392) | — |

La cobertura es la misma en .NET 8, 9 y 10. El CI falla si la cobertura de líneas baja del 70% en cualquiera de los tres frameworks, y publica el reporte de Coverlet como artefacto de cada ejecución.

---

## Cobertura por capa (backend)

| Capa | Líneas | Cubiertas | Cobertura |
|---|---|---|---|
| Infrastructure (repositorios, pasarela de pago demo, candado de pagos, reposición de stock) | 212 | 204 | 96,2% |
| Domain (entidades, seguimiento del pedido, excepciones) | 249 | 234 | 94,0% |
| Middleware (errores y rate limiting) | 116 | 109 | 94,0% |
| Extensions (configuración: JWT, CORS, proxy, Swagger, SPA) | 289 | 263 | 91,0% |
| Program.cs | 61 | 55 | 90,2% |
| Presentation (controladores y modelos) | 396 | 343 | 86,6% |
| Application (casos de uso y autenticación) | 395 | 341 | 86,3% |

**Lo que queda por debajo del 80%:** `AuthenticationService` (ramas de tokens de refresco que hoy no expone ningún endpoint), `ApiResponse` (constructores y sobrecargas no usados) y `SpaExtensions` (rutas de archivos que solo existen dentro de la imagen Docker).

---

## Pruebas del backend por archivo

Cada `[Theory]` ejecuta varios casos; la columna cuenta los casos ejecutados.

| Archivo | Casos | Qué cubre |
|---|---|---|
| `OrdersTests.cs` | 50 | Pago idempotente (misma clave no cobra dos veces; clave reutilizada con otro pedido → 422), compras duplicadas (409), stock, tarjeta rechazada (402), formas de pago y controlador de órdenes |
| `AddProductToCartCommandHandlerTests.cs` | 23 | Agregar al carrito: validaciones, stock y atributos |
| `RateLimitingMiddlewareTests.cs` | 19 | Límite por IP real, `X-Forwarded-For` inventada que no reinicia el límite, misma cuenta aunque cambie la URL, limpieza de contadores vencidos, archivos estáticos sin límite y detección del proxy de Azure |
| `AuthenticationServiceTests.cs` | 16 | Registro, login, BCrypt, bloqueo tras 5 intentos y **mismo error para usuario inexistente o contraseña incorrecta** |
| `DemoStoreTests.cs` | 13 | Demo pública: solo tarjetas de prueba (una real no crea la orden ni toca el stock) y stock que se repone solo |
| `ShoppingCartControllerTests.cs` | 12 | Carrito tomado del token (sin IDOR) y respuestas del controlador |
| `DomainTests.cs` | 11 | Entidades y especificaciones |
| `InfrastructureTests.cs` | 11 | Repositorios en memoria |
| `OrderTrackingTests.cs` | 11 | Etapas del envío según el tiempo, reloj inyectado y pago contra entrega que pasa a pagado al entregarse |
| `StartupTests.cs` | 10 | Pipeline completo con `WebApplicationFactory`: encabezados de seguridad, CSP, CORS también en el 429, catálogo público |
| `AuthControllerTests.cs` | 9 | Endpoints de registro y login |
| `ApplicationTests.cs` | 8 | Casos de uso del carrito |
| `ExceptionHandlingMiddlewareTests.cs` | 7 | Cada excepción a su código HTTP (400, 401, 402, 404, 409, 422) y 500 sin detalles internos |
| `ProgramTests.cs` | 2 | Arranque, registro de servicios y configuración de JWT |
| **Total** | **202** | |

---

## Pruebas del frontend

| Archivo | Pruebas | Qué cubre |
|---|---|---|
| `auth.service.spec.ts` | 15 | Login, registro, token y sesión |
| `order.service.spec.ts` | 13 | Pago con `Idempotency-Key`, reintento con la misma clave, doble clic, errores 401/402/409/500 y seguimiento del pedido |
| `card.utils.spec.ts` | 8 | Validación de tarjeta (Luhn, marca, fecha y CVV) y solo tarjetas de prueba |
| `cart.service.spec.ts` | 5 | Carrito persistente sincronizado con el catálogo |
| `auth.interceptor.spec.ts` | 3 | Token en cada llamada y cierre de sesión ante un 401 |
| `app.spec.ts` | 2 | Arranque de la aplicación |
| `auth-errors.spec.ts` | 5 | Mensajes de login y registro (mismo texto para usuario inexistente o contraseña incorrecta, bloqueo, límite de intentos, usuario repetido) y validación de contraseñas iguales |
| `tracking.utils.spec.ts` | 2 | Fechas "hoy / mañana" y resumen del envío |
| **Total** | **53** | |

## Pruebas end-to-end (Playwright)

Corren contra la **misma imagen Docker que se despliega**, en modo producción:

1. Inicia sesión desde el formulario y ve el catálogo
2. Un login incorrecto muestra el mismo mensaje exista o no el usuario
3. Un producto sin stock no se puede agregar al carrito
4. El modal no acepta más unidades que el stock
5. La búsqueda ignora tildes
6. Compra completa: carrito persistente, pago, descuento de stock e historial
7. Dos clics seguidos en "Pagar" crean una sola orden
8. Una tarjeta rechazada no crea la orden ni cambia el stock
9. No deja pagar con una tarjeta incompleta
10. Yape / Plin y pago contra entrega
11. El pedido muestra su seguimiento y avanza solo hasta "Entregado"
12. Crea una cuenta desde el formulario, con validación en cada campo
13. La demo solo acepta tarjetas de prueba (formulario y API) y lo avisa en toda la tienda

---

## Cómo reproducirlo

```bash
# Backend: pruebas y cobertura (elige net8.0, net9.0 o net10.0)
dotnet test ShoppingCartApiSolution.sln -f net10.0 --collect:"XPlat Code Coverage"

# Frontend: pruebas unitarias
cd Frontend/ShoppingCartUI && npx ng test --watch=false

# E2E: levantar la imagen y ejecutar Playwright
docker build -f ShoppingCartApi/Dockerfile -t shoppingcart .
docker run -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Production -e Jwt__Key="<clave de 32+ caracteres>" \
  -e RateLimit__LoginAttempts=100 -e RateLimit__RegisterAttempts=100 -e OrderTracking__StepSeconds=5 shoppingcart
cd Frontend/ShoppingCartUI && npx playwright test
```

Para ver el reporte HTML de cobertura: `reportgenerator -reports:**/coverage.cobertura.xml -targetdir:coverage-report`.
