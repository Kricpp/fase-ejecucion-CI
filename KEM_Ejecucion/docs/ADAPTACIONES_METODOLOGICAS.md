# Registro de adaptaciones metodológicas aprobadas

Cada adaptación modifica cómo se aplica una medida de ISO/IEC 25023:2016 en KEM respecto del prototipo o de la norma.
Solo se registran adaptaciones **aprobadas por la autora**. Los cálculos permanecen en el Dominio.

## A-01 · UAp-1-G (Description completeness) — funciones en lugar de escenarios de uso

| Campo | Valor |
|---|---|
| Métrica | UAp-1-G · Completitud de la descripción (prototipo AR_M1) |
| Aprobación | Autorización del incremento 3 (2026-12-04) |
| Cambio | La unidad evaluada pasa de **escenarios de uso** a **funciones**. El **SRS es el único documento fuente**. |
| Fórmula | X = A/B. **A** = funciones descritas suficientemente en el SRS; **B** = funciones existentes dentro del alcance. |
| Inventario | Configurable por precarga o importación; **no se limita** a las funciones encontradas en el SRS evaluado. |
| Se conserva de AR_M1 | Confirmación del SRS, visor, búsqueda, criterio de revisión, observaciones, validaciones, ficha y reinicio de la revisión al sustituir el SRS. |
| No se inventa | El criterio de revisión es el de AR_M1 con la palabra adaptada; no se añadieron criterios nuevos. |
| Estado | Implementada (v1). **Textos adaptados pendientes de validación final por la autora.** |

### Textos de AR_M1 adaptados (original → KEM)

| Ubicación | Original AR_M1 | Texto en KEM |
|---|---|---|
| Indicaciones · Objetivo | Medir qué proporción de los escenarios de uso existentes está descrita en el SRS. Resultado: X = A/B, donde A son los escenarios descritos y B los escenarios existentes evaluados. | Medir qué proporción de las funciones existentes está descrita en el SRS. Resultado: X = A/B, donde A son las funciones descritas y B las funciones existentes evaluadas. |
| Indicaciones · Quién evalúa | …contrastar sus escenarios de uso con el SRS. | …contrastar sus funciones con el SRS. |
| Indicaciones · Navegación 1–3 | …importa la lista de escenarios de uso… / Confirma qué escenarios existen… / …si describe cada escenario… | …importa la lista de funciones… / Confirma qué funciones existen… / …si describe cada función… |
| Preparar · lista | Lista de escenarios de uso | Lista de funciones |
| Preparar · ayuda | Pega un escenario de uso por línea, incluidos los que existen en el sistema pero no aparecen en el SRS. Cada escenario debe representar una tarea con un objetivo concreto. | Pega una función por línea, incluidas las que existen en el sistema pero no aparecen en el SRS. *(Se omitió la segunda frase, propia de escenarios: omisión **aprobada por la autora** en la autorización de los incrementos 4–6.)* |
| Verificar · descripción | Confirma si cada escenario de uso puede realizarse en el sistema… | Confirma si cada función puede realizarse en el sistema… |
| Verificar · pregunta | ¿Existe en el sistema el escenario X? | ¿Existe en el sistema la función X? |
| Revisar · pregunta | ¿El escenario de uso está descrito en el SRS? | ¿La función está descrita en el SRS? |
| Revisar · ayuda | …identificar el propósito del escenario… | …identificar el propósito de la función… |
| Revisar · opciones | Está descrito en el SRS / No está descrito en el SRS, pero debería estarlo | Está descrita en el SRS / No está descrita en el SRS, pero debería estarlo |
| Revisar · navegación | Escenario N de M · Escenario anterior · Siguiente escenario | Función N de M · Función anterior · Siguiente función |
| Edición | Editar escenario · Nombre del escenario de uso · Referencia del escenario en el SRS (opcional) · Guardar escenario | Editar función · Nombre de la función · Referencia de la función en el SRS (opcional) · Guardar función |
| Resultado | B · Escenarios de uso existentes · A · Escenarios descritos en el SRS · No hay escenarios de uso existentes para evaluar. El resultado no aplica. | B · Funciones existentes · A · Funciones descritas en el SRS · No hay funciones existentes para evaluar. El resultado no aplica. |
| Ficha | Fuente documental exclusiva: SRS. X = A/B. A: escenarios descritos en el SRS; B: escenarios existentes evaluados. | Igual con «funciones». |

