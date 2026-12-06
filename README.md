# 🛒 Carrito de Compras - Shopping Cart

Aplicación full-stack de carrito de compras desarrollada con **ASP.NET Core 9** (Backend) y **Angular 21** o **React 18+** (Frontend).

> 👨‍💼 **Este es uno de mis proyectos destacados.** [Ver mi portafolio completo →](./PORTFOLIO.md)

---

## ⚡ INICIO RÁPIDO (5 minutos)

### 🔧 Requisitos Previos
- **.NET SDK 9.0** o superior
- **Node.js 20+** y npm
- **Visual Studio Code** (recomendado)

### 📝 Paso 1: Abre 2 Terminales
1. Presiona `Ctrl + Backtick (`)` dos veces en VS Code
2. O ve a **Terminal → Nueva Terminal**

### 🖥️ Paso 2: Inicia el Backend (Terminal 1)
```bash
cd ShoppingCartApi
dotnet run
```
Espera a ver:
```
Now listening on: http://localhost:5276
```

### 🌐 Paso 3: Inicia el Frontend (Terminal 2)
```bash
cd Frontend/ShoppingCartUI
npm start
```
Espera a ver:
```
Application bundle generation complete
```

### 🌍 Paso 4: Abre tu navegador
- **Frontend:** http://localhost:4200
- **API:** http://localhost:5276/swagger

---

## ⚡ PROBAR LA API EN 2 MINUTOS (sin contraseñas)

Con la API corriendo en local (`dotnet run` en `ShoppingCartApi`), abre **http://localhost:5276/swagger** y:

1. Abre **`GET /api/v1/auth/demo-token`** → **Try it out** → **Execute**.
2. Copia el valor de **`token`** de la respuesta (sin comillas).
3. Pulsa **Authorize**, pégalo en **Bearer** y confirma.
4. Prueba el carrito, por ejemplo **`GET /api/v1/shopping-cart`** → **Try it out** → **Execute**.

> El token es del usuario de prueba `testuser` y dura 15 minutos. Este endpoint solo existe en desarrollo; en producción responde 404.

---

## 👤 CREDENCIALES DE PRUEBA

El repositorio **no guarda contraseñas ni claves**. Al arrancar, la API crea los usuarios `admin` y `testuser`:

- Si defines `Seed:AdminPassword` y `Seed:TestUserPassword`, usa esas contraseñas.
- Si no, genera contraseñas aleatorias y las muestra **una vez** en la consola de la API.

Para fijar tus propios valores en desarrollo, usa *user-secrets* (se guardan fuera del repositorio):

```bash
cd ShoppingCartApi
dotnet user-secrets set "Seed:TestUserPassword" "<tu-contraseña>"
dotnet user-secrets set "Seed:AdminPassword" "<tu-contraseña-admin>"
dotnet user-secrets set "Jwt:Key" "<clave-de-al-menos-32-caracteres>"
```

Si no defines `Jwt:Key`, se genera una clave temporal en cada arranque (los tokens dejan de valer al reiniciar). También puedes registrarte con un usuario nuevo desde la pantalla de registro.

| Campo | Valor |
|-------|-------|
| **Usuario** | `testuser` |
| **Contraseña** | La de `Seed:TestUserPassword` (o la generada en la consola) |

---

## 📁 ESTRUCTURA DEL PROYECTO

```
Carrito de compras/
├── ShoppingCartApi/                  # API REST (ASP.NET Core 9)
├── Frontend/ShoppingCartUI/          # UI (Angular 21)
├── Test/                             # Pruebas unitarias
└── README.md                         # Este archivo
```

---

## 🔄 Opciones de Frontend

Este proyecto está disponible con dos opciones de frontend:

### 1. **Angular 21** (Actual)
- Framework completo y robusto
- Excelente para aplicaciones empresariales grandes
- TypeScript built-in
- Curva de aprendizaje más pronunciada

### 2. **React 18+** (Alternativa)
- Librería flexible y ligera
- Gran comunidad y muchas librerías disponibles
- Ideal para aplicaciones escalables
- Curva de aprendizaje más suave
- [Ver más comparativa →](./PORTFOLIO.md#-variantes-del-proyecto)

---

## 🎯 CARACTERÍSTICAS PRINCIPALES

✅ **Autenticación JWT** - Login/Registro seguro  
✅ **Listado de Productos** - 6 productos con imágenes reales  
✅ **Carrito de Compras** - Agregar/editar/eliminar productos  
✅ **Historial de Órdenes** - Verifica tus compras anteriores  
✅ **API REST** - Documentación interactiva en Swagger  
✅ **Diseño Responsivo** - Compatible con móviles  
✅ **Testing** - Pruebas unitarias incluidas  

---

## 📸 PRIMEROS PASOS

### 1️⃣ Login/Registro
Abre http://localhost:4200 e iniciar sesión con:
- **Usuario:** testuser
- **Contraseña:** la de `Seed:TestUserPassword` (o la generada en la consola de la API)

### 2️⃣ Ver Productos
Verás 6 productos con fotos reales (Laptop, iPhone, AirPods, iPad, Apple Watch, Magic Keyboard)

### 3️⃣ Agregar al Carrito
Haz clic en **"Agregar al Carrito"** en cualquier producto

### 4️⃣ Ver tu Carrito
Haz clic en el ícono 🛒 en la parte superior derecha

### 5️⃣ Ver Historial
Haz clic en **"Mis Órdenes"** desde el carrito

---

## 🧪 TESTING

```bash
# Ejecutar todas las pruebas
dotnet test Test/ShoppingCartApi.Tests.csproj

# Con reporte de cobertura
dotnet test Test/ShoppingCartApi.Tests.csproj \
  --collect "XPlat Code Coverage"

# Generar HTML de cobertura
reportgenerator -reports:Test/TestResults/*/coverage.cobertura.xml \
  -targetdir:coverage-report -reporttypes:Html
```

---

## 🐛 TROUBLESHOOTING

### ❌ "Puerto 5276 ya está en uso"
```bash
# Mata el proceso anterior
taskkill /F /IM dotnet.exe

# O usa otro puerto
cd ShoppingCartApi
dotnet run --urls "http://localhost:5300"
```

### ❌ "npm start no funciona"
```bash
cd Frontend/ShoppingCartUI
npm install
npm start
```

### ❌ "No puedo acceder a API"
- Verifica http://localhost:5276/swagger
- Backend debe estar ejecutándose
- Revisa Terminal 1

---

## 📚 URLS IMPORTANTES

| Recurso | URL |
|---------|-----|
| **Frontend** | http://localhost:4200 |
| **API** | http://localhost:5276 |
| **Swagger** | http://localhost:5276/swagger |
| **Historial** | http://localhost:4200/order-history |

---

### Tecnologías Utilizadas
- **Backend:** ASP.NET Core 9, C#, JWT, Dapper
- **Frontend:** Angular 21, TypeScript, RxJS
- **Base de datos:** In-Memory (desarrollo), SQL Server compatible
- **Testing:** xUnit, Moq, FluentAssertions

---

## 📄 Licencia
MIT

## 👤 Autor
Joseph sagastegui - Aplicación educativa con Clean Architecture
