# Integración con la fase previa (Framework) — Incremento 9

KEM **solo ejecuta la fase «Evaluar»**. El proyecto, las subcaracterísticas y las medidas se definen en el sistema previo:

- backend `C:\Users\jxxzz\source\repos\Framework` (.NET, JWT, PostgreSQL)
- frontend `C:\Users\jxxzz\source\Front\Framework-front` (Angular 18)

Cuando el usuario pulsa **«Evaluar»** en Framework, se abre KEM con la evaluación ya preparada. KEM no modifica Framework: el
cableado del lado de Framework (sección 4) lo hace la autora al desplegar.

Decisiones confirmadas:

| Tema | Decisión |
|---|---|
| Cómo llegan los datos | El **backend** de Framework hace `POST` a KEM; KEM crea (o reabre) la ejecución y devuelve la URL; el front redirige. |
| Resultados | Framework **consulta** a KEM (`GET …/resultados`) cuando lo necesite. |
| Modo de medición | Solo **software completo**: una ejecución KEM por evaluación de Framework (sin componentes). |
| Accesibilidad y Protección contra errores | KEM **crea la evaluación en cada módulo** automáticamente y enlaza a ella desde el panel. |
| IA | Sin cambios: KEM sigue simulado; los módulos siguen usando Groq si lo tenían configurado. |
| Pasos de KEM | **Conectado**, KEM no crea proyectos ni selecciona medidas: eso se hace en Framework. La evaluación de cada medida no cambia. |

## 0. Modo conectado (KEM solo evalúa)

KEM está **conectado** cuando `Kem:Integracion:Clave` está configurada. En ese modo:

| Antes (sin conexión) | Conectado |
|---|---|
| Portada «/» = Contexto y selección (crear proyecto, elegir subcaracterísticas y medidas) | Portada «/» = **Evaluaciones recibidas** (proyecto, origen `Framework · #id`, evaluador, progreso, «Comenzar / Continuar / Ver panel») |
| Paso 1 «Contexto y selección» navegable | Paso 1 «Proyecto y medidas» bloqueado: *Definidos en Framework* |
| Panel con «Modificar selección» | Panel con **«Volver a Framework»** y aviso de evaluación completada al terminar |
| `POST /api/v1/ejecuciones` crea ejecuciones | **403**: las evaluaciones se inician desde Framework |

En cualquier modo, la selección de una evaluación **recibida** no se modifica en KEM (`PUT …/seleccion` → **403**; abrir
`/ejecuciones/{id}/seleccion` redirige al panel). Para cambiar medidas: modificarlas en Framework y volver a pulsar
«Evaluar» (el `POST` es idempotente y conserva el avance).

La pantalla de cada medida, sus cálculos, el panel y los módulos **no cambian**.

`Kem:CreacionManual` (true/false) fuerza el modo; sin ese valor rige la regla anterior. Para trabajar sin Framework
(pruebas, demostraciones): `Kem:CreacionManual=true` o quitar la clave.

## 1. Flujo

```
Framework-front ──(clic «Evaluar»)──▶ Framework API ──POST /api/v1/integracion/evaluaciones──▶ KEM.Api
                                                       ◀── { urlEvaluacion, ejecucionId, modulos… } ──
Framework-front ◀── urlEvaluacion ──┘
     └─ window.location.href = urlEvaluacion  ──▶  KEM.Web /ejecuciones/{id}/panel
                                                    ├─ medidas del núcleo (UAp, ULe, UOp, UIn)
                                                    ├─ enlace a la evaluación del módulo Accesibilidad (UAc-1-G, UAc-2-S)
                                                    └─ enlace a la evaluación del módulo Protección contra errores (UEp-*)
Framework API ──GET …/resultados──▶ KEM.Api  (A, B, X por medida + promedio por subcaracterística)
```

Las medidas se identifican con el **ID ISO/IEC 25023:2016** (p. ej. `ULe-1-G`), el mismo que Framework guarda en
`Metric.IsoCode`, así que no hay tabla de equivalencias.

| Prefijo | Dónde se ejecuta |
|---|---|
| `UAp`, `ULe`, `UOp`, `UIn` | Núcleo KEM (catálogo de las 4 subcaracterísticas ISO/IEC 25010:2011). Solo se seleccionan las IDs que existen en el catálogo. |
| `UAc-1-G`, `UAc-2-S` | Módulo Accesibilidad (`modulos/Accesibilidad`, API 5062 / Web 5080). |
| `UEp-1-G`, `UEp-2-S`, `UEp-3-S` | Módulo Protección contra errores (`modulos/ProteccionErrores`, 5070). |
| Cualquier otra | Se informa en `metricasIgnoradas` y no se ejecuta. |

## 2. Seguridad

