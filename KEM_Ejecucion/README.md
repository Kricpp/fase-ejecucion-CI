# KEM — Key Evaluation Model · Fase de ejecución

Framework para evaluar la capacidad de interacción del producto software. Este módulo implementa **exclusivamente la
fase de ejecución** sobre el modelo **ISO/IEC 25010:2011**, característica **Usabilidad**, con medidas
**ISO/IEC 25023:2016** (cuatro subcaracterísticas: Reconocimiento de la adecuación, Capacidad de aprendizaje,
Operabilidad y Estética de la interfaz de usuario). No reconstruye definición, planificación, selección metodológica
ni pesos, ni calcula resultados ponderados globales.

Especificación: `../Documentacion/Especificacion_KEM.md` (con las correcciones de `docs/ESPECIFICACION_TECNICA.md`) ·
Reglas de trabajo: `../CLAUDE.md`.

## Estructura

```
KEM_Ejecucion/
  KEM.sln · global.json · Directory.Build.props
  .dotnet/              SDK .NET 10 local (no versionado)
  .postgres/            PostgreSQL 18.7 portable + clúster de datos (no versionado)
  scripts/kem.ps1       Atajos con el SDK y PostgreSQL locales
  datos-demostracion/   Inventarios y documentos de demostración reemplazables (SINTÉTICOS)
  respaldos/sqlite/     Copia de la base SQLite del incremento 2 (no versionada)
  src/
    KEM.Dominio/          Catálogo, selección, ejecución, revisión de funciones, X = A/B (sin dependencias)
    KEM.Aplicacion/       Casos de uso, puertos, contratos V1, estrategias por métrica, ficha
    KEM.Infraestructura/  Catálogo estático, EF Core + PostgreSQL, documentos (PdfPig), datos de demostración
    KEM.Api/              Minimal API v1, ProblemDetails, OpenAPI + Swagger UI
    KEM.Web/              Blazor Interactive Server (cliente tipado de la API; visor PDF.js/JSZip)
  tests/KEM.Pruebas/      Unitarias, integración (API en memoria + PostgreSQL) y arquitectura
  docs/                   Estado, decisiones, trazabilidad, adaptaciones, pendientes, contratos, diseño, catálogo
```

## Primera puesta en marcha (PowerShell, desde `KEM_Ejecucion`)

```powershell
./scripts/kem.ps1 pg-init     # solo una vez: crea el clúster, el rol kem y la base kem_ejecucion; guarda las claves en user secrets
```

`pg-init` se niega a ejecutarse si el clúster ya existe (no borra datos). Las contraseñas se generan aleatoriamente y
solo quedan en `%APPDATA%\Microsoft\UserSecrets\kem-ejecucion-api\secrets.json`.

## Uso diario

```powershell
./scripts/kem.ps1 pg-start    # arranca PostgreSQL (localhost:5432)
./scripts/kem.ps1 restore
./scripts/kem.ps1 build
./scripts/kem.ps1 test        # requiere PostgreSQL en marcha
./scripts/kem.ps1 api         # terminal 1 → http://localhost:5180/swagger
./scripts/kem.ps1 web         # terminal 2 → http://localhost:5190
./scripts/kem.ps1 pg-stop     # detiene PostgreSQL
```

| Servicio | URL |
|---|---|
| Aplicación Web | http://localhost:5190 |
| Panel de una ejecución | http://localhost:5190/ejecuciones/{id}/panel |
| Métrica en ejecución | http://localhost:5190/ejecuciones/{id}/metricas/{MetricaId} — implementadas: UAp-1-G, ULe-1-G, ULe-2-S, ULe-4-S, UOp-4-S … UOp-9-S |
| Swagger UI | http://localhost:5180/swagger |
| OpenAPI | http://localhost:5180/openapi/v1.json |
| Salud de la API | http://localhost:5180/health |

Configuración: `ConnectionStrings:Kem` (sin contraseña en `appsettings.json`; completa en user secrets o variable
`ConnectionStrings__Kem`), `Kem:DatosDemostracion:Ruta`, `KemApi:BaseUrl` (Web). Las migraciones se aplican al
iniciar la API. Nueva migración (mover después el snapshot a `Persistencia/Migraciones` si se genera en otra carpeta):

```powershell
$env:DOTNET_ROOT="$PWD\.dotnet"; .\.dotnet\dotnet.exe tool run dotnet-ef migrations add <Nombre> --project src/KEM.Infraestructura --startup-project src/KEM.Infraestructura --output-dir Persistencia/Migraciones --namespace KEM.Infraestructura.Persistencia.Migraciones
```

## Datos de demostración
`datos-demostracion/LEEME.md`: cómo sustituir los inventarios (`inventarios/{MetricaId}.json`), la documentación web
de ULe-1-G (`documentacion/ULe-1-G.json`, hoy el repositorio de ayuda de SIGES indicado por la autora) y los
documentos. Se leen en cada solicitud; los inventarios y documentos actuales son sintéticos.
Desde el incremento 4 cada métrica con procedimiento propio tiene su carpeta `datos-demostracion/{MetricaId}/`
(`alcance.json` + `imagenes/`), con datos ilustrativos extraídos de su prototipo y rotulados como tales. Sustituir
esos archivos no altera evaluaciones en curso: la interfaz ofrece «Actualizar alcance» (reinicio controlado).

Compilación: el SDK 10.0.404 emite 3 advertencias **AD0001** (fallo interno del analizador de rutas de ASP.NET con
el método genérico `EndpointsProcedimientos.Mapear`, ver D-34). No se suprimen y no afectan al comportamiento.

## Seguridad
Sin claves en el repositorio. PostgreSQL solo escucha en localhost. Ningún documento se envía a terceros; la
extracción de funciones desde el SRS y la «Detección de etiquetas» de ULe-2-S son **simuladas** (sin LLM ni OCR de
terceros). Las capturas cargadas por el evaluador se validan por contenido y se guardan en PostgreSQL.

## Estado
Ver `docs/ESTADO_DESARROLLO.md`.
