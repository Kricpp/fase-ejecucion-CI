# Estado de desarrollo — KEM · Fase de ejecución

**KEM — Key Evaluation Model** · Framework para evaluar la capacidad de interacción del producto software · Fase de
ejecución. Modelo **ISO/IEC 25010:2011**, característica **Usabilidad**; medidas **ISO/IEC 25023:2016**.

Última actualización: 2026-12-05 · Incrementos autorizados y completados: **0 a 7** (ver secciones).  

## Incrementos 0–2 ✔ (resumen)
- SDK .NET 10 local, solución hexagonal de 6 proyectos, API v1 con ProblemDetails/OpenAPI/Swagger, Web Blazor Server.
- Catálogo versionado, selección por subcaracterística, `MetricIntroduction` con textos literales.
- Núcleo de ejecución: estados, panel, navegación entre métricas, protección de selección, persistencia y migraciones.
  (Detalle histórico en `DECISIONES.md`, D-01…D-17.)

## Incremento 3 ✔ — Normas, identidad, PostgreSQL, ULe-1-G y UAp-1-G

### 1. Referencias normativas e identidad
- Catálogo: `CaracteristicaRaiz("Usabilidad", "Usability", "ISO/IEC 25010:2011", "ISO/IEC 25023:2016")`; cuatro
  subcaracterísticas; Aesthetics se muestra como «Estética de la interfaz de usuario» (id interno `Aesthetics`).
- Constantes de identidad en `KEM.Aplicacion.Contratos.IdentidadKem`; marca lateral «KEY EVALUATION MODEL», módulo
  «FASE DE EJECUCIÓN», pie «USABILIDAD»; OpenAPI, breadcrumbs, panel y selección actualizados.

### 2. PostgreSQL (D-03, D-03a, D-03b)
- PostgreSQL 18.7 portable en `.postgres/` (EDB, ZIP verificado), `localhost:5432`, `scram-sha-256`, rol `kem`, base
  `kem_ejecucion`. Script `scripts/kem.ps1 pg-init | pg-start | pg-stop | pg-status`.
- Npgsql EF Core 10.0.4 solo en Infraestructura. Migraciones `InicialPostgreSql` y `RevisionFuncionesYEvidencias`.
- Contraseñas solo en *user secrets*. SQLite del inc. 2 conservada y respaldada en `respaldos/sqlite/`.
- Los incrementos anteriores se verificaron sobre PostgreSQL (67/67 antes de añadir las métricas).

### 3. Servicios compartidos
- Dominio: `ResultadoProporcion` (X = A/B), agregado `EvaluacionRevisionFunciones` con `ReglasRevisionFunciones`.
- Aplicación: puertos documentales (`IAlmacenEvidencias`, `ILectorDocumentos`, `IFuenteDatosDemostracion`,
  `IExtractorFuncionesSrs`, `IRepositorioEvaluacionesFunciones`), `ServicioRevisionFunciones`, estrategias, ficha.
- Infraestructura: repositorio EF y almacén de evidencias (bytea + SHA-256), `LectorDocumentos` (PdfPig/DOCX/TXT/MD),
  datos de demostración en archivos, extractor **simulado**.
- Web: `VisorDocumento` + `visor-documentos.js` (PDF.js, JSZip), `FlujoRevisionFunciones`, `PerfilFlujoFunciones`,
  navegación interna «PROCESO DE EVALUACIÓN» en la barra lateral, proxy de descargas `/descargas/...`.

### 4. Métricas implementadas
| Métrica | Prototipo | Estado | Notas |
|---|---|---|---|
| ULe-1-G · Completitud de la documentación de usuario | L_M1 | **Implementada v1** | Extracción simulada desde SRS de demostración (A-02) + importación manual |
| UAp-1-G · Completitud de la descripción | AR_M1 | **Implementada v1** | Adaptación A-01 (funciones; SRS único); precarga configurable |
| Resto (ULe-2-S, ULe-4-S, UOp-4-S…UOp-9-S) | — | Pendientes | UOp-4-S no se implementa (M-02) |

### 5. Integración
- Registradas en `RegistroFlujosMetrica`; estados sincronizados con el núcleo: datos → En progreso; completa con B > 0
  → Evaluada; completa con B = 0 → No aplicable; reinicio → Pendiente. Navegación entre métricas, panel y reanudación.

## Resultados reales de ejecución (2026-12-04, incremento 3)
| Comando | Resultado |
|---|---|
| `dotnet restore KEM.sln` | Correcto |
| `dotnet build KEM.sln` | **Compilación correcta · 0 advertencias · 0 errores** |
| `dotnet test KEM.sln` | **120 superadas · 0 con error · 0 omitidas** (67 previas + 53 nuevas), sobre PostgreSQL |
| Inicio de `KEM.Api` | Migraciones aplicadas en `kem_ejecucion`; `/api/v1/catalogo` 200; Swagger 200; 14 rutas `revision-funciones` en OpenAPI |
| Inicio de `KEM.Web` | `/` 200 |

Pruebas nuevas: 20 de dominio (fórmula, A = 0, B = 0, importación, etapas, edición, reglas AR_M1, reinicio),
22 de documentos/demostración/ficha/registro Web (TXT/MD/DOCX/PDF, inválidos, reemplazo de recursos, extractor
simulado, JSON mal formado, rutas relativas, ficha y escape HTML, formato es-PE) y 11 de integración API
(flujos completos ULe-1-G y UAp-1-G, A = 0, B = 0 → No aplicable, persistencia y recuperación, reinicio, edición,
validación de carga, cambio de SRS, reemplazo de precarga en caliente, navegación entre métricas, 404).
Dos pruebas del inc. 2 se actualizaron porque suponían «ninguna métrica implementada».

### Verificación en navegador (ejecución sintética `01a242cd…`)
- ULe-1-G: indicaciones automáticas con fórmula y variables → extracción simulada (5 funciones sintéticas, aviso de
  demostración) → manual adjunto → verificación 4 Sí / 1 No → visor con búsqueda «registrar» (2 coincidencias
  resaltadas) → revisión 3 documentadas / 1 no, con observación → **75 %** (A = 3, B = 4) → ficha descargada por el proxy
  (`attachment`, `no-store`, `nosniff`). Reanudación correcta tras reiniciar el servidor Web.