- Todas las rutas `/api/v1/integracion/*` exigen la cabecera **`X-Kem-Clave`**. KEM la compara (en tiempo constante) con
  `Kem:Integracion:Clave`.
- La clave **no** va en `appsettings.json` ni en el repositorio. En KEM.Api:
  `dotnet user-secrets set "Kem:Integracion:Clave" "<valor>" --id kem-ejecucion-api` o la variable de entorno
  `Kem__Integracion__Clave`. En Framework, guárdala igual (user secrets o variable de entorno).
- Sin clave configurada, KEM responde **503** («Integración no configurada»); con clave errónea o ausente, **401**.
- La llamada es **servidor a servidor**: la clave nunca debe llegar al navegador (por eso el front no llama a KEM directamente).

## 3. Contrato v1

### 3.1 `POST /api/v1/integracion/evaluaciones`

Idempotente por `(sistemaOrigen, evaluacionExternaId)`: repetir el pedido devuelve la misma ejecución (**200**), actualiza
la selección y **reintenta** crear las evaluaciones de módulos que hubieran fallado. La primera vez responde **201**.

```json
{
  "sistemaOrigen": "Framework",
  "evaluacionExternaId": "42",
  "productoSoftware": "SIGES – Flota Vehicular",
  "descripcion": "Descripción del proyecto (se recorta a 1000 caracteres, con advertencia)",
  "evaluador": "Nombre de la evaluadora",
  "metricas": ["UAp-1-G", "ULe-1-G", "UOp-8-S", "UEp-1-G", "UAc-1-G", "UAc-2-S"],
  "accesibilidad": { "nivelObjetivo": "Medio", "perfiles": ["Visual", "Fisica", "AuditivaHabla", "Cognitiva"] },
  "urlRetorno": "https://framework.midominio/projects/42"
}
```

- `metricas`: 1–100 IDs. Si ninguna es ejecutable → **422**.
- `accesibilidad` (opcional): `nivelObjetivo` ∈ `MuyAlto | Alto | Medio | Basico`; `perfiles` ⊂
  `Visual | Fisica | AuditivaHabla | Cognitiva`. Si falta, se usan `Kem:Integracion:NivelObjetivoAccesibilidad` y
  `Kem:Integracion:PerfilesAccesibilidad` (y se avisa en `advertencias`). Un valor inválido → **422**.
- Si la nueva selección excluiría medidas del núcleo que ya tienen avance, KEM **las conserva** y lo avisa (no se pierde trabajo).
- `urlRetorno` (opcional): página de Framework a la que vuelve el evaluador con **«Volver a Framework»**. Absoluta, `http`
  o `https`, sin usuario/contraseña, máx. 500 caracteres; otra cosa → **422**. Un pedido sin `urlRetorno` conserva la
  anterior. Si nunca se envía, se usa `Kem:Integracion:UrlRetornoPredeterminada` (si está configurada).

Respuesta:

```json
{
  "versionContrato": "v1",
  "sistemaOrigen": "Framework",
  "evaluacionExternaId": "42",
  "ejecucionId": "0193…",
  "creada": true,
  "urlEvaluacion": "http://localhost:5190/ejecuciones/0193…/panel",
  "metricasKem": ["UAp-1-G", "ULe-1-G", "UOp-8-S"],
  "modulos": [
    { "modulo": "Accesibilidad", "metricas": ["UAc-1-G", "UAc-2-S"], "estado": "Vinculado", "evaluacionId": "8f0c…", "url": "http://localhost:5080/evaluaciones/8f0c…" },
    { "modulo": "ProteccionErrores", "metricas": ["UEp-1-G"], "estado": "Vinculado", "evaluacionId": "7", "url": "http://localhost:5070/#/eval/7" }
  ],
  "metricasIgnoradas": [],
  "advertencias": []
}
```

`estado` de un módulo: `Vinculado` (evaluación creada) o `Pendiente` (módulo caído o sin configurar; se reintenta en el
siguiente `POST`). Un módulo caído **no** impide abrir KEM.

### 3.2 `GET /api/v1/integracion/evaluaciones/{sistemaOrigen}/{evaluacionExternaId}`

Devuelve lo mismo que el `POST` (sin crear nada). **404** si no existe. Útil para volver a obtener la URL.

### 3.3 `GET /api/v1/integracion/evaluaciones/{sistemaOrigen}/{evaluacionExternaId}/resultados`

```json
{
  "versionContrato": "v1",
  "completa": false,
  "metricas": [
    { "metricaId": "ULe-1-G", "subcaracteristica": "ULe", "fuente": "Kem", "estado": "Evaluada", "a": 8, "b": 10, "x": 0.8, "formula": "X = A/B", "detalle": null },
    { "metricaId": "UEp-1-G", "subcaracteristica": "UEp", "fuente": "ProteccionErrores", "estado": "Pendiente", "a": null, "b": null, "x": null }
  ],
  "subcaracteristicas": [
    { "subcaracteristica": "ULe", "nombre": "Capacidad de aprendizaje", "seleccionadas": 1, "evaluadas": 1, "promedio": 0.8 }
  ],
  "advertencias": []
}
```