## A-02 · ULe-1-G (User guidance completeness) — inventario inicial por extracción simulada

| Campo | Valor |
|---|---|
| Métrica | ULe-1-G · Completitud de la documentación de usuario (prototipo L_M1) |
| Cambio | Además de la importación manual del prototipo, el inventario inicial puede obtenerse de una **extracción simulada** desde un SRS de demostración (inventario configurado en `datos-demostracion/inventarios/ULe-1-G.json`). No se usa LLM ni se analiza el SRS. |
| Fórmula (confirmada) | X = A/B. **A** = funciones descritas suficientemente en la documentación de usuario y/o mecanismos de ayuda; **B** = funciones implementadas que requieren ser documentadas. |
| Estado | Implementada (v1) con datos **sintéticos**; se sustituirá por el inventario/extractor definitivo. |

## A-03 · ULe-1-G — documentación de usuario mediante repositorio web

| Campo | Valor |
|---|---|
| Métrica | ULe-1-G · Completitud de la documentación de usuario (prototipo L_M1) |
| Origen | Solicitud de la autora («Correcciones funcionales y retesting del incremento 3»). |
| Cambio | El prototipo L_M1 solo admite un archivo adjunto. KEM admite además la **modalidad enlace web**: en «Revisar documentación» se muestra el cuadro «Documentación de usuario» con el nombre y la URL, y el botón «Consultar documentación», que abre el repositorio en una pestaña nueva. Para la demostración de SIGES – Flota Vehicular la URL es `https://soporteflota.tsolperu.com/repositorio/` (configurable en `datos-demostracion/documentacion/ULe-1-G.json`). |
| Sin cambio | Fórmula X = A/B, criterios, categorías de respuesta, verificación y revisión. UAp-1-G mantiene el SRS como único documento (A-01). |
| Límites | No se construye un buscador para el repositorio; su contenido no se descarga, extrae ni envía a servicios externos. |
| Textos nuevos de interfaz | «Modalidad de la documentación de usuario», «Enlace web», «Archivo adjunto», «Nombre de la documentación», «URL de la documentación», «Guardar enlace» y la ayuda «KEM no descarga ni analiza el repositorio…». No existen en el prototipo; pendientes de validación por la autora (P-09). |

## A-04 · ULe-2-S (L_M2) — detección de etiquetas simulada e «Importar de IA» manual

| Campo | Valor |
|---|---|
| Métrica | ULe-2-S · Valores predeterminados de entrada (prototipo L_M2) |
| Prototipo | «Detectar etiquetas» ejecuta OCR en el navegador con Tesseract.js 5.1.1 descargado de un CDN (jsDelivr); «Extraer con IA» aparece solo si existe `window.KEMFieldExtractor`. |
| Cambio (técnico) | KEM no descarga código de terceros ni envía capturas a servicios externos: **«Detectar etiquetas» es una SIMULACIÓN** detrás del puerto `IDetectorCamposCaptura` (adaptador `DetectorCamposSimulado`, lee `datos-demostracion/ULe-2-S/deteccion-simulada.json`). La interfaz lo indica («Detección simulada con datos de demostración») y el aviso del resultado también. Un adaptador OCR real podrá sustituirlo sin tocar Dominio ni interfaz (requiere autorización). |
| Sin cambio | «Importar de IA» (pegado manual del JSON `[{name, group, box}]` con la instrucción literal del prototipo), «+ Campo» con marcado del recuadro, deduplicación por nombre + sección normalizados, filtro de alcance, etapas, fórmula X = A/B, «No aplica» con B = 0. |
| Persistencia | «Guardar HTML» del prototipo se sustituye por la persistencia automática en PostgreSQL; «Importar alcance» carga el alcance configurado en `datos-demostracion/ULe-2-S/alcance.json` (reinicio controlado de la métrica). |
| Estado | Adaptación técnica sin efecto en el cálculo; registrada para validación de la autora. |

## A-06 · ULe-4-S (L_M4) — persistencia y ficha

