# Imagen única con la API y el frontend. Construir desde la raíz del repositorio:
#   docker build -f ShoppingCartApi/Dockerfile -t shoppingcart .

# 1) Frontend Angular
FROM node:24-alpine AS frontend
WORKDIR /ui
COPY Frontend/ShoppingCartUI/package.json Frontend/ShoppingCartUI/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY Frontend/ShoppingCartUI/ ./
RUN npx ng build --configuration production

# 2) API .NET
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ShoppingCartApiSolution.sln ./
COPY ShoppingCartApi/ShoppingCartApi.csproj ShoppingCartApi/
RUN dotnet restore ShoppingCartApi/ShoppingCartApi.csproj
COPY ShoppingCartApi/ ShoppingCartApi/
RUN dotnet publish ShoppingCartApi/ShoppingCartApi.csproj -c Release -f net10.0 -o /app/publish /p:UseAppHost=false --no-restore

# 3) Imagen final: el build de Angular va a wwwroot y la API lo sirve en el mismo dominio
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
COPY --from=frontend /ui/dist/ShoppingCartUI/browser ./wwwroot/
USER $APP_UID
ENTRYPOINT ["dotnet", "ShoppingCartApi.dll"]