- UAp-1-G: importar y precargar bloqueados sin SRS; tras adjuntar y confirmar se habilitan; precarga de 4 funciones;
  resultado 75 % y estado «Evaluada»; al **cambiar el SRS**: confirmación anulada, vuelta a Preparar, etapas
  bloqueadas, revisiones y observaciones borradas, estado «En progreso».
- Incidencia encontrada y corregida durante la verificación: `@key` duplicado en la tarjeta de revisión cerraba el
  circuito Blazor.

## Corrección del incremento 3 (retest) ✔ — 2026-12-04
Sin avanzar al incremento 4. Detalle en `INCIDENCIAS.md` (I-01), D-29, D-30 y A-03.

### C2 · Aislamiento ULe-1-G ↔ UAp-1-G (incidencia I-01)
- Causa raíz: cada operación de una métrica reescribía el avance de **todas** las métricas de la ejecución desde una
  copia leída al inicio de la solicitud (*lost update* entre métricas) y las escrituras no eran atómicas ni
  serializadas (23505 en altas simultáneas). En la Web se descartaban acciones enviadas durante otra en curso.
- Corrección: avance guardado solo por (ejecución, métrica); transacción con `pg_advisory_xact_lock` por métrica;
  Web con `@key` por métrica, reinicio del estado local, descarte de respuestas tardías y cola de acciones.
- Datos: no se encontraron registros afectados en la ejecución de la autora; no se modificó ni eliminó nada.

### C1 · ULe-1-G: documentación de usuario por enlace web
- Modalidades «Enlace web» y «Archivo adjunto» (solo ULe-1-G); UAp-1-G mantiene el SRS.
- Enlace configurable en `datos-demostracion/documentacion/ULe-1-G.json` (SIGES:
  `https://soporteflota.tsolperu.com/repositorio/`), propuesto mientras no se elija modalidad; una URL válida basta
  (no se exige archivo). «Revisar documentación» muestra «Documentación de usuario», el nombre, la URL y
  «Consultar documentación» (pestaña nueva, `noopener noreferrer`). Sin buscador, sin descarga, sin terceros.
- Migración `DocumentacionEnlaceWeb`: 3 columnas nulas en `EvaluacionesRevisionFunciones`; aplicada en
  `kem_ejecucion` sin alterar filas (verificado por consulta: mismos datos antes y después).

### Resultados reales (2026-12-04)
| Comando | Resultado |
|---|---|
| `dotnet build KEM.sln` | **Compilación correcta · 0 advertencias · 0 errores** |
| `dotnet test KEM.sln` | **147 superadas · 0 con error · 0 omitidas** (120 previas + 27 nuevas), PostgreSQL |
| Inicio de `KEM.Api` | Migración `20261204212208_DocumentacionEnlaceWeb` aplicada; `/health` 200 |
| Inicio de `KEM.Web` | `/` 200 |
| Sonda de concurrencia (40 ejecuciones) | **0 divergencias** (antes 1/40); sin errores en el registro de la API |

Pruebas nuevas: 19 unitarias (`DocumentacionEnlaceWebPruebas`: URL válidas/ inválidas —`javascript:`, `data:`,
`ftp:`, relativas, con credenciales—, propuesta sin contar como dato, UAp sin enlace, reinicio, rehidratación, clave de
bloqueo) y 8 de integración (`AislamientoMetricasPruebas`: CP-01/02/04/05, CP-03/08, CP-08 validación y cambio de
modalidad, CP-06 en ambos sentidos, CP-07 reabriendo la API sobre la misma base, concurrencia entre métricas y altas
simultáneas). CP-09 = resto de la batería (120 pruebas previas sin cambios).

### Verificación en navegador (ejecución sintética `01a242f4-5387-70d1-9daf-445c51da6f03`)
- ULe-1-G · Preparar: «Enlace web» seleccionado con nombre y URL de SIGES precargados, estado «Pendiente».
- ULe-1-G · Revisar documentación: cuadro «Documentación de usuario», nombre, URL y «Consultar documentación»
  (`target=_blank`, `rel="noopener noreferrer"`). Al pulsarlo la página pidió una pestaña nueva y la de KEM no cambió;
  tras recargar se conservaban la respuesta «Se encuentra documentada» y la observación.
- UAp-1-G (misma ejecución, funciones de igual nombre): sin respuesta ni observación heredadas, con su SRS y sin enlace.
  Navegación interna Blazor (sin recarga) ULe → UAp → ULe: cada una mantiene solo sus respuestas y observaciones.
- Cambio a «Archivo adjunto» muestra la carga local; al volver a «Enlace web» se recupera el enlace; estado intacto.
- Observación menor previa: `KEM.Web.styles.css` responde 404 (no hay CSS aislado por componente); sin efecto visual.

## Pendientes
Ver `PENDIENTES_METODOLOGICOS.md` (M-01…M-06 y T-01…T-10 abiertos; M-04 confirmado solo para ULe-1-G y UAp-1-G).
- Instrucciones UOp-4-S (M4) para cuando se autorice: capturas de pantalla **reemplazables** (archivos en
  `datos-demostracion/` o cargadas por el evaluador), **no incrustadas** en código ni Base64; no inventar capturas ni
  resultados. M-02 sigue pendiente.
- Fidelidad menor: el diálogo de indicaciones muestra el título «Indicaciones» dos veces (cabecera del diálogo y del
  cuadro `MetricIntroduction`).

## Próximo incremento (requiere autorización)
Incremento 4: siguiente grupo de métricas (p. ej. ULe-2-S / ULe-4-S) reutilizando los servicios compartidos.

## Incremento 4 — avance parcial (2026-12-04)