| Campo | Valor |
|---|---|
| Métrica | ULe-4-S · Interfaz autoexplicativa (prototipo L_M4) |
| Prototipo | Guarda el estado en `localStorage` del navegador y ofrece «Guardar ficha» (descarga `KEM_Interfaz_Autoexplicativa_Ficha.html`) y «Imprimir / PDF» (`window.print`). |
| Cambio (técnico) | El estado se persiste automáticamente en PostgreSQL por (ejecución, métrica) (D-31); la ficha HTML se genera en el servidor con el mismo nombre de archivo y solo cuando el registro está completo («Completa el registro de todos los pasos antes de calcular.»). «Imprimir / PDF» se conserva (`print`). |
| Sin cambio | Selección de tareas (priorizadas por defecto), confirmación de primera experiencia, vista del participante, «Necesito ayuda» (revela el primer paso sin registrar), «Mostrar ayuda de este paso», bloqueo de «Sin ayuda» tras consultar la ayuda, X = A/B con `toFixed(2)`, «Nueva evaluación» (selecciona todas las tareas). |
| Recursos | Tareas, pasos y capturas de apoyo son recursos reemplazables en `datos-demostracion/ULe-4-S/` (datos ilustrativos del prototipo, rotulados). |
| Estado | Adaptación técnica sin efecto en el cálculo; registrada para validación de la autora. |

## A-05 · UOp-4-S (M4) — unidad de evaluación «pantalla» (M-02) y persistencia

| Campo | Valor |
|---|---|
| Métrica | UOp-4-S · User interface customizability (prototipo M4) |
| Prototipo | Mide por **pantalla** (texto literal «Unidad de evaluación: pantalla.»); clasificación de 3 valores; CSV `KEM_User_Interface_Customizability_Ficha.csv`; «Guardar avance» (JSON/HTML) e «Importar inventario / avance» (JSON). |
| Diferencia con la norma | ISO/IEC 25023:2016 cuenta **elementos de interfaz** personalizables. El prototipo usa la pantalla: se **conserva** el método del prototipo (sin cambiar unidad ni fórmula) y M-02 sigue abierto. |
| Cambio (técnico) | Persistencia automática en PostgreSQL en lugar de «Guardar avance»/«Descargar HTML con avance»; «Importar inventario / avance» carga el inventario configurado en `datos-demostracion/UOp-4-S/` (reinicio controlado). El CSV se puede descargar con evaluación incompleta (X = «Pendiente»), como el prototipo. Capturas del evaluador PNG/JPG/WEBP/GIF ≤ 12 MB validadas por contenido; las maquetas SVG solo como recurso de demostración. |
| Estado | Pendiente de validación de la autora (M-02). |

## A-07 · UOp-5-S (M5) — persistencia y ficha PDF

| Campo | Valor |
|---|---|
| Métrica | UOp-5-S · Monitoreo del estado de funciones (prototipo M5) |
| Prototipo | `localStorage` («Guardado automático»), «Guardar avance» / «Cargar avance» (JSON `kem-monitoring-v1`), ficha PDF con generador propio en el navegador. |
| Cambio (técnico) | Persistencia automática en PostgreSQL por (ejecución, métrica); el menú «Opciones» conserva «Reiniciar respuestas» y «Nueva evaluación». El PDF se genera en el servidor con `GeneradorPdfFicha`, port en C# del mismo algoritmo (PDF 1.4, Helvetica WinAnsi, A4, anchos AFM, mismo contenido y textos), **sin bibliotecas nuevas** (T-03). |
| Sin cambio | Sin datos precargados, reglas del formulario, etapas, A/B/X y formato del resultado. |
| Estado | Adaptación técnica sin efecto en el cálculo; registrada para validación de la autora. |

## A-08 · UOp-6-S (M6) — persistencia e inventario previo

| Campo | Valor |
|---|---|
| Métrica | UOp-6-S · Capacidad de deshacer (prototipo M6) |
| Prototipo | `localStorage`, «Guardar» (HTML portable con la evaluación) y «Cargar inventario previo» mediante archivo JSON (`KEM.setScope`). |
| Cambio (técnico) | Persistencia automática en PostgreSQL por (ejecución, métrica). «Cargar inventario previo» recarga, con la misma confirmación del prototipo, el inventario configurado en `datos-demostracion/UOp-6-S/` (reemplazable sin recompilar; mismas reglas de `normalizeScope`). Las capturas son archivos PNG reemplazables, no Base64. |
| Sin cambio | Unidad (tarea priorizada), preguntas, reglas de la necesidad, A/B/X, B = 0 → «No aplica», formato del resultado y ficha HTML. |
| Estado | Adaptación técnica sin efecto en el cálculo; registrada para validación de la autora. |

