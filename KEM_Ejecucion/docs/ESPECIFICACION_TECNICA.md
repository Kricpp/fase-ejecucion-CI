# Especificación técnica del proyecto — KEM · Fase de ejecución

Complementa `Documentacion/Especificacion_KEM.md` (solo lectura). **Correcciones confirmadas por la autora en el
incremento 3** que prevalecen sobre la especificación original hasta que esta se actualice (P-07):

| Tema | Especificación original | Vigente en KEM |
|---|---|---|
| Modelo de calidad | ISO/IEC 25010:2023 | **ISO/IEC 25010:2011** (no usar 25010:2023) |
| Característica | Capacidad de interacción (*Interaction capability*) | **Usabilidad** (*Usability*) |
| Medidas | ISO/IEC 25023:2016 | ISO/IEC 25023:2016 (sin cambio) |
| Subcaracterísticas | — | Exactamente cuatro: Appropriateness Recognizability, Learnability, Operability, User Interface Aesthetics |
| Nombre de Aesthetics en la UI | pendiente | «Estética de la interfaz de usuario» (id interno `Aesthetics`) |
| Acrónimo KEM | no confirmado | **Key Evaluation Model** |
| Descripción | — | «Framework para evaluar la capacidad de interacción del producto software» (descripción del framework; no es el modelo normativo) |
| Módulo | — | «Fase de ejecución» |
| Base de datos | no definida (propuesta SQLite) | **PostgreSQL** |

## Arquitectura
Hexagonal (Dominio, Aplicación, Infraestructura, Api, Web, Pruebas) — ver `../../CLAUDE.md` y `DECISIONES.md`.
- Dominio y Aplicación sin dependencias de proveedor (EF/Npgsql, PdfPig, HTTP, UI, LLM). Verificado por pruebas de
  arquitectura.
- Cálculos (X = A/B y estados) solo en el Dominio.

## Persistencia
| Tabla | Contenido |
|---|---|
| `Ejecuciones`, `SeleccionSubcaracteristicas`, `SeleccionMetricas`, `ProgresoMetricas` | Núcleo (inc. 1–2) |
| `EvaluacionesRevisionFunciones` | Estado del procedimiento por (ejecución, métrica): etapa, índice, indicaciones vistas, documento y confirmación, SRS de extracción, rótulo de demostración, modalidad y enlace web de la documentación (ULe-1-G) |
| `FuncionesInventario` | Funciones (nombre, referencia, origen, implementada, revisión, observación, orden) |
| `Evidencias` | Documentos adjuntos (`bytea`, SHA-256, tamaño, extensión, rol) |

Configuración: `ConnectionStrings:Kem` (sin contraseña en `appsettings.json`; completa en *user secrets* o
`ConnectionStrings__Kem`). `Kem:DatosDemostracion:Ruta` (por defecto `../../datos-demostracion`).

## Aislamiento entre métricas (I-01)
Toda escritura del procedimiento de revisión se ejecuta en una transacción con `pg_advisory_xact_lock` por
(ejecución, métrica); el avance del panel se guarda solo en la fila de esa métrica. Ver `INCIDENCIAS.md` y D-29.

## Datos de demostración
`datos-demostracion/` — ver su `LEEME.md`. Sustituibles en caliente; contenido actual sintético.

## Seguridad
- Sin secretos en el repositorio; PostgreSQL solo en `localhost`.
- Documentos: validación de extensión, tamaño (20 MB), firma PDF, XML sin DTD, límite de descompresión DOCX.
- Texto de documentos = dato no confiable: no se interpreta ni se envía a terceros; la ficha codifica todo en HTML.
- Descargas Web con `Cache-Control: no-store` y `X-Content-Type-Options: nosniff`.
- Sin proveedores de IA activos (la extracción es simulada).