| Métrica | Estado |
|---|---|
| ULe-2-S (L_M2) | **Probada**: dominio, API, flujo Blazor, ficha HTML; verificada en navegador (ejecución de retest `01a2432a-eb2c-7100-ae2b-d60e19ed103d`: A = 3, B = 6, X = 50 %, «Evaluada») |
| ULe-4-S (L_M4) | **Probada**: dominio, API, flujo Blazor (vista del participante), ficha HTML; verificada en navegador (retest `01a2432a-…`: 2 tareas, A = 4, B = 6, X = 0.67, «Evaluada»; ULe-2-S sigue «Evaluada», ULe-1-G «Pendiente») |
| UOp-4/5/6/7/8/9-S | Pendiente (datos de demostración extraídos; sin implementación) |

- Migración `20261204221244_EstadosMetricaProcedimientos` aplicada (solo `CREATE TABLE "EstadosMetrica"`); 141 ejecuciones (140 sintéticas + 1 de retest), ninguna modificada.
- Resultados reales: `dotnet restore` OK; `dotnet build` correcto, 0 errores, 3 advertencias AD0001 (fallo interno del analizador de rutas con lambdas genéricas); `dotnet test` **174/174 superadas**.
- Correcciones durante la verificación: discriminador «tipo» en cualquier posición (`AllowOutOfOrderMetadataProperties`) y 400 si falta o es desconocido; selects Blazor con `selected` por opción; las indicaciones vistas se conservan tras «Importar alcance»; la detección simulada de demostración coincide en nombre y sección con el alcance (sin duplicados).
- Pruebas antiguas ajustadas: ULe-3-S (sin prototipo) sustituye a ULe-2-S como ejemplo de «no implementada»; la lista de implementadas está centralizada en `tests/KEM.Pruebas/Unitarias/MetricasImplementadas.cs`.
- Documentación de ULe-2-S cerrada (continuación): D-31…D-34 (D-34 = causa verificada de AD0001, sin supresión), A-04, TRAZABILIDAD, CATALOGO_METRICAS, CONTRATOS, SISTEMA_DISENO §8, datos-demostracion/LEEME.md, README.

### ULe-4-S (continuación, 2026-12-04)

- `dotnet build`: 0 errores. `dotnet test`: **184/184 superadas** (10 nuevas: 6 unitarias, 4 de integración).
- Defecto detectado en el navegador y corregido: al editar «Evaluador» se borraba «Participante» (el segundo cambio
  enviaba el valor anterior del DTO). `datos` ahora es parcial (null = sin cambios); prueba unitaria añadida.
- `ApiPruebas.Crear_guardar_y_reanudar_seleccion` usa ULe-3-S como métrica pendiente (ULe-4-S ya está implementada).
- A-06 registrada (persistencia PostgreSQL en lugar de `localStorage`; ficha solo con registro completo).
- **Nuevo prototipo detectado:** `Prototipo_KEM/Learnability/ULe-3-S_Error_Messages_Understandability.html`
  (añadido 2026-12-04 22:01). ULe-3-S no forma parte de los incrementos autorizados (4–6): **no se implementa**; queda
  pendiente de análisis y autorización de la autora.

## Incremento 5 — avance (2026-12-04)

| Métrica | Estado |
|---|---|
| UOp-4-S (M4) | **Probada**: dominio, API, flujo Blazor, CSV; verificada en navegador (ejecución de retest `01a24447-bb9d-7bbd-a9ab-0bc1f261b4ea` «[Retest inc. 5-6] Operabilidad», creada para esta verificación: A = 1, B = 3, X = 33.3 %, «Evaluada»; CSV por el proxy Web). M-02 abierto (A-05). |
| UOp-5-S (M5) | **Probada**: dominio, API, flujo Blazor, PDF propio (`GeneradorPdfFicha`); verificada en navegador (retest `01a24447-…`: 2 funciones, A = 1, B = 2, X = 50 %, «Evaluada»; PDF de 2 páginas revisado visualmente). |
| UOp-6-S (M6) | **Probada**: dominio, API, flujo Blazor, ficha HTML; verificada en navegador (retest `01a24447-…`: 8 tareas ilustrativas, A = 4, B = 6, fuera de B = 2, X = 66.7 % «4 / 6 · X = 0.667», «Evaluada»; borrado de «necesidad» al cambiar a Sí; validación «Responda las 8 tareas…» con resaltado; modal «Ver tarea» con captura PNG; ficha HTML descargada). Aislamiento: UOp-4-S y UOp-5-S siguen «Evaluada». |
| UOp-7-S (M7) | **Probada**: dominio, API, flujo Blazor, ficha CSV; verificada en navegador (retest `01a24447-…`: alcance ilustrativo «SIGES – Comercial» 1 pantalla / 5 estructuras; zona diminuta rechazada «Marca una zona más amplia.»; zona nueva marcada por arrastre y guardada; 5 estructuras respondidas → A = 3, B = 5, X = 60 % «3 / 5», «Evaluada»; CSV descargado). Aislamiento: UOp-4/5/6-S siguen «Evaluada». Real vs simulado: el prototipo no tiene procesamiento automático; nada se simula. |

- Base común: `FichaDisponible` (M4 permite el CSV incompleto), `AdmiteGif`/`MensajeImagenNoValida` (M4 admite GIF),
  `ImprimirAsync` movido a `FlujoProcedimientoBase`.
- `dotnet build` 0 errores; `dotnet test` **193/193** (9 nuevas). En una corrida intermedia fallaron 7 pruebas de
  integración ajenas a UOp-4-S con duración anómala (4 min 52 s); no se reprodujeron en las dos corridas siguientes
  (193/193). Se vigila como posible inestabilidad por carga de PostgreSQL local.

- UOp-5-S: `dotnet test` **199/199** (6 nuevas). Defecto detectado en el navegador y corregido: el campo «¿Qué estados…?»
  no se vaciaba tras Enter (Blazor no detecta el cambio "" → ""), por lo que los estados se concatenaban; el campo se
  recrea tras cada alta y recupera el foco.