## A-09 · UOp-7-S (M7) — persistencia y alcance

| Campo | Valor |
|---|---|
| Métrica | UOp-7-S · Understandable categorization of information (prototipo M7) |
| Prototipo | Estado en memoria; «Guardar HTML», «Guardar avance» (JSON) y «Cargar alcance» (archivo JSON con imágenes Base64). |
| Cambio (técnico) | Persistencia automática en PostgreSQL por (ejecución, métrica). «Cargar alcance» recarga, con la misma confirmación, el alcance configurado en `datos-demostracion/UOp-7-S/` (mismas reglas de `validate`); las capturas son archivos reemplazables, no Base64; las capturas que carga el evaluador se guardan como evidencias. Los campos obligatorios del formulario usan la validación nativa del navegador como el prototipo; la API responde «Completa los campos obligatorios.» si se omiten (texto técnico, sin equivalente en el prototipo). |
| Sin cambio | Unidad (estructura), preguntas, reinicios por edición, zona mínima 1 %, A/B/X, formato del resultado y ficha CSV. |
| Estado | Adaptación técnica sin efecto en el cálculo; registrada para validación de la autora. |

## A-10 · UOp-8-S (M8) — persistencia, alcance y reordenación accesible

| Campo | Valor |
|---|---|
| Métrica | UOp-8-S · Appearance consistency (prototipo M8) |
| Prototipo | Estado en memoria con inventario, grupos y marcas precargados; «Cargar inventario o avance» (JSON con capturas Base64); arrastre para agrupar y reordenar. |
| Cambio (técnico) | Persistencia automática en PostgreSQL por (ejecución, métrica). El inventario se lee de `datos-demostracion/UOp-8-S/` (capturas como archivos reemplazables). **Los grupos, marcas, aspectos y notas residuales del prototipo no se cargan** (M-06): la evaluación empieza sin grupos. Además del arrastre y el selector del prototipo, la reordenación admite flechas ← → del teclado en la barra «⠿ Arrastrar pantalla» (accesibilidad). |
| Sin cambio | Unidad (pantalla), reglas de agrupación, confirmación por grupo, aspectos, X = 1 − A/B, formato del resultado y ficha HTML. |
| Estado | Adaptación técnica sin efecto en el cálculo; registrada para validación de la autora. |

## A-11 · UOp-9-S (M9) — persistencia y alcance

| Campo | Valor |
|---|---|
| Métrica | UOp-9-S · Input device support (prototipo M9) |
| Prototipo | Estado en `localStorage` y botón «Guardar» (HTML portable con el estado incrustado); alcance mediante `window.KEM.setScope`. |
| Cambio (técnico) | Persistencia automática en PostgreSQL por (ejecución, métrica); «Guardar» no se replica (el avance se guarda en cada acción). El alcance se lee de `datos-demostracion/UOp-9-S/` con las reglas de `valid`/`setScope`; si cambia, la interfaz ofrece «Actualizar alcance» (reinicio controlado). Los avisos emergentes (`toast`) se muestran como mensajes de estado accesibles. |
| Sin cambio | Unidad (función priorizada), reglas de marcado y revisión, regla A sin soporte parcial (M-03), X = A/B, formato entero `Math.round` y ficha HTML. |
| Estado | Adaptación técnica sin efecto en el cálculo; registrada para validación de la autora. |

## A-12 · Recursos reales de la autora y correcciones funcionales (2026-12-05)

