# syntax=docker/dockerfile:1
# Imagen genérica para los 5 programas de KEM. Qué proyecto compila lo deciden los argumentos
# PROJECT (ruta del .csproj) y DLL (nombre del .dll), definidos en docker-compose.yml.
# Contexto de build: la carpeta KEM_Ejecucion (exclusiones en Dockerfile.dockerignore).

ARG DOTNET_VERSION=10.0

# ---------- Compilación ----------
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION}-noble AS build
ARG PROJECT
WORKDIR /src
COPY . .
# global.json exige el SDK 10.0.404; la imagen oficial trae otra banda del mismo .NET 10.
# Se quita solo dentro de la imagen: el repositorio no cambia.
RUN test -n "$PROJECT" \
 && rm -f global.json \
 && dotnet publish "$PROJECT" -c Release -o /app

# ---------- Ejecución ----------
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION}-noble
ARG DLL

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    TZ=America/Lima \
    APP_DLL=${DLL}

# curl: diagnóstico. tzdata: hora de Perú.
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl tzdata \
 && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app ./
# Recursos de demostración (los usa KEM.Api; en los demás no estorban).
COPY --from=build /src/datos-demostracion ./datos-demostracion

# Las llaves de Data Protection (sesiones, antiforgery y credenciales cifradas de Accesibilidad)
# se guardan aquí por defecto; docker-compose monta un volumen para que no se pierdan.
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys \
 && chown -R app:app /home/app/.aspnet \
 && chmod -R a+rX /app

USER app
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet \"$APP_DLL\""]