- UOp-6-S: `dotnet build` correcto (solo las 3 AD0001 documentadas en D-34); `dotnet test` **207/207** (8 nuevas).
- UOp-7-S: `dotnet build` correcto (AD0001 documentadas); primera ejecución de `dotnet test` con fallos masivos de
  integración por una causa real (no transitoria): la acción `guardar-estructura` tenía una propiedad `Tipo` que choca
  con el discriminador JSON «tipo» (InvalidOperationException al construir los endpoints). Corregido renombrándola
  `TipoEstructura`; `dotnet test` **214/214** (7 nuevas). `kem.js`: `kemMarcado.iniciar` admite `conservar` (ULe-2-S sin cambios).

## Incremento 6 — avance (2026-12-04)

| Métrica | Estado |
|---|---|
| UOp-8-S (M8) | **Probada**: dominio, API, flujo Blazor, ficha HTML con capturas; verificada en navegador (retest `01a24447-…`: 12 pantallas ilustrativas (maquetas SVG), 2 grupos creados en la interfaz y nombrados, 12/12 agrupadas con el selector; confirmación bloqueada «En las pantallas discordantes, indique el aspecto y describa la diferencia.»; tras aspecto «Colores» y descripción: «Revisión confirmada…»; carrusel «2–4 de 6»; 2/2 grupos → A = 1, B = 12, X = **0,92** «91,7 % · X = 1 − 1/12», «Evaluada»; ficha HTML de 50 KB con 12 capturas incorporadas). Aislamiento: UOp-4/5/6/7-S siguen «Evaluada». Permanece en Operabilidad (M-01); grupos residuales no cargados (M-06). Nada simulado. |
| UOp-9-S (M9) | **Probada**: dominio, API, flujo Blazor, ficha HTML; verificada en navegador (retest `01a24447-…`: 10 funciones ilustrativas en 2 módulos; «Revisada» sin marcas rechazada «Marca qué soporta la función o qué debería soportar» y desmarcada; «Continuar →» bloqueado «Revisa las 5 funciones pendientes antes de continuar»; fila de observación «¿Por qué debería admitir Voz?»; 10/10 revisadas → A = 8, B = 10, X = **80 %** «8 / 10», barra 80 %/20 %, «Evaluada»; ficha HTML descargada). Aislamiento: UOp-4…8-S siguen «Evaluada»; el retest de Aprendizaje `01a2432a-…` sin cambios. M-03 abierto (sin soporte parcial). Nada simulado. |

- UOp-8-S: `dotnet build` correcto (solo las 3 AD0001 de D-34); `dotnet test` **222/222** (8 nuevas).
- UOp-9-S: `dotnet build` correcto; `dotnet test` **230/230** (8 nuevas; una aserción de la prueba nueva corregida: comparaba
  una lista dentro de una tupla por referencia). Defecto detectado en el navegador y corregido: al rechazar «Revisada», la
  casilla quedaba marcada porque Blazor no repinta un `checked` cuyo valor no cambió; ahora la casilla se recrea
  (`@key`) y queda desmarcada como en el prototipo.
- Defecto real detectado por las pruebas de UOp-8-S y corregido (**I-02**): los identificadores cortos generados en el
  servidor tomaban el **prefijo** de un UUIDv7 (marca de tiempo), por lo que dos elementos creados en poco tiempo
  recibían el mismo id («Los grupos tienen identificadores repetidos.»). Afectaba también a UOp-4-S (pantallas),
  UOp-5-S (funciones) y UOp-7-S (pantallas/estructuras). Ahora se usa el **sufijo aleatorio**. Revisión de solo lectura
  en PostgreSQL: **ningún registro afectado** (las 2 funciones de UOp-5-S guardadas tienen ids distintos). UOp-5-S
  ahora rechaza ids repetidos como UOp-4-S y UOp-7-S.
- Corrida final del incremento 6 (2026-12-05): `dotnet restore` correcto; `dotnet build --no-incremental` 0 errores
  (solo las 3 AD0001 de D-34). Primera corrida de `dotnet test`: **6 fallos** de integración en clases distintas
  (UOp-1-G/aislamiento, UOp-6-S, UOp-9-S, UOp-5-S, ULe-2-S ×2) con duración anómala (5 min 27 s frente a ~1 min). El
  filtro de salida usado no capturó los mensajes. Repetición solo de integración: 62/62; dos corridas completas
  siguientes: **230/230** (59 s y 1 min 5 s). Mismo patrón que la inestabilidad ya registrada en el incremento 5
  (posible carga de PostgreSQL local al crear bases temporales tras una compilación completa). **Se mantiene abierta**:
  si se repite, capturar la salida completa (`dotnet test … | Out-File`) antes de volver a ejecutar.

## Actualización de recursos reales y correcciones funcionales (2026-12-05)

- **Recursos:** paquete de la autora copiado a `datos-demostracion/` tras respaldar los sustituidos en
  `respaldos/datos-demostracion-2026-12-05/` (no se borraron imágenes ni ejecuciones). `ULe-4-S/alcance.json` se activó
  desde `alcance.propuesto.json` + URLs de `referencias-apoyo.json` (el anterior era de Flota, producto incorrecto para
  Learnability); las evaluaciones iniciadas solo cambian con «Actualizar alcance». Nuevos auxiliares:
  `UOp-5-S/monitoreo-propuesto.json`, `UOp-6-S/referencias.json`. Detalle: A-12, P-R1…P-R4, `datos-demostracion/LEEME.md`.
- **Productos:** `ProductoEvaluado` por subcaracterística (catálogo → DTO → selector). Prueba que exige que el `sistema`
  de cada alcance coincida con el producto de su subcaracterística.
- **ULe-1-G:** «Obtener funciones» (inventario preconfigurado, sin SRS/IA; extracción simulada pasa a opcional y
  plegada); tercera respuesta `NoNecesaria` excluida de B (solo ULe-1-G; UAp-1-G la rechaza); ficha y resultado la
  muestran. Aviso «Datos de demostración» solo con inventarios sintéticos.