| Campo | Valor |
|---|---|
| Origen | Solicitud de la autora «Actualización de recursos reales y correcciones funcionales de KEM» (paquete `KEM_Recursos_Actualizados_v2 (1)`). |
| Productos | UAp y ULe → **SIGES – Gestión Comercial**; UOp y Estética → **SIGES – Flota Vehicular** (`Subcaracteristica.ProductoEvaluado`). Una subcaracterística = un producto: la consolidación nunca mezcla productos. |
| ULe-1-G | Tercera respuesta «No se encuentra documentada y no necesita estarlo» (`RevisionFuncion.NoNecesaria`, solo ULe-1-G): la función sale de B (y de A). Se mantiene X = A/B y B = 0 → «No aplica». Las respuestas existentes no cambian (se guardan como texto; sin migración). «Obtener funciones» carga el inventario preconfigurado sin SRS ni IA (origen `Precarga`). |
| UAp-1-G | Funciones candidatas preconfiguradas (independientes de ULe-1-G); se evalúan solo contra el SRS adjunto y confirmado. |
| ULe-4-S | Mostrar la ayuda de un paso (enlace de soporte en pestaña nueva o captura real) la registra y pone el paso en «Con ayuda» si estaba pendiente o «Sin ayuda»; «No completado» se conserva. Se retira la vista duplicada del participante; los pasos esperados quedan plegados para no mostrar la solución. |
| UOp-5-S | Precarga local opcional de funciones candidatas (`monitoreo-propuesto.json`, archivo auxiliar); se mantiene la entrada manual; sin respuestas. |
| Sin cambio | Fórmulas, escalas y unidades de todas las métricas. Ningún recurso trae respuestas precargadas. |
| Estado | Aplicado por instrucción de la autora; los pasos de ULe-4-S y las funciones propuestas quedan **pendientes de validación** (P-R1…P-R4). |

## A-13 · Recursos V3 (2026-12-05)

| Campo | Valor |
|---|---|
| Origen | Solicitud de la autora con el paquete `KEM_Recursos_Actualizados_v3 (1)`. |
| UAp-1-G / ULe-1-G | «Cargar funciones del SRS» (inventario preconfigurado, origen `Precarga`, sin IA) y «Descargar SRS» (`datos-demostracion/srs/`). En UAp-1-G, sin documento adjunto, el SRS de referencia pasa a ser el documento confirmado de la evaluación; un documento propio no se reemplaza ni se confirma solo. Se retira de la interfaz la extracción simulada (el endpoint se conserva). |
| ULe-4-S | Ayuda por paso (`ayudasPasos`): texto, captura específica web si existe, manual y formulario como contexto. Mostrarla registra «Con ayuda» de forma persistente (regla A-12). |
| UOp-6-S | Ocho tareas del índice real, sin maquetas ni pasos: «Consultar procedimiento» abre el manual específico o el repositorio general. Pasos, criticidad y frecuencia pasan a ser opcionales si hay referencia al manual. Preguntas, A, B y X sin cambios. |
| Evaluaciones existentes | Conservan sus respuestas e inventario; el nuevo alcance solo entra con «Actualizar alcance». |

## A-14 · ULe-4-S: ayuda por paso (2026-12-05, QA)

| Campo | Valor |
|---|---|
| Origen | Correcciones de QA solicitadas por la autora, paquete `KEM_Ayudas_ULe4_Completas`. |
| Cambio | «Mostrar ayuda» abre dentro de KEM solo el texto e imágenes del paso y registra el uso una vez. Ya **no** marca «Con ayuda» automáticamente (ajusta A-12/A-13): el evaluador registra el resultado; «Sin ayuda» queda bloqueado y «No completado» sigue disponible. |
| Recursos | `datos-demostracion/ULe-4-S/ayudas-por-paso.json` e `imagenes/` (reemplazables). |
| Cálculo | Sin cambios (X = A / B). |

## A-15 · ULe-2-S: clasificación y verificación unificadas (2026-12-05)

| Campo | Valor |
|---|---|
| Origen | Solicitud de la autora. |
| Cambio | Se elimina «Clasifica los campos». Pregunta única «Al realizar la operación, ¿el campo aparece con un valor ya seleccionado o escrito?»: Sí / No / No aplica (para campos que no requieren valores predeterminados). Observación y evidencia disponibles en cualquier campo. |
| Cálculo | X = A / B; A = «Sí»; B = «Sí» + «No»; «No aplica» excluido; B = 0 → «No aplica». |
| Registros anteriores | «Tiene» + llenado sí/no → Sí/No; «No tiene, pero debería» → No; «No aplica» se mantiene; «Tiene» sin verificar queda pendiente. |
