# Despliegue de KEM (Capacidad de interacción)

Sistema independiente del Framework: su propio compose, sus propias bases y su propio ciclo de actualización.
Solo comparte la red de Caddy (`framework_edge`) para recibir HTTPS.

| Servicio | Programa | Acceso |
|---|---|---|
| `web` | KEM.Web (Blazor) | https://ci.ismaq.tech |
| `api` | KEM.Api | interno |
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

Modo de trabajo: sin `Kem__Integracion__Clave`, KEM funciona en modo **creación manual** (el usuario crea su evaluación en KEM).
El botón del Framework solo redirige a https://ci.ismaq.tech.

**Nunca** uses `docker compose down -v`: borra las bases de KEM.
