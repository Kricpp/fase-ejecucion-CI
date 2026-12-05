# Módulos integrados en KEM

KEM evalúa la Usabilidad de ISO/IEC 25010:2011. Seis subcaracterísticas en total: cuatro están en el núcleo KEM
(`src/`) y dos llegan como módulos desde el repositorio `ISO25010-Usability-Evaluation-Model`:

| Carpeta | Subcaracterística | Métricas (ISO/IEC 25023) | Stack | Base de datos | Puerto |
|---|---|---|---|---|---|
| `Accesibilidad/` | Accesibilidad | UAc-1-G (X21), UAc-2-S (X22) | .NET 10 · API + Blazor Server | SQLite `accesibilidad.db` o PostgreSQL `kem_accesibilidad` | API 5062 · Web 5080 |
| `ProteccionErrores/` | Protección contra errores de usuario | UEp-1-G, UEp-2-S, UEp-3-S | .NET 10 · minimal API + HTML/JS | SQLite `evaluaciones.db` o PostgreSQL `kem_proteccion_errores` | 5070 |

## Qué se hizo (integración de fase 1, 2026-12-05)
- Copia de ambos proyectos (sin `bin/`, `obj/` ni bases de datos). **Los repositorios originales no se modificaron.**
- `ProteccionErrores` pasó de `net8.0` a `net10.0` (EF Core 10.0.15, PdfPig 0.1.16, OpenXml 3.5.1, las mismas que
  Accesibilidad). Se agregó `Properties/launchSettings.json` con el puerto 5070.
- Los 7 proyectos están en `KEM.sln` (carpeta de solución `modulos`). `dotnet build` y `dotnet test` de KEM los
  incluyen (las 397 pruebas de Accesibilidad corren junto con las de KEM).
- `KEM.Web` muestra «MÓDULOS INTEGRADOS» en la barra lateral, con las URL de `Modulos:*:Url` en
  `src/KEM.Web/appsettings.json`. Si se borra esa sección, el menú queda como antes.
- `scripts/kem.ps1`: acciones `acc-api`, `acc-web`, `errores` y `todo` (una ventana por servicio).

## PostgreSQL (fase 1b, 2026-12-05)
Ambos módulos pueden usar el mismo servidor PostgreSQL que KEM, cada uno con **su propia base** (no pueden compartir
`kem_ejecucion`: crean sus tablas con `EnsureCreated`, que no hace nada si la base ya tiene tablas).

```powershell
./scripts/kem.ps1 pg-modulos -Puerto 5432 -IncluirKem   # pide la contraseña del administrador (no la guarda)
./scripts/kem.ps1 modulos-sqlite                         # volver a SQLite; no borra nada en PostgreSQL
```
`pg-modulos` crea (o reutiliza, nunca borra) los roles y bases `kem_accesibilidad` y `kem_proteccion_errores`, genera
claves aleatorias y guarda `BaseDatos:Proveedor = PostgreSql` y la cadena de conexión en los user secrets de cada
módulo. Con `-IncluirKem` también crea `kem`/`kem_ejecucion` y `ConnectionStrings:Kem`, solo si KEM no tiene ya una.
Las tablas se crean al iniciar cada módulo. En este equipo: PostgreSQL 17 en 5432 (el elegido; KEM y los módulos verificados con 17.4) y 18 en 5433.

Cambios de código (SQLite sigue siendo el valor por defecto):
- Accesibilidad: opción `PostgreSql` en `BaseDatos:Proveedor` (Npgsql 10.0.4, igual que KEM). Con PostgreSQL las
  fechas se guardan como UTC (ya lo eran); en la API aparecen con sufijo `Z`.
- Protección contra errores: proveedor configurable (`BaseDatos:Proveedor`, `ConnectionStrings:ProteccionErrores`).
  Con PostgreSQL las fechas (`DateTime.Now`) se guardan en UTC y se devuelven en hora local: la API muestra lo mismo
  que con SQLite.
- User secrets propios de las copias: `kem-modulo-accesibilidad` y `kem-modulo-proteccion-errores` (los originales
  usan `accesibilidad-api-tesis` y `error-protection-eval-iso25023`). Así cambiar la base de las copias no afecta a
  las apps originales. `pg-modulos` copia una vez los secretos del original (p. ej. la clave de Groq) si existen.
- Las pruebas de Accesibilidad siempre usan SQLite temporal (lo fija su `FabricaApi`), aunque el módulo esté en PostgreSQL.

## Qué sigue igual
- Cada módulo conserva su diseño visual y su lógica; no entran en la consolidación de KEM.
- El LLM: los módulos usan Groq; el núcleo KEM sigue con la extracción simulada.
- El catálogo de KEM no se tocó (cuatro subcaracterísticas): ampliarlo a seis requiere aprobación de la autora.

## Fase 2 (pendiente)
Portar los cálculos a `KEM.Dominio`, persistir en PostgreSQL y reescribir las pantallas como flujos Blazor de KEM.