- `estado`: `Pendiente | EnProgreso | Evaluada | NoAplicable | NoImplementada | NoDisponible` (módulo sin respuesta).
- `x` en [0, 1], **sin normalizar ni ponderar** (KEM no calcula resultados ponderados globales).
- `promedio` por subcaracterística = media aritmética de las medidas **evaluadas**; pendientes y no aplicables no cuentan como cero.
- `completa` = todas las medidas pedidas están evaluadas o no aplicables.
- Accesibilidad: el resultado aparece cuando el módulo ya no tiene respuestas pendientes. Protección contra errores: cuando
  su evaluación está en estado `completada` (KEM lee `/reporte`, que no modifica nada).

### 3.4 Lecturas internas de KEM.Web (sin clave, no exponen resultados)

- `GET /api/v1/ejecuciones/{id}/vinculo`: origen externo, enlaces a módulos y `urlRetorno`; **204** si la ejecución se creó en KEM.
- `GET /api/v1/configuracion/modo`: `{ creacionManual, nombreFasePrevia, urlRetornoPredeterminada }`.
- `GET /api/v1/ejecuciones/recibidas?limite=50`: evaluaciones recibidas para la portada.

## 4. Implementación en Framework (2026-12-05)

Implementado en los repositorios de Framework (sin commits; ver `git status` en cada uno). La clave de KEM solo vive en el
backend de Framework; el front nunca llama a KEM.

### 4.1 Backend (`C:\Users\jxxzz\source\repos\Framework`)

| Archivo | Qué hace |
|---|---|
| `Framework/Services/Interaction/KemClient.cs` | `KemOptions` (sección `Kem`: `UrlApi`, `Clave`, `SistemaOrigen` = "Framework", `TimeoutSeconds`), DTO del contrato v1 y cliente HTTP tipado con la cabecera `X-Kem-Clave`. Todo fallo → `KemException` con mensaje claro (401 clave, 503 KEM sin clave, sin conexión, detalle del ProblemDetails de KEM). Nunca incluye la clave en mensajes. |
| `Framework/Services/Interaction/KemIntegrationService.cs` | **Abrir**: exige característica `U`, modelo de medición vigente y medición «Software completo»; envía los `Metric.IsoCode` de las asignaciones activas del alcance del sistema (`ComponentMetricSyncService.WhereActive`), producto, descripción, evaluador y `urlRetorno = {FrontendUrl}/projects?kemSync={id}`. **Sincronizar**: lee `…/resultados` y agrega filas `MetricEvaluationResult` (historial; nunca borra) solo si cambiaron respecto de la última fila de KEM. **Estado**: solo lectura. |
| `Framework/Controllers/InteractionKemController.cs` | `POST api/interaction/evaluations/{id}/kem` (abrir) y `POST …/kem/sync` con `ProjectAccess(ExecuteMeasurements, Stage = Execute)`; `GET …/kem` con `ProjectAccess(View)`. Errores: 400/404/409/503 propios, 422 si KEM rechaza la solicitud, 502 si KEM no responde. |
| `Framework/Program.cs`, `appsettings.json` | Registro de opciones, `AddHttpClient<IKemClient, KemClient>` y servicio. `appsettings.json` lleva `Kem.UrlApi` sin clave. |

Mapeo de resultados (KEM → `MetricEvaluationResult`):

| Estado KEM | Fila en Framework |
|---|---|
| `Evaluada` | `Completed`, `ValueA`/`ValueB` = A/B, `MeasuredValue` = X (4 decimales), `ResultPercentage` = X·100 limitado a 0–100, `FormulaText`, `ToolName` = "KEM", `ToolVersion` = "KEM contrato v1", `InputFieldsJson` con la ejecución de KEM y la fuente, `RawOutputJson` = medida de KEM, `VerificationStatus` = `NotRequired`. |
| `NoAplicable` | `Completed` con `ValueB` = 0 y sin X (convención de Framework para «no aplica»), con aviso. |
| `Pendiente`, `EnProgreso`, `NoImplementada`, `NoDisponible` | Nada; si la última fila de KEM estaba completada (KEM la reabrió) se agrega una fila `Pending`. |
| Medida de KEM que ya no está activa en Framework | No se importa; se informa como advertencia. |

Configurar la clave (la misma de KEM; no se imprime ni se guarda en el repositorio):