- **UAp-1-G:** «Cargar funciones candidatas» (sigue exigiendo SRS confirmado).
- **ULe-2-S:** recursos nuevos (46 candidatos: 12/16/18); la detección local ya deduplicaba por nombre + sección.
- **ULe-4-S:** ayuda = enlace de soporte por tarea (pestaña nueva) o captura real; abrirla registra «Con ayuda»
  (dominio); sin vista duplicada del participante; pasos plegados; enlaces al sistema y soporte.
- **UOp-5-S:** «Cargar funciones propuestas» (idempotente, sin respuestas). **UOp-6-S:** «Consultar manual» por tarea y
  aviso de maquetas. **UOp-7-S:** seleccionar una estructura la resalta en la captura (lado a lado). **UOp-9-S:**
  indicación de quién responde.
- **Visual:** nombres visibles en español (catálogo, introducciones, fichas, OpenAPI); componente común
  `Shared/MetricResult.razor` (título + código ISO y nombre técnico, variables, resultado, fórmula con sustitución,
  estado Evaluada / No aplicable / Pendiente) aplicado a los 10 flujos. Las fichas y la navegación de cada flujo se
  conservan en sus barras de acciones existentes.
- **Resultados reales:** `dotnet build` 0 errores (3 AD0001 conocidas, D-34); `dotnet test` **235/235** (tres corridas completas; una corrida intermedia tuvo 1 fallo esperado: la prueba antigua que exigía inventarios sintéticos, ya sustituida).
  Nuevas regresiones: precarga ULe-1-G sin SRS + independencia de UAp-1-G + tercera respuesta (A/B, B = 0, ficha) +
  rechazo en UAp-1-G; registro automático de ayuda (unidad e integración) y enlaces http(s) del alcance; precarga UOp-5-S
  sin duplicados ni respuestas; recursos reales sin respuestas precargadas, candidatos ULe-2-S sin duplicados y producto
  por subcaracterística. La actualización controlada de alcance ya tenía regresión (ULe-4-S y demás).
- **Navegador:** ejecución de re-prueba `01a24571-0052-7caf-8519-d9d65794a0fd`: ULe-4-S (ayuda → «Con ayuda», «Sin ayuda»
  deshabilitado), ULe-1-G (6 funciones sin SRS; resultado 4/5 = 80 % con una excluida), UOp-5-S (botón con 4
  propuestas, sin pulsar), UOp-7-S (resaltado). No se modificaron evaluaciones de otras ejecuciones.

## Recursos V3 y correcciones (2026-12-05)

- Integrados: ayudas por paso de ULe-4-S, ocho tareas de UOp-6-S (maquetas retiradas a `respaldos/datos-demostracion-2026-12-05-v3/`), SRS de referencia descargable para UAp-1-G y ULe-1-G (A-13). Los alcances de UOp-4-S, UOp-5-S y UOp-9-S del paquete coinciden con los ya instalados.
- Verificación: `dotnet build` 0 errores (avisos AD0001 conocidos, D-34); `dotnet test` **238/238**.
- Navegador (ejecución `01a245e8-bc07-7ba5-bdcf-2755657c06f7`): carga de 6 funciones en UAp-1-G sin adjuntar y descarga del SRS (200, 46 080 bytes); UOp-6-S sin imágenes y 8 enlaces de procedimiento; ULe-4-S muestra ayuda con captura web en T02 paso 1, registra «Con ayuda», bloquea «Sin ayuda» y persiste al recargar.
- No verificado: contenido de los manuales enlazados, flujo completo en Plazafer QA, visor del SRS .docx en navegador.
- Pendientes: P-R1…P-R7.

## Correcciones de QA — ULe-2-S y ULe-4-S (2026-12-05)

- **ULe-2-S, «0 de 0»**: el alcance declaraba las 3 pantallas con frecuencia y criticidad «Media» y la regla del prototipo L_M2 solo importa pantallas priorizadas, con entrada de datos y frecuencia y criticidad altas, sin avisar. Por decisión de la autora se marcaron «Alta» (asignadas para la demostración, no medidas). La regla no cambió. Un alcance sin pantallas evaluables ahora produce un error explicativo y no reemplaza nada.
- **ULe-4-S, ayudas**: se usaban textos genéricos sin imagen específica y mostrar la ayuda marcaba «Con ayuda». Ahora usa `ayudas-por-paso.json` (22 pasos, 20 imágenes; las 8 externas se descargaron sin faltantes) y un diálogo interno por paso (A-14).
- **Evaluaciones existentes**: no se modificaron. En ULe-2-S sin pantallas hay que pulsar «Importar alcance»; en ULe-4-S, «Actualizar alcance» reemplaza el registro de esa métrica.
- **Verificación**: compilación con 0 errores y 3 advertencias AD0001 conocidas; 241/241 pruebas; recorrido en navegador de ambas métricas (ULe-2-S: 3 pantallas, 46 campos; ULe-4-S: 4 tareas, 22 pasos, imágenes con HTTP 200, ampliación y persistencia tras recargar).

## Ajuste de ULe-2-S — etapa única (2026-12-05)

- Precarga reducida a Nueva venta (12) y Nueva compra (16): 2 pantallas, 28 campos. Guía de remisión retirada (copia en `respaldos/datos-demostracion-2026-12-05-ule2/`).
- Etapas: Inventario → Verificación → Resultados (A-15). X = A / B sin cambios de fórmula.
- Evaluaciones existentes: no se eliminan; sus respuestas anteriores se leen en la etapa única. Conservan su inventario hasta «Actualizar alcance», que reemplaza el registro de esa métrica.
- Compilación: 0 errores, 3 advertencias AD0001 conocidas. Pruebas: 242/242.

## Incremento 7 — métricas restantes con prototipo (2026-12-05)

