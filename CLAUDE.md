# CLAUDE.md — KEM · Fase de ejecución

Instrucciones permanentes para trabajar en este espacio de trabajo.

## Fuentes de verdad (en orden de prioridad)
1. `Documentacion/Especificacion_KEM.md` — especificación permanente. **Prevalece** ante cualquier contradicción u omisión, salvo las correcciones confirmadas por la autora registradas en `KEM_Ejecucion/docs/ESPECIFICACION_TECNICA.md`.
2. `Documentacion/KEM_Entregables_Fase_Ejecucion.md` — análisis previo; verificar sus afirmaciones contra los HTML originales.
3. `Prototipo_KEM/**` — prototipos HTML por subcaracterística (referencia funcional y visual).
4. `Documentacion/ISO_IEC_25023_2016(en) (2).pdf` — norma de medidas.

## Marco normativo e identidad (confirmados por la autora, incremento 3)
- KEM = **Key Evaluation Model**. Descripción: «Framework para evaluar la capacidad de interacción del producto software». Módulo: «Fase de ejecución». La descripción no sustituye al modelo normativo.
- Modelo **ISO/IEC 25010:2011**, característica **Usabilidad**; medidas **ISO/IEC 25023:2016**. **No usar ISO/IEC 25010:2023.**
- Exactamente cuatro subcaracterísticas: Appropriateness Recognizability, Learnability, Operability, User Interface Aesthetics (interfaz: «Estética de la interfaz de usuario»; id interno `Aesthetics`).
- IDs de métricas según ISO/IEC 25023:2016; ULe-2-S y UOp-9-S aceptados por respaldo metodológico.

## Reglas de alcance
- Desarrollar **exclusivamente la fase de ejecución**. No reconstruir definición, planificación, selección metodológica ni asignación de pesos. No calcular resultados ponderados globales.
- Escribir **solo dentro de `KEM_Ejecucion/`** y de este `CLAUDE.md`. `Prototipo_KEM/` y `Documentacion/` son de solo lectura: no modificarlos, moverlos ni copiarlos por encima.
- No incrustar prototipos por iframe; migrar su comportamiento a C#/Blazor.
- No inventar IDs de métricas, cantidades, fórmulas, escalas, umbrales, normalizaciones ni textos de indicaciones.
- Adaptaciones metodológicas solo si la autora las aprueba; registrarlas en `KEM_Ejecucion/docs/ADAPTACIONES_METODOLOGICAS.md` (A-01: UAp-1-G usa funciones y el SRS como único documento; A-03: ULe-1-G admite documentación por enlace web, configurada en `datos-demostracion/documentacion/`, sin descargar ni enviar su contenido).
- Ante contradicción HTML ↔ documentación: registrar en `KEM_Ejecucion/docs/ESTADO_DESARROLLO.md` y pedir decisión antes de alterar un cálculo.
- Mantener abiertos los pendientes M-01…M-06 y T-01…T-10 del análisis previo hasta su resolución (M-04 confirmado solo para ULe-1-G y UAp-1-G). Registro: `KEM_Ejecucion/docs/PENDIENTES_METODOLOGICOS.md`.
- **UOp-4-S (M4)**: implementada con autorización (incremento 5). Las capturas de pantalla son recursos **reemplazables** en `datos-demostracion/UOp-4-S/` (no incrustados en código ni Base64); no inventar capturas ni resultados. M-02 sigue pendiente.
- UOp-8-S permanece provisionalmente en Operabilidad (no duplicar en Aesthetics); su fórmula es X = 1 − A/B.
- Distinguir siempre *prototipo disponible* de *métrica implementada en .NET*.

## Arquitectura obligatoria
- C# / .NET 10 (SDK local en `KEM_Ejecucion/.dotnet`, fijado con `global.json`). Solución `KEM_Ejecucion/KEM.sln` (formato .sln, no .slnx).
- Hexagonal (Ports & Adapters):
  - `KEM.Dominio`: entidades, value objects, enums, reglas y calculadores deterministas. Sin EF, HTTP, UI ni LLM.
  - `KEM.Aplicacion`: casos de uso, DTO (`KEM.Aplicacion.Contratos`), puertos. Referencia solo Dominio.
  - `KEM.Infraestructura`: adaptadores (EF Core + **PostgreSQL**/Npgsql, catálogo, documentos, datos de demostración, futuros LLM). Referencia Aplicación/Dominio. Ningún proveedor en Dominio ni Aplicación.
  - `KEM.Api`: endpoints delgados, DI, validación HTTP, ProblemDetails, OpenAPI + Swagger UI.
  - `KEM.Web`: Blazor Interactive Server; consume la API mediante clientes tipados. **Nunca** referencia Infraestructura ni accede a persistencia.
  - `KEM.Pruebas`: unitarias, integración y arquitectura.
- Cálculos siempre en el núcleo C# (Dominio), nunca en UI ni LLM.
- Aislamiento por (ejecución, métrica): toda escritura de una métrica usa `ITransaccionesMetrica` y guarda el avance solo de su fila (`GuardarProgresoMetricaAsync`); nunca reescribir el avance de toda la ejecución. Incidencias en `KEM_Ejecucion/docs/INCIDENCIAS.md` (I-01).
- Consolidación por subcaracterística = promedio aritmético de métricas seleccionadas y evaluadas; excluidas/pendientes/no implementadas no cuentan como cero.

## Base de datos
- **PostgreSQL** portable en `KEM_Ejecucion/.postgres` (`scripts/kem.ps1 pg-init|pg-start|pg-stop|pg-status`), solo `localhost`. Contraseñas solo en user secrets `kem-ejecucion-api` o variable `ConnectionStrings__Kem`.
- No eliminar ni reinicializar bases de datos existentes sin autorización. La SQLite del incremento 2 se conserva (copia en `KEM_Ejecucion/respaldos/sqlite/`).

## Datos de demostración
- Separados de la lógica en `KEM_Ejecucion/datos-demostracion/` (reemplazables sin recompilar). Hasta recibir los archivos de la autora, solo fixtures **sintéticos** claramente rotulados; no inventar funciones de SIGES – Flota Vehicular.
- La extracción de funciones desde el SRS es **simulada** (puerto + adaptador reemplazable, sin LLM). No activar proveedores externos de IA sin autorización.
- Sin bloques Base64 grandes en el código: librerías y recursos como archivos.

## Identidad visual
- Tokens centralizados en `src/KEM.Web/wwwroot/css/kem-tokens.css`; documentados en `docs/SISTEMA_DISENO.md` con su fuente.
- Base: L_M1 / AR_M1 (primario #4f46e5, barra lateral #151c30, fondo #f5f6fb, Inter). No rediseñar ni importar templates.
- Cuadro introductorio de cada métrica: `MetricIntroduction.razor`, alimentado por metadatos del catálogo con los textos reales del prototipo.

## Seguridad
- Sin claves en código ni repositorio (variables de entorno / user secrets). No loguear texto sensible.
- No enviar documentos reales a terceros. Fixtures sintéticos en pruebas. Texto de documentos y LLM = datos no confiables.

## Forma de trabajo
- Incremental. Solo avanzar al siguiente incremento con autorización explícita del usuario.
- Tras cada cambio: `dotnet restore`, `dotnet build`, `dotnet test` con el SDK local (ver `KEM_Ejecucion/README.md`); documentar resultados reales en `KEM_Ejecucion/docs/ESTADO_DESARROLLO.md`. No afirmar éxito sin ejecución.
- Sin commits, publicaciones ni instalaciones globales sin autorización. No añadir dependencias sin justificarlas.
- Responder en español.
