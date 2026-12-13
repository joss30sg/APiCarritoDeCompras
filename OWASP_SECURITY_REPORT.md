# 🔒 Reporte de seguridad OWASP Top 10 (2021)

**Fecha:** 22 de diciembre de 2026
**Aplicación:** Carrito de compras: API ASP.NET Core (.NET 8, 9 y 10) + Angular 21, en una sola imagen Docker
**Alcance:** API, frontend, imagen Docker, pipeline de CI y configuración para Azure (App Service o Container Apps)
**Método:** revisión del código, pruebas automatizadas y ataques manuales contra la imagen de producción (`ASPNETCORE_ENVIRONMENT=Production`)

---

## Resumen

| # | Categoría OWASP | Estado |
|---|---|---|
| A01 | Broken Access Control | ✅ Mitigado |
| A02 | Cryptographic Failures | ✅ Mitigado |
| A03 | Injection | ✅ Mitigado |
| A04 | Insecure Design | ✅ Mitigado |
| A05 | Security Misconfiguration | ✅ Mitigado |
| A06 | Vulnerable and Outdated Components | ✅ 0 vulnerabilidades conocidas |
| A07 | Identification and Authentication Failures | ✅ Mitigado (con riesgos residuales menores) |
| A08 | Software and Data Integrity Failures | ✅ Mitigado |
| A09 | Security Logging and Monitoring Failures | ⚠️ Básico: falta monitoreo centralizado |
| A10 | Server-Side Request Forgery | ✅ No aplica |

**Corregido en esta revisión:**

| Hallazgo | Severidad | Estado |
|---|---|---|
| El límite de intentos de login se saltaba inventando `X-Forwarded-For` | Alta | ✅ Corregido |
| Memoria del rate limiter sin límite (una entrada por IP y ruta, nunca se borraba) | Media | ✅ Corregido |
| El login revelaba qué usuarios existen (401 frente a 400, con mensajes distintos) | Media | ✅ Corregido |
| 5 vulnerabilidades altas y 1 baja en dependencias de compilación de npm | Baja (solo al compilar) | ✅ Corregido |

---

## A01 · Broken Access Control

- Todos los endpoints de carrito y órdenes exigen JWT (`[Authorize]`); solo el catálogo (`GET /api/v1/products`) es público.
- **Sin IDOR:** el carrito y las órdenes se buscan con el usuario del token, nunca con un id enviado por el cliente. Un usuario no puede leer ni modificar el carrito ni las órdenes de otro.
- El precio lo calcula el servidor: el cliente solo envía `productId` y `quantity`.
- CORS desactivado por defecto: la API sirve Angular en el mismo dominio. Solo se habilita con orígenes explícitos (`Cors__AllowedOrigins__0`).

## A02 · Cryptographic Failures

- Contraseñas con **BCrypt** (sal por usuario).
- JWT firmado con HMAC; se validan emisor, audiencia, firma y vigencia. El token de acceso dura **15 minutos**.
- **En producción la API no arranca sin `Jwt__Key`**: nunca usa una clave por defecto ni versionada.
- **Datos de tarjeta:** el número completo y el CVV **nunca salen del navegador**. Al servidor solo llegan la marca y los últimos 4 dígitos.
- **Demo pública sin tarjetas reales:** solo se aceptan las 4 tarjetas de prueba publicadas. Un número válido que no sea de prueba se rechaza en el formulario y en la API (400), y toda la tienda muestra el aviso "Tienda de demostración: no se realizan cobros reales". Así nadie ingresa una tarjeta real por error, y el sitio no se presenta como una tienda que cobra.
- HTTPS: HSTS fuera de desarrollo y redirección a HTTPS. Detrás del proxy de Azure, la API reconoce que la petición llegó por HTTPS (`X-Forwarded-Proto`).

## A03 · Injection

- Sin SQL ni consultas dinámicas: los datos viven en repositorios en memoria. Con una base de datos se usarían consultas parametrizadas (EF Core).
- Entradas validadas con DataAnnotations y en los casos de uso: cantidades, ids, forma de pago, marca de tarjeta y longitud de la `Idempotency-Key`.
- Angular escapa por defecto lo que muestra; no se usa `innerHTML` con datos del usuario.
- **CSP estricta** en producción: `script-src 'self'`, `object-src 'none'`, `frame-ancestors 'none'` e imágenes solo propias y de `images.unsplash.com`.

## A04 · Insecure Design