- **Implementadas** (prototipo → .NET): UAp-2-S Cobertura de demostraciones, UAp-3-S Claridad de los puntos de entrada, ULe-3-S Comprensibilidad de los mensajes de error, UOp-1-G Consistencia operativa, UOp-2-G Claridad de los mensajes, UIn-1-S Estética de la interfaz. Total: **16 implementadas**.
- **UOp-3-S** (Personalización funcional): sin prototipo; visible en el catálogo como «Pendiente · sin prototipo», no implementada.
- Diseño: un motor de revisión priorizada (Dominio `EvaluacionRevisionPriorizada`) compartido por UAp-2-S, UAp-3-S, ULe-3-S y UOp-2-G, con los textos y las reglas literales de cada prototipo; dominios propios para UOp-1-G (X = 1 − A / B, cada tarea inconsistente cuenta una vez) y UIn-1-S (puntaje sin redondear ≥ umbral). Recursos en `datos-demostracion/` (ver LEEME). Catálogo `2026.12-inc7`.
- **Compilación**: 0 errores, 0 advertencias. **Pruebas**: 254/254 (incluye `Incremento7Pruebas` e `Incremento7ApiPruebas` con los datos reales).
- **Navegador** (ejecución `01a2467c-9bcc-743c-96b6-9c4a77ec0129`, 17 métricas seleccionadas):

  | Métrica | Resultado del recorrido |
  |---|---|
  | UAp-2-S | 24 tareas → 12 priorizadas; manual en pestaña nueva; A = 4, B = 8, X = 0.500 |
  | UAp-3-S | 4 páginas; la captura solo se ofrece con «Sí»; X = 3 / 4 = 0.750 |
  | ULe-3-S | 745 errores candidatos → 12; «No es posible» sin justificación bloquea el resultado; X = 4 / 12 = 0.333 |
  | UOp-2-G | 166 textos recuperados → 12, 2 con pregunta de instrucción; X = 8 / 12 = 0.667 |
  | UOp-1-G | agrupación por tipo (2 grupos); las 61 capturas cargan; X = 1 − 1 / 6 = 0.833 |
  | UIn-1-S | 5 capturas; consulta CALISTA simulada; rigor B ≥ 5.00; X = 0 / 5 = 0.000 |

  En todas las métricas, la ficha, el CSV y el JSON responden HTTP 200 con los nombres de archivo del prototipo. Panel: 6/16; las demás métricas siguen pendientes, por lo que el aislamiento se mantiene.
- **Incidencias corregidas**: la sustitución de la fórmula repetía el valor («= 0.500 = 0.500») en los flujos nuevos; el enlace a `KEM.Web.styles.css` (no hay CSS aislado) producía un 404 en la consola; el nombre visible de UOp-3-S estaba en inglés.
- **Pendientes**: P-I7-01, P-I7-02 y P-I7-03 en `PENDIENTES_METODOLOGICOS.md`. P-R7 queda resuelto.

## UOp-3-S — Personalización funcional (2026.12-inc8, 2026-12-05)

- **Implementada** a partir de `Prototipo_KEM/Operability/UOp-3-S_Functional_Customizability.html`. El ID UOp-3-S (Functional customizability) está verificado en ISO/IEC 25023:2016. Producto: SIGES – Flota Vehicular. Catálogo `2026.12-inc8`: **17 de 17 métricas con prototipo e implementadas**.
- **Reutilización**: usa el motor de revisión priorizada del incremento 7. Se añadieron tres reglas opcionales, desactivadas por defecto, por lo que las métricas anteriores no cambian:
  - la observación se admite salvo con «No necesita»;
  - la captura solo se admite con «Se puede»;
  - se pueden añadir funciones.
- **Lo propio de UOp-3-S**: la dirección del ambiente (`safeBase` del prototipo), que «Nueva evaluación» conserva. Flujo `FlujoUOp3S.razor`; procedimiento `ProcedimientoPersonalizacionFuncional`.
- **Recursos**: 6 funciones y 2 capturas extraídas por script (SHA-256 verificado) en `datos-demostracion/UOp-3-S/`. No se usó IA ni datos sintéticos.
- **Compilación**: 0 errores y 3 advertencias AD0001 conocidas (D-34). **Pruebas**: **259/259**. Incluyen `UOp3SApiPruebas` con los datos reales y la regla de dominio en `Incremento7Pruebas`. Se actualizaron las pruebas que suponían UOp-3-S sin prototipo.
- **Navegador** (ejecución `01a2467c-9bcc-743c-96b6-9c4a77ec0129`):
  - Indicaciones literales.
  - Enlace de inicio de sesión en Flota.
  - «+ Añadir función»: rechaza un nombre repetido y añade una función nueva (7 de 7).
  - Enlaces «Abrir Parámetros» y «Ver función afectada».
  - Ayuda de C01 con sus 2 capturas, ampliables, y enlace al manual.
  - Reglas de observación y captura por respuesta.
  - Captura pegada sintética guardada.
  - Resultado A = 3, B = 5, X = 0.600 (2 excluidas).
  - Ficha, CSV y JSON responden HTTP 200 (`KEM_UOp-3-S_Flota.*`).
  - Panel: 17 seleccionadas, 17 disponibles, 0 no implementadas, 7/17 evaluadas. Las seis métricas evaluadas antes conservan su resultado.
- **Verificación de las 17 métricas**: cada una se recorrió en el navegador en su incremento (ver secciones anteriores; incremento 7 y UOp-3-S en esta ejecución). En esta sesión solo se repitió el recorrido de las 7 métricas de los incrementos 7–8; las 10 anteriores se comprobaron aquí solo como «Implementada» en el panel y en las pruebas automáticas.
- **Pendiente**: P-I8-01. No se avanzó a la consolidación de resultados ni a otras fases.

## Integración de módulos — Accesibilidad y Protección contra errores (fase 1, 2026-12-05)
Autorizada por el usuario. Detalle en `modulos/LEEME.md`.
- Copiados a `modulos/Accesibilidad` y `modulos/ProteccionErrores` desde `ISO25010-Usability-Evaluation-Model` (sin
  `bin/`, `obj/` ni bases de datos). Los originales no se modificaron.
