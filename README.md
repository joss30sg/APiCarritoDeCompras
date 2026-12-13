# 🛒 Carrito de Compras: tienda full-stack con pago idempotente

[![CI](https://github.com/joss30sg/APiCarritoDeCompras/actions/workflows/ci.yml/badge.svg)](https://github.com/joss30sg/APiCarritoDeCompras/actions/workflows/ci.yml)
![Cobertura](https://img.shields.io/badge/cobertura-90%25-brightgreen)
![.NET](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010-512BD4)
![Angular](https://img.shields.io/badge/Angular-21-DD0031)
![Azure](https://img.shields.io/badge/Azure-Container%20Apps-0078D4)
[![Licencia: MIT](https://img.shields.io/badge/licencia-MIT-blue)](./LICENSE)

Tienda en línea con **API en ASP.NET Core** (compatible con .NET 8, 9 y 10) y **frontend en Angular 21**, desplegada en **Azure Container Apps** con CI/CD.

> 🌐 **[Demo en vivo](https://tienda-demo.grayground-6c0fcb6d.eastus.azurecontainerapps.io)**: crea una cuenta y compra con una tarjeta de prueba (no se cobra nada). La primera visita puede tardar unos segundos mientras la app se enciende.
>
> 📊 [Reporte de pruebas y cobertura](./TEST_COVERAGE_REPORT.md) · 🔒 [Reporte de seguridad OWASP](./OWASP_SECURITY_REPORT.md)

![Catálogo de la tienda](docs/screenshots/catalogo.png)

---

## 🎯 Lo más destacado

- **Pago idempotente:** cada compra lleva una `Idempotency-Key`. Si la respuesta no llega y el cliente reintenta, la API devuelve la misma orden **sin cobrar dos veces**. También bloquea el doble clic en "Pagar" y no deja recomprar un producto ya comprado.
- **Tres formas de pago:** tarjeta (el número completo y el CVV **nunca salen del navegador**), Yape / Plin y pago contra entrega. La pasarela está detrás de una interfaz, así que conectar Stripe, Culqi o Mercado Pago no cambia el caso de uso.
- **Stock real:** 24 productos con búsqueda, filtros y orden. Lo que no tiene stock no se puede agregar ni pagar.
- **Seguimiento del pedido:** línea de tiempo Confirmado → Preparando → En camino → Entregado, calculada por la API y actualizada sola en pantalla.
- **Seguridad (OWASP Top 10):** JWT, BCrypt, login sin enumeración de usuarios, rate limiting por IP real, CSP y encabezados de seguridad, errores sin detalles internos y sin IDOR.
- **Calidad:** 202 pruebas de backend (90% de cobertura) en tres versiones de .NET, 53 pruebas de frontend y 13 pruebas end-to-end contra la imagen Docker de producción.
- **CI/CD:** cada push a `main` que pasa todas las pruebas se despliega solo en Azure, con OIDC y sin contraseñas guardadas en GitHub.

| Pago | Seguimiento del pedido | Celular |
|---|---|---|
| ![Carrito y pago con tarjetas de prueba](docs/screenshots/pago.png) | ![Línea de tiempo del pedido](docs/screenshots/seguimiento.png) | ![Vista en celular](docs/screenshots/celular.png) |

---

## 🧱 Tecnologías

| Capa | Tecnologías |
|---|---|
| **Backend** | ASP.NET Core (.NET 8, 9 y 10), C#, Clean Architecture, CQRS con MediatR, JWT, BCrypt |
| **Frontend** | Angular 21 con componentes standalone y sin zone.js (zoneless), TypeScript, RxJS, SCSS |
| **Datos** | Repositorios en memoria detrás de interfaces (se pueden reemplazar por una base de datos sin tocar los casos de uso) |
| **Pruebas** | xUnit, Moq, FluentAssertions, Coverlet · Vitest · Playwright |
| **Infraestructura** | Docker (una sola imagen con API y frontend), Azure Container Apps, GitHub Container Registry (imagen pública), GitHub Actions con OIDC |

```
APiCarritoDeCompras/
├── ShoppingCartApi/          # API REST: Domain, Application (casos de uso), Infrastructure, Presentation
├── Frontend/ShoppingCartUI/  # Angular 21 (src/) y pruebas end-to-end con Playwright (e2e/)
├── Test/                     # Pruebas del backend (xUnit)
├── docs/screenshots/         # Capturas del README
└── .github/workflows/ci.yml  # Pruebas y despliegue automático en Azure
```

---

## ⚡ Inicio rápido

**Requisitos:** .NET SDK 10 y Node.js 22 o 24.

```bash
# Terminal 1: API (también funciona con --framework net8.0 o net9.0)
cd ShoppingCartApi
dotnet run --framework net10.0        # http://localhost:5276

# Terminal 2: frontend
cd Frontend/ShoppingCartUI
npm install
npm start                             # http://localhost:4200
```

Abre http://localhost:4200 y **crea una cuenta** desde "Crear una nueva cuenta". La documentación de la API está en http://localhost:5276/swagger.

### Probar la API desde Swagger (sin contraseñas)

1. Abre **`GET /api/v1/auth/demo-token`** → **Try it out** → **Execute** y copia el valor de `token`.
2. Pulsa **Authorize**, pégalo en **Bearer** y confirma.
3. Abre **`POST /api/v1/orders`**, pon un UUID en **Idempotency-Key** y este body:

   ```json
   { "items": [ { "productId": 1, "quantity": 1 } ],
     "payment": { "method": "card", "cardBrand": "visa", "cardLast4": "4242" } }
   ```

   Responde **201**. Ejecútalo otra vez con la misma clave: responde **200** con la misma orden y el header `Idempotent-Replayed: true`, sin crear otra. Con otra clave, el producto 1 ya no se puede comprar: **409**. La misma clave con otro pedido responde **422**.

> El token es del usuario de prueba `testuser` y dura 15 minutos. Este endpoint solo existe en desarrollo; en producción responde 404.

### Usuarios iniciales

El repositorio **no guarda contraseñas ni claves**. Al arrancar, la API crea los usuarios `admin` y `testuser`: si defines `Seed:AdminPassword` y `Seed:TestUserPassword` usa esas contraseñas; si no, genera unas aleatorias y en desarrollo las muestra una vez en la consola. Para fijarlas en local, usa *user-secrets* (quedan fuera del repositorio):

```bash
cd ShoppingCartApi
dotnet user-secrets set "Seed:TestUserPassword" "<tu-contraseña>"
dotnet user-secrets set "Jwt:Key" "<clave-de-al-menos-32-caracteres>"
```

---

## 💳 Formas de pago (modo demo)

- **El número completo y el CVV nunca salen del navegador.** El formulario valida la tarjeta (Luhn, marca, vencimiento y CVV) y a la API solo le envía la marca y los últimos 4 dígitos. Así la aplicación no maneja datos de tarjeta y queda fuera del alcance de PCI DSS.
- **La demo es pública y solo acepta tarjetas de prueba.** Cualquier otro número, aunque sea válido, se rechaza en el formulario y en la API (400). Toda la tienda muestra el aviso "Tienda de demostración", y el stock vuelve a su valor inicial cada hora para que la demo siempre esté completa.
- El pago contra entrega deja la orden "pendiente de pago" hasta que se entrega.

| Número | Resultado |
|---|---|
| `4242 4242 4242 4242` | Aprobada (Visa) |
| `5555 5555 5555 4444` | Aprobada (Mastercard) |
| `3782 822463 10005` | Aprobada (American Express) |
| `4000 0000 0000 0002` | Rechazada: la API responde 402 y no crea la orden |

Cualquier fecha futura y cualquier CVV (3 dígitos; 4 en American Express).

---

## 🧪 Pruebas

```bash
# Backend (elige net8.0, net9.0 o net10.0), con cobertura
dotnet test Test/ShoppingCartApi.Tests.csproj -f net10.0 --collect "XPlat Code Coverage"

# Frontend (Vitest)
cd Frontend/ShoppingCartUI && npx ng test --watch=false

# End-to-end (Playwright), con la imagen Docker corriendo en el puerto 8080
cd Frontend/ShoppingCartUI && npx playwright install chromium && npx playwright test
```

Las pruebas end-to-end recorren la app real: registro e inicio de sesión (también con datos incorrectos), producto agotado, límite de stock, búsqueda, compra completa, doble clic en "Pagar", tarjeta rechazada, incompleta o que no es de prueba, Yape, pago contra entrega y seguimiento del pedido hasta "Entregado". El detalle está en el [reporte de pruebas](./TEST_COVERAGE_REPORT.md).

---

## 🐳 Docker y Azure

Una sola imagen contiene la API y el frontend: la API sirve Angular en el mismo dominio, así que no hace falta CORS.

```bash
docker build -f ShoppingCartApi/Dockerfile -t shoppingcart .
docker run -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Production -e Jwt__Key="<clave de 32+ caracteres>" shoppingcart
```

Abre http://localhost:8080. Variables de configuración:

| Variable | Para qué |
|---|---|
| `Jwt__Key` | Obligatoria en producción; sin ella la API no arranca. En Azure se guarda como secreto |
| `Seed__AdminPassword`, `Seed__TestUserPassword` | Contraseñas de los usuarios iniciales |
| `Cors__AllowedOrigins__0` | Solo si el frontend se publica en otro dominio |
| `OrderTracking__StepSeconds` | Duración de cada etapa del envío en la demo (por defecto 120) |
| `Demo__StockResetMinutes` | Cada cuánto vuelve el stock a su valor inicial (por defecto 60; 0 lo desactiva) |
| `ReverseProxy__Enabled` | No hace falta en Azure: App Service y Container Apps se detectan solos. Úsala solo con otro proxy |

El límite de peticiones (5 logins, 3 registros y 100 llamadas a la API por minuto y por IP) usa la IP real que entrega el proxy de Azure; una `X-Forwarded-For` inventada por el cliente no lo salta.

**Despliegue automático:** cada push a `main` que pasa el backend, el frontend y las E2E se despliega solo. El job `Desplegar en Azure` del CI:
1. compila la imagen y la publica en GitHub Container Registry (pública y gratuita);
2. actualiza la Container App;
3. comprueba que `/health` responda.

Inicia sesión con OIDC (identidad federada): GitHub no guarda ninguna contraseña de Azure, y la identidad solo tiene permisos sobre el grupo de recursos de la demo.

Los datos se guardan en memoria: la app usa **una sola instancia** y los datos se borran al reiniciar.

---

## 🐛 Problemas comunes

- **"Puerto 5276 ya está en uso":** cierra la API anterior o usa otro puerto con `dotnet run --framework net10.0 --urls "http://localhost:5300"`.
- **El frontend no conecta con la API:** comprueba que la API responda en http://localhost:5276/swagger.
- **`npm start` falla:** ejecuta `npm install` dentro de `Frontend/ShoppingCartUI`.

---

## 📄 Licencia

[MIT](./LICENSE)

## 👤 Autor

**Joseph Sagastegui**: [GitHub](https://github.com/joss30sg)