- **Stock de la demo que se repone solo** cada hora (`Demo__StockResetMinutes`): ningún visitante puede dejar el catálogo agotado para los demás.
- **Pago idempotente:** cada compra lleva una `Idempotency-Key`. Un reintento con la misma clave devuelve la orden original sin cobrar de nuevo; la misma clave con otro pedido responde 422.
- **Un pago a la vez** por proceso (`IPaymentLock` inyectado): dos clics simultáneos no crean dos órdenes. Está cubierto por la prueba E2E "dos clics seguidos".
- No se puede recomprar un producto ya comprado (409) ni comprar sin stock.
- **Rate limiting por IP:** 5 logins, 3 registros y 100 llamadas a la API por minuto. Ver el detalle en [Hallazgos corregidos](#hallazgos-corregidos-en-esta-revisión).

## A05 · Security Misconfiguration

- **Encabezados en todas las respuestas:** `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy` y `Permissions-Policy`. Además se oculta el encabezado `Server`.
- **Swagger solo en desarrollo**; en producción no se expone.
- **Errores 500 sin detalles internos:** el middleware responde un mensaje genérico y registra el detalle solo en el log.
- La imagen Docker corre como **usuario sin privilegios** (`$APP_UID`) y expone únicamente el puerto 8080 y `/health`.
- `appsettings.Production.json` no contiene secretos: `Jwt:Key` está vacío y se inyecta como variable de entorno (en Azure, como secreto o desde Key Vault).
- Las contraseñas de los usuarios iniciales no se escriben en los logs de producción.

## A06 · Vulnerable and Outdated Components

| Verificación | Resultado (22 dic 2026) |
|---|---|
| `dotnet list package --vulnerable --include-transitive` | 0 paquetes vulnerables |
| `npm audit` (incluye dependencias de desarrollo) | 0 vulnerabilidades |
| Build de .NET | Falla si aparece un paquete vulnerable (NuGetAudit, NU1901 a NU1904 como error) |

- Paquetes de ASP.NET Core alineados con cada framework (8.0.34, 9.0.23 y 10.0.16).
- **Corregido en esta revisión:** `npm audit` reportaba 5 vulnerabilidades altas (`domutils`, a través de `beasties` en el build de Angular) y 1 baja (`hono`, en la CLI de Angular). Ninguna llegaba a la imagen de producción, que solo contiene el resultado compilado. Se resolvieron con `overrides` en `package.json` (`beasties@0.5.7`, `hono@4.13.28`), sin cambiar de versión mayor de Angular.

## A07 · Identification and Authentication Failures

- **Bloqueo de cuenta:** 5 intentos fallidos bloquean la cuenta 15 minutos.
- **Rate limiting en login y registro**, por IP real.
- **Corregido en esta revisión: el login ya no revela si un usuario existe.** Antes, un usuario inexistente recibía `401 "Invalid credentials"` y uno existente con contraseña incorrecta `400 "Invalid username or password"`. Ahora ambos casos reciben **la misma respuesta**, `401 "Invalid credentials"`. Para que tampoco se note por el tiempo de respuesta, con un usuario inexistente igual se verifica la contraseña contra un hash BCrypt:

  ```text
  Antes   inexistente: 401 "Invalid credentials"            existente: 400 "Invalid username or password"
  Ahora   inexistente: 401 "Invalid credentials"  ~0,24 s   existente: 401 "Invalid credentials"  ~0,24 s
  ```

**Riesgos residuales:**

| Riesgo | Impacto | Recomendación |
|---|---|---|
| El mensaje de cuenta bloqueada confirma que el usuario existe, tras 5 intentos | Bajo: el rate limiting permite solo 5 intentos por minuto por IP | Responder el mismo 401 genérico también durante el bloqueo |
| La contraseña mínima es de 6 caracteres | Medio | Subir a 8 o más y revisar contra listas de contraseñas filtradas (NIST SP 800-63B) |
| El token se guarda en `localStorage` | Mitigado por la CSP estricta, que bloquea scripts externos o en línea | Cookie `HttpOnly` + `SameSite` si la app crece |
| Se emite un refresh token, pero no hay endpoint para renovarlo ni revocarlo | Bajo: la sesión dura 15 minutos y luego se vuelve a iniciar | Endpoint de refresh con rotación y revocación |

## A08 · Software and Data Integrity Failures

- **CI en cada push:** compila y prueba en .NET 8, 9 y 10 (mínimo 70% de cobertura), prueba el frontend y corre las E2E contra la imagen Docker.
- Instalaciones reproducibles: `npm ci` con `package-lock.json` versionado y `dotnet restore` con versiones fijas.
- Imágenes base oficiales de Microsoft y Node.
- **Recomendación:** fijar las GitHub Actions por SHA en lugar de por etiqueta (`@v4`).

## A09 · Security Logging and Monitoring Failures ⚠️

- Los errores 500 se registran con `ILogger`; el cliente nunca ve el detalle.
- `/health` permite que Azure detecte una instancia caída y la reinicie.
- **Falta:** registro centralizado y alertas. Para producción real se recomienda **Application Insights** o Log Analytics, con alertas por picos de 401, 429 y 500.

## A10 · Server-Side Request Forgery

- No aplica: el servidor no hace peticiones a URLs que envíe el usuario. Las imágenes del catálogo las carga el navegador, y la CSP las restringe a `images.unsplash.com`.

---

## Hallazgos corregidos en esta revisión

### 1. Rate limiting que se podía saltar · Alta

**Problema:** el middleware leía `X-Forwarded-For` directamente. Cualquiera podía inventar esa cabecera y reiniciar su contador; además, el contador era por ruta exacta, así que cambiar mayúsculas o agregar una barra final también lo reiniciaba.

**Corrección:**
- Se usa solo la IP que resuelve `UseForwardedHeaders`.
- Esa cabecera se acepta únicamente detrás del proxy de Azure: App Service y Container Apps se detectan solos, y `ReverseProxy__Enabled` cubre otro proxy. De `X-Forwarded-For` solo se toma el último valor, el que agrega el proxy.
- El contador es por grupo (login, registro, resto de la API) y no por ruta.

**Prueba contra la imagen de producción** (7 logins seguidos):

```text
Antes, inventando la IP en cada intento:        400 400 400 400 400 400 400   ← nunca bloqueaba
Ahora, sin proxy, inventando la IP:             400 400 400 400 400 429 429
Ahora, Azure simulado (IP inventada + real):    400 400 400 400 400 429 429
```

### 2. Memoria del rate limiter sin límite · Media

**Problema:** se guardaba una entrada por cada combinación de IP y ruta, y nunca se borraba. Enviando rutas al azar se podía llenar la memoria y tumbar la app.

**Corrección:**
- Hay un máximo de 3 contadores por IP.
- Los contadores vencidos se borran una vez por ventana.
- Los archivos estáticos y `/health` no se cuentan.

### 3. Enumeración de usuarios en el login · Media

Ver [A07](#a07--identification-and-authentication-failures).

### 4. Dependencias de compilación vulnerables · Baja

Ver [A06](#a06--vulnerable-and-outdated-components).

Las cuatro correcciones tienen pruebas automatizadas: `RateLimitingMiddlewareTests`, `ProxySupportTests`, `AuthenticationServiceTests` y `ExceptionHandlingMiddlewareTests`.

---

## Recomendaciones para producción real

| Prioridad | Acción |
|---|---|
| Alta | Guardar `Jwt__Key` en Azure Key Vault o como secreto de Container Apps; nunca en el repositorio |
| Alta | Pasarela de pago real (Stripe, Culqi, Mercado Pago) con tokenización: la tarjeta va directo a la pasarela, como ya ocurre con el número y el CVV |
| Media | Base de datos persistente y, con varias instancias, rate limiting y candado de pagos distribuidos (Redis) |
| Media | Application Insights con alertas de 401, 429 y 500 |
| Media | Contraseña mínima de 8 caracteres y bloqueo con respuesta genérica |
| Baja | Refresh token con rotación, y token en cookie `HttpOnly` |
| Baja | GitHub Actions fijadas por SHA; escaneo con OWASP ZAP en el CI |

---

## Cómo verificarlo

```bash
# Dependencias
dotnet list ShoppingCartApi/ShoppingCartApi.csproj package --vulnerable --include-transitive
cd Frontend/ShoppingCartUI && npm audit

# Encabezados de seguridad (con la imagen corriendo en el puerto 8080)
curl -sI http://localhost:8080/ | grep -iE "content-security|x-frame|x-content-type|referrer|permissions"

# Rate limiting: al sexto intento responde 429, aunque se invente X-Forwarded-For
for i in $(seq 1 7); do
  curl -s -o /dev/null -w "%{http_code} " -X POST http://localhost:8080/api/v1/auth/login \
    -H "Content-Type: application/json" -H "X-Forwarded-For: 10.0.0.$i" -d '{"username":"admin","password":"x"}'
done
```