- Protección contra errores: `net8.0` → `net10.0`; paquetes EF Core 10.0.15, PdfPig 0.1.16, OpenXml 3.5.1; puerto 5070.
- `KEM.sln`: 7 proyectos nuevos en la carpeta de solución `modulos`. El núcleo KEM no referencia a los módulos.
- `KEM.Web`: componente `Layout/ModulosIntegrados.razor` (enlaces de `Modulos:*:Url`, se omite si no hay URL).
- `scripts/kem.ps1`: acciones `acc-api`, `acc-web`, `errores`, `todo`; si falta el SDK local usa el `dotnet` del PATH
  con una advertencia.
- Catálogo KEM sin cambios (cuatro subcaracterísticas); los módulos no entran en la consolidación.

| Comando | Resultado |
|---|---|
| `dotnet build KEM.sln --no-incremental` | **0 errores**, 4 advertencias previas (3 AD0001 de KEM.Api, 1 xUnit2029 de Accesibilidad) |
| `dotnet test KEM.sln` | Accesibilidad **397/397**; KEM **181 superadas, 78 con error**: las 78 son pruebas de integración que exigen PostgreSQL (no hay `ConnectionStrings__Kem` ni `.postgres` en este equipo). Idéntico a la línea base tomada antes de integrar. |
| Arranque | Accesibilidad API 5062 (Swagger 200, `/evaluaciones` 200) · Web 5080 (200) · Protección 5070 (200; crear, pasos, errores, Q1–Q6, `calcular` UEp, reporte y borrado verificados) · KEM.Web 5190 (200, menú «MÓDULOS INTEGRADOS» con ambos enlaces) |
| Pendiente | Repetir `dotnet test` con PostgreSQL en marcha; extracción con Groq no probada (requiere clave). |

## Módulos en PostgreSQL (fase 1b, 2026-12-05)
Autorizado por el usuario. Detalle en `modulos/LEEME.md` § PostgreSQL.
- Accesibilidad: proveedor `PostgreSql` (Npgsql 10.0.4) y conversión UTC de fechas solo con PostgreSQL.
- Protección contra errores: proveedor configurable; fechas locales guardadas en UTC y devueltas en hora local.
- User secrets propios de las copias (`kem-modulo-accesibilidad`, `kem-modulo-proteccion-errores`).
- `scripts/kem.ps1`: `pg-modulos [-Puerto] [-Administrador] [-IncluirKem]` y `modulos-sqlite`.

| Verificación | Resultado |
|---|---|
| Build | 0 errores |
| `dotnet test` con SQLite (sin user secrets) | Accesibilidad 397/397 · KEM 181 + 78 que exigen PostgreSQL (igual que la línea base) |
| `pg-modulos -IncluirKem` contra un PostgreSQL 18 **temporal** (puerto 5499, creado y borrado para la prueba) | Crea roles y bases; segunda ejecución idempotente (conserva bases, no cambia la conexión de KEM) |
| `dotnet test` con KEM y módulos en ese PostgreSQL | **KEM 259/259** · **Accesibilidad 397/397** (sus pruebas siguen en SQLite) |
| Protección sobre PostgreSQL | Crear, pasos, errores, Q1–Q6, criticidad, calcular UEp, listado, reporte, estado, borrar: OK; fechas en hora local |
| Accesibilidad sobre PostgreSQL | Crear, importar fixture, editar, alta manual, idiomas, 72 respuestas, resultados (X21 0,6667; X22 0,5; índice 58,33 %), reporte: OK; Web 5080 muestra los resultados |
| Vuelta a SQLite | Protección arranca y guarda en `evaluaciones.db` sin configuración |
| Limpieza | Clúster temporal y user secrets de prueba eliminados; servicios PostgreSQL 17/18 del equipo sin tocar |
| Compatibilidad con PostgreSQL 17.4 (servidor elegido por el usuario: puerto 5432) | Clúster 17.4 temporal: `pg-modulos -IncluirKem` OK; **KEM 259/259**, **Accesibilidad 397/397**; KEM API (migraciones, `/health`, catálogo), KEM Web, Accesibilidad API/Web y Protección arrancan y responden 200; flujos de los módulos OK. Clúster y user secrets de prueba eliminados. |
| Pendiente | Ejecutar `pg-modulos` contra el servidor definitivo (requiere la contraseña del administrador) |

## Incremento 9 — Integración con la fase previa (Framework) (2026-12-05)
Autorizado por el usuario: KEM solo ejecuta la fase «Evaluar»; proyecto, subcaracterísticas y medidas llegan de Framework.
Decisiones: Framework (backend) envía los datos y KEM devuelve la URL; Framework consulta los resultados; solo software
completo; KEM crea la evaluación en los módulos Accesibilidad y Protección contra errores. Contrato y guía para el
despliegue en `docs/INTEGRACION_FRAMEWORK.md`. Framework y Framework-front **no se modificaron**.

- Dominio: `Integracion/VinculoIntegracion.cs` (vínculo y clasificación de medidas por ID ISO/IEC 25023). Catálogo de 4
  subcaracterísticas sin cambios.
- Aplicación: `ServicioIntegracion` (iniciar/reabrir idempotente, vínculo, resultados por medida y promedio por
  subcaracterística sin ponderar), puertos `IRepositorioVinculosIntegracion`, `IModuloAccesibilidad`,
  `IModuloProteccionErrores`; `IProcedimientoMetrica.ObtenerResultadoAsync` (solo lectura).
- Infraestructura: tabla `VinculosIntegracion` (migración aditiva `IntegracionFasePrevia`), adaptadores HTTP a los módulos
  (sin dependencias nuevas; solo endpoints que no modifican: crear evaluación, `/resultados`, `/reporte`).
- API: `/api/v1/integracion/evaluaciones` (POST, GET, GET resultados) con cabecera `X-Kem-Clave` (clave solo en user
  secrets / `Kem__Integracion__Clave`; sin clave → 503) y `GET /api/v1/ejecuciones/{id}/vinculo`.
- Web: el panel muestra «Evaluación recibida de {sistema} · #{id}» y enlaces a las evaluaciones de los módulos.