```powershell
dotnet user-secrets set "Kem:Clave" "<la misma clave de KEM>" --project C:\Users\jxxzz\source\repos\Framework\Framework
```

### 4.2 Front (`C:\Users\jxxzz\source\Front\Framework-front`)

| Archivo | Cambio |
|---|---|
| `core/infrastructure/api/kem-interaction.api.ts` | `KemInteractionApi`: `open`, `sync`, `status` contra el backend de Framework. |
| `core/utils/constants.util.ts` | `isInteractionCharacteristic(code)`. |
| `modules/projects/pages/projects-page/*` | «Evaluar» de un proyecto `U` abre KEM (botón con «Abriendo KEM…»); al volver con `?kemSync={id}` sincroniza una vez y limpia la URL; menú ⋯ → «Actualizar resultados de KEM». Avisos con `NotificationService` (403/409 los avisa el interceptor). |
| `modules/projects/pages/stages-page/*` | «Abrir» la etapa Ejecutar de un proyecto `U` también abre KEM. |

### 4.3 Análisis, dictamen e informe de Capacidad de interacción en Framework

Los resultados importados de KEM ya entran en el análisis, el dictamen y el informe de Framework.

| Pieza | Cambio |
|---|---|
| `Services/Analysis/InteractionMetricResults.cs` (nuevo) | Resultado vigente de una medida U = la última fila (de KEM): completada con X → cuenta; B = 0 sin X → «no aplicable» (fuera del promedio); pendiente/reabierta → sin resultado. Consolidado por medida: con un alcance, su X; con varios, suma de A y B y X recalculado con la fórmula (`1 − A/B` en UOp-1-G y UOp-8-S). |
| `Services/Analysis/EvaluationAnalysisService.cs` | `AnalysisInputs.CurrentResult` y `Consolidated` eligen el catálogo por código ISO (Seguridad o Capacidad de interacción). El cálculo de Q, la no compensación y el dictamen no cambian. |
| `Controllers/SecurityController.cs` (`GET …/results`) | Marca como vigente el último resultado de KEM y muestra la fuente «KEM» (lo usa el dashboard). |
| Informe (`ReportCharacteristics`, `ReportDataBuilder*`, `ReportViewModel.IsInteraction`, `report.html`) | Capacidad de interacción habilitada. Textos propios: qué se midió (KEM), fuentes de A (fórmula, A y B de cada medida), regla oficial y de consolidación, técnica «Evaluación en KEM», evidencias (ejecución de KEM y detalle), plan de remediación (X frente a los umbrales, con A y B). Sin menciones a Wapiti, Snyk, endpoints ni Revisión. |
| `Services/Mapping/ReportStaticTextCatalog.cs` | Significado de las 6 subcaracterísticas y «qué mide» de las 22 medidas U (borrador, como el resto del catálogo; versión `2026-12-05-borrador`), y la técnica KEM. Sin ellos la emisión del informe quedaba bloqueada. |

Front: en la etapa de ejecución, el paso «Medir» de un proyecto U es «Evaluar en KEM»
(`modules/security/components/kem-execution-panel`): estado en KEM (medidas con resultado / total), «Evaluar» o
«Continuar en KEM», «Traer resultados de KEM» y «Ver resultados». El dashboard titula el radar «Perfil de capacidad de
interacción» y la pestaña Informe ya no muestra el aviso de «solo Seguridad».

## 5. Configuración de KEM

`src/KEM.Api/appsettings.json` (sin secretos):

```json
"Kem": { "Integracion": { "UrlWeb": "http://localhost:5190", "NivelObjetivoAccesibilidad": "Medio",
                          "PerfilesAccesibilidad": ["Visual", "Fisica", "AuditivaHabla", "Cognitiva"] } },
"Modulos": { "TiempoEsperaSegundos": 10,
             "Accesibilidad": { "UrlApi": "http://localhost:5062", "UrlWeb": "http://localhost:5080" },
             "ProteccionErrores": { "Url": "http://localhost:5070" } }
```

Opcionales en `Kem:Integracion`: `NombreFasePrevia` (texto de los botones, por defecto «Framework»),
`UrlRetornoPredeterminada`. Opcional en `Kem`: `CreacionManual` (ver § 0).

En despliegue, `UrlWeb` y las URLs de módulos deben ser las públicas. Una URL vacía deja el módulo «no configurado»
(su evaluación queda `Pendiente` con advertencia).

Persistencia: tabla `VinculosIntegracion` (migraciones `IntegracionFasePrevia` e `IntegracionUrlRetorno`, ambas solo
agregan: tabla, columna `UrlRetorno` e índice por `ActualizadoEn`; clave `(SistemaOrigen, EvaluacionExternaId)`, índice
único por `EjecucionId`, borrado en cascada con la ejecución). KEM.Api las aplica al arrancar.
