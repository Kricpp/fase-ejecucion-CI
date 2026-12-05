# Despliegue de KEM (Capacidad de interacción)

Sistema independiente del Framework: su propio compose, sus propias bases y su propio ciclo de actualización.
Solo comparte la red de Caddy (`framework_edge`) para recibir HTTPS.

| Servicio | Programa | Acceso |
|---|---|---|
| `web` | KEM.Web (Blazor) | https://ci.ismaq.tech |
| `api` | KEM.Api | interno; el backend del Framework lo llama como `http://kem-api:8080` por la red `framework_edge` (Caddy no lo publica) |
| `acc-web` | Accesibilidad.Web (Blazor) | https://ci-acc.ismaq.tech |
| `acc-api` | Accesibilidad.Api | interno |
| `pe` | ErrorProtectionEval | https://ci-err.ismaq.tech |
| `db` | PostgreSQL 17 (bases `kem_ejecucion`, `accesibilidad`, `proteccion_errores`) | interno |
| `backup` | Respaldo diario a `./backups` | — |

## Requisitos
1. El Framework desplegado y corriendo (crea la red `framework_edge`).
2. Registros DNS **A** `ci`, `ci-acc` y `ci-err` hacia la IP del VPS.
3. Los bloques de esos subdominios en el `Caddyfile` del Framework.

## Primer despliegue
```bash
cp env.example .env   # y llenarlo
docker compose up -d --build
docker compose ps
```

## Actualizar
```bash
git pull
docker compose up -d --build
```

## Conexión con el Framework (botón «Evaluar»)
1. Generar una clave: `openssl rand -hex 32`.
2. Ponerla en `KEM_INTEGRACION_CLAVE` del `.env` de KEM y en `KEM_CLAVE` del `.env` del Framework (`/opt/framework`).
3. `docker compose up -d` aquí y en la carpeta del Framework (el `api` del Framework toma `Kem__UrlApi=http://kem-api:8080`).

Sin `KEM_INTEGRACION_CLAVE`, KEM funciona en modo **creación manual** (el usuario crea su evaluación en KEM) y el
botón «Evaluar» del Framework responde que KEM no está configurado.

**Nunca** uses `docker compose down -v`: borra las bases de KEM.