| Verificación | Resultado |
|---|---|
| `dotnet build KEM.sln` | **0 errores, 0 advertencias** (las AD0001 de KEM.Api ya existían y no aparecen en compilación incremental) |
| `dotnet test KEM.sln` sobre PostgreSQL 17 **temporal** (puerto 5499, creado y borrado) | **KEM 268/268** (9 pruebas nuevas de integración con módulos falsos) · **Accesibilidad 397/397** |
| Punta a punta con módulos reales (Accesibilidad API 5062 y Protección 5070 sobre el PostgreSQL temporal) | Sin clave 401; primer POST 201 con evaluaciones creadas en ambos módulos y URLs; segundo POST 200 (misma ejecución, sin duplicar en módulos); resultados 200 con estados «Pendiente»; KEM.Web 5190 muestra el bloque de origen y los enlaces |
| Corrección durante la prueba | UAc-2-S salía «NoAplicable» en una evaluación de Accesibilidad recién creada; ahora queda «Pendiente» hasta que el módulo tenga datos (prueba añadida) |
| Limpieza | Clúster temporal, contraseña temporal y logs eliminados; servicios PostgreSQL 17/18 del equipo sin tocar |
| Pendiente | Configurar `Kem:Integracion:Clave` en el servidor; aplicar la migración (KEM.Api la aplica al arrancar); cableado en Framework/Framework-front al desplegar (guía § 4) |

### Incremento 9 · Modo conectado: KEM solo evalúa (2026-12-05)
Pedido del usuario: con Framework conectado no se necesitan los pasos de crear proyecto ni seleccionar medidas; la
evaluación queda igual. Detalle en `docs/INTEGRACION_FRAMEWORK.md` § 0.
- Conectado = `Kem:Integracion:Clave` configurada (`Kem:CreacionManual` lo fuerza). API: crear ejecución → 403;
  `PUT …/seleccion` de una evaluación recibida → 403 (siempre). Error nuevo `OperacionNoPermitida` → ProblemDetails 403.
- `urlRetorno` en el contrato (validada: absoluta http/https, sin credenciales, ≤ 500) + predeterminada configurable;
  migración aditiva `IntegracionUrlRetorno`.
- Web: portada «Evaluaciones recibidas» (`Inicio.razor`; sin conexión muestra la selección de siempre), paso 1 «Proyecto y
  medidas» bloqueado, panel con «Volver a Framework» y aviso de evaluación completada, selección de una evaluación
  recibida → redirige al panel, «Reanudar» marca las recibidas. Pantallas de medida, cálculos y módulos sin cambios.

| Verificación | Resultado |
|---|---|
| Build | 0 errores |
| `dotnet test` (PostgreSQL 17 temporal, puerto 5499, creado y borrado) | **KEM 279/279** (11 nuevas: modo, 403, URL de retorno, lista de recibidas) · **Accesibilidad 397/397** (sin cambios de código; `--no-build` porque su API estaba abierta) |
| Revisión visual (instancias aparte en 5181/5191 y 5182/5192) | Conectado: portada de recibidas, paso 1 bloqueado, «Volver a Framework», `/seleccion` → panel, creación manual 403, pantalla UOp-8-S intacta. Sin conexión: portada = selección de siempre; recibidas marcadas «Recibida» sin botón «Selección» |
| Nota | KEM.Api/Web y los módulos del usuario estaban en ejecución (5180/5190/5062/5070/5080): no se cerraron; se compiló en una carpeta aparte (`.verif`, borrada). Al reiniciarlos toman los cambios y KEM.Api aplica la migración nueva. |

### Incremento 9 · Framework conectado a KEM (2026-12-05)
Pedido del usuario («Sí, impleméntalas»): en Framework, abrir en KEM, traer resultados y redirigir «Evaluar». Detalle en
`docs/INTEGRACION_FRAMEWORK.md` § 4. Sin cambios de código en KEM; sin commits en ningún repositorio.

| Verificación | Resultado |
|---|---|
| Framework build | 0 errores, sin advertencias en los archivos nuevos |
| Framework `dotnet test` (PostgreSQL 17 temporal en 55432, creado y borrado) | **798/800**. 24 nuevas pasan (19 unitarias: reglas de importación y cliente HTTP; 5 contra la base: abrir, rechazos, importar una vez, reaperturas, «no aplica»). Las 2 que fallan (`ReportEmissionTests`) fallan igual en una copia limpia del último commit: no las causa la integración |
| Framework-front `ng build` / `ng test` | Compila · **119/119** |
| Contrato real (KEM.Api aparte en 5181 con base y clave temporales, borrados) | Abrir crea la evaluación y devuelve la URL del panel en 5190; volver a abrir la reabre (misma URL); IDs desconocidos ignorados con advertencia; sincronizar con medidas pendientes no escribe; clave errónea → 401 con mensaje claro |
| No verificado | Importación de una medida evaluada contra un KEM real (cubierta con datos simulados del contrato); flujo completo en el navegador con Framework en ejecución |

### Incremento 9 · Resultados de KEM en el análisis y el informe de Framework (2026-12-05)
Pedido del usuario («Sí, extiéndelo»): que el análisis, la calificación y el informe de Framework muestren los resultados de
Capacidad de interacción. Detalle en `docs/INTEGRACION_FRAMEWORK.md` § 4.3. Sin cambios en KEM; sin commits.

| Verificación | Resultado |
|---|---|
| Framework `dotnet test` (PostgreSQL 17 temporal en 55432, creado y borrado) | **811/813**. 8 nuevas pasan (resultado vigente, textos del catálogo, análisis con Q = 0,705 y «NO CUMPLE» por no compensación, informe sin textos de Seguridad y sin textos faltantes). Las 2 que fallan (`ReportEmissionTests`) son las mismas que fallan en el último commit. Se actualizó `ReportCharacteristicsTests` (antes exigía «solo Seguridad») |
| Framework-front `ng build` / `ng test` | Compila · **119/119** |
| No verificado | Revisión visual del panel «Evaluar en KEM» y del dashboard con Framework en ejecución; los textos nuevos del catálogo del informe son borrador y conviene validarlos con el equipo |
