# Análisis directo de los prototipos — incrementos 4, 5 y 6

Fuente: lectura directa de los HTML de `Prototipo_KEM/` (solo lectura). Las imágenes Base64 se identificaron y no se
copian al código. Este documento es la referencia para implementar cada métrica y para retomar el trabajo tras una
compactación de contexto.

Inventario de prototipos (verificado 2026-12-04):

| Archivo | Tamaño | Métrica (catálogo) | Incremento |
|---|---|---|---|
| `Learnability/L_M2_Entry_Fields_Defaults.html` | 126 KB (2 capturas Base64) | ULe-2-S | 4 |
| `Learnability/L_M4_Self_Explanatory_UI.html` | 362 KB (8 imágenes Base64) | ULe-4-S | 4 |
| `Operability/M4_User_Interface_Customizability.html` | 49 KB (4 imágenes) | UOp-4-S | 5 |
| `Operability/M5_State_Monitoring.html` | 47 KB | UOp-5-S | 5 |
| `Operability/M6_Undo_Capability.html` | 368 KB (8 imágenes) | UOp-6-S | 5 |
| `Operability/M7_Understandable_Categorization.html` | 37 KB (1 imagen) | UOp-7-S | 5 |
| `Operability/M8_Appearance_Consistency.html` | 90 KB (12 imágenes) | UOp-8-S | 6 |
| `Operability/M9_Input device.html` | 38 KB | UOp-9-S | 6 |
| `AppropriatenessRecognizability/AR_M1…`, `Learnability/L_M1…` | — | UAp-1-G, ULe-1-G | 3 (hechas) |

No hay otros prototipos en el espacio de trabajo (`Learnability/desktop.ini` es un archivo de sistema de Windows).

---

## L_M2 · ULe-2-S «Valores predeterminados de entrada» (Entry fields defaults)

**Datos embebidos** (`#kem-data`): `{system:"SIGES – Flota Vehicular", example:true, screens:[…]}`. Dos pantallas de
ejemplo («Registrar vehículo», «Editar vehículo»), cada una con 1 captura PNG Base64 («Principal») y 4 campos con
`box` [izq, arriba, ancho, alto] en % de la imagen. La interfaz rotula «· Datos de ejemplo» cuando `example=true`.

**Validación del alcance importado** (`validate`):
- Requiere `system` (texto) y `screens` (lista). Cada pantalla: `id, name, task, frequency, criticality` texto no vacío;
  ids únicos.
- **Filtro de alcance**: solo entran pantallas con `prioritized!==false`, `hasDataEntry!==false`, frecuencia en
  {alta, muy alta, alto, muy alto, high, very high} y criticidad en {…, critica, critico, critical} (normalizado sin
  tildes, minúsculas).
- Capturas: `id` único global, `name`, `image` data URL png/jpeg/webp/svg. Compatibilidad: `s.image` → captura «Principal».
- Campos: `id` único, `capture` de la propia pantalla (por defecto la primera), `name`, `group` opcional, `box` opcional
  válido (`validateBox`: 4 números ≥0, ancho/alto >0, x+w ≤ 100.01, y+h ≤ 100.01).
- `decision` ∈ {has, missing, na} o null; `automatic` bool o null; `note`; `evidence` (imagen ráster).
- `s.confirmed = captures>0 && fields>0 && todas las capturas reviewed`.

**Etapas** (barra lateral «PROCESO DE EVALUACIÓN»): 1 Inventario · 2 Clasificación · 3 Verificación · 4 Resultados.
`allowed`: [true, inventoryReady, classificationReady, resultsReady].
- `inventoryReady`: hay pantallas y todas confirmadas (y sin detección en curso).
- `classificationReady`: inventario listo y todos los campos con `decision`.
- `resultsReady`: clasificación lista y todos los campos `decision==='has'` con `automatic` booleano.

**1 · Inventario «Revisa los campos»**: «N de M capturas revisadas · N de M pantallas confirmadas»; botones «Importar
alcance» (JSON), «Ir a clasificación →». Selectores Pantalla / Captura (✓ si revisada/confirmada), «+ Añadir capturas»
(múltiples PNG/JPG/WEBP ≤ 12 MB). Barra de progreso de capturas. Tabla Campo / Sección / Editar; clic en el nombre
resalta su `box` sobre la captura. Botones: «Detectar etiquetas» (OCR) o «Extraer con IA» (si existe
`window.KEMFieldExtractor`), «Importar de IA» (pegar JSON), «+ Campo». Botón de confirmación con etiqueta
«Confirmar captura» / «Confirmar pantalla» (última captura) / «Captura revisada ✓» / «Pantalla confirmada ✓»;
deshabilitado si ya revisada, en detección o (última captura sin campos). Captura de referencia con «Editar» y
«Ampliar».
- Editar captura: nombre, reemplazar imagen (confirmación «Se quitarán los campos y sus respuestas de la imagen
  anterior.»), «Quitar captura» (confirmación). Reemplazar/quitar desconfirma la pantalla.
- Editar/Añadir campo: Campo, «Sección o pestaña» (datalist), «Ubicación en la captura (opcional)» dibujando un
  rectángulo (arrastrar; mínimo 0.3 %). Cambiar nombre o sección reinicia decision/automatic/note/evidence; cualquier
  cambio marca la captura para revisión. «Quitar campo».
- Importar de IA: el evaluador copia una instrucción fija a su asistente externo y pega el JSON
  `[{name, group, box}]`; se admiten bloques ```json. Duplicados por nombre+sección (normalizados) se omiten.
- **OCR real en el navegador**: Tesseract.js 5.1.1 desde CDN jsDelivr (`spa+eng`, PSM 11), heurística de líneas que
  terminan en «:»/«*» o con un recuadro de entrada debajo (análisis de bordes). Los candidatos se añaden como campos.
  **En KEM: no se carga código ni datos de terceros (CDN) → la detección se SIMULA** con un puerto reemplazable que
  devuelve candidatos configurados en `datos-demostracion` (como la extracción simulada de ULe-1-G). «Importar de IA»
  (pegado manual) y «+ Campo» se conservan tal cual (no envían nada a terceros).

**2 · Clasificación «Clasifica los campos»**: un campo a la vez (selector, ← Anterior / Siguiente →, progreso
«N de M campos clasificados · K pendientes»). Pregunta «¿Este campo tiene un valor predeterminado de entrada?».
Opciones: `has` «Sí, tiene un valor predeterminado» · `missing` «No tiene, pero debería tener» · `na` «No aplica».
Siguiente fase: Verificación si hay campos `has`; si no, Resultado («Ver resultado →»).

**3 · Verificación «Verifica el llenado»**: solo campos `has`. Pregunta «Al realizar la operación, ¿el campo aparece
con un valor ya seleccionado o escrito?» Sí/No. Ayuda: «Verifica antes de editar el campo. Los textos de ayuda y los
datos guardados de otra operación quedan fuera.» Observación opcional (placeholder «Qué valor apareció y cuándo»).
Evidencia opcional: pegar captura (Ctrl+V) o «Subir captura»; «Ver evidencia», «Quitar». Sin campos `has`: pantalla
«No hay campos para verificar» con «← Clasificación» y «Ver resultado →».

**4 · Resultados**: tarjetas «Resultado · X = A / B» (porcentaje es-PE, máx. 2 decimales; «No aplica» y «Ningún campo
requiere un valor predeterminado» si B = 0), «A · Llenado automático verificado», «B · Campos que requieren un valor
predeterminado». Tabla «Detalle por campo»: Pantalla y captura · Campo (enlace a clasificación) · Clasificación ·
Llenado automático (Sí/No/—) · Observación · Evidencia. «Distribución de B» (barra A vs B − A). «Descargar ficha»
→ `KEM_Ficha_Valores_Predeterminados.html` (estilos del prototipo, evidencias incrustadas).

**Fórmula**: `A = #(decision=has ∧ automatic=true)`, `B = #(decision ∈ {has, missing})`; `na` no cuenta. X = A/B;
B = 0 → «No aplica».

**Otros**: «Guardar HTML» (autoguardado del archivo: en KEM lo sustituye la persistencia en PostgreSQL),
«Reiniciar evaluación» (borra respuestas, observaciones y evidencias; vuelve a desconfirmar capturas; conserva
inventario), Indicaciones (Objetivo «Comprobar qué campos se completan con un valor predeterminado.» · ¿Quién evalúa?
«Una persona que conoce las operaciones y las reglas de negocio del sistema.» · Navegación «Confirma los campos,
clasifícalos y verifica el llenado. Usa el menú lateral para volver a un paso.»; botón «Empezar en el inventario →»).
Se muestran al abrir.

---

## L_M4 · ULe-4-S «Interfaz autoexplicativa» (Self-explanatory user interface)

**Datos de ejemplo** (`seed`, código JS): `system` «SIGES – Flota Vehicular», `source` «Inventario ilustrativo»,
módulos {vehicle «Vehículo», maintenance «Mantenimiento»} y 8 tareas (id, module, name, criticality, frequency,
steps[3]): v1 «Dar de baja un vehículo» (Alta/Baja), v2 «Editar los datos de un vehículo» (Alta/Media), v3 «Reportar una
avería» (Media/Media), v4 «Registrar una reparación» (Alta/Media), m1 «Dar de baja un catálogo» (Alta/Baja), m2 «Aprobar
un plan de mantenimiento» (Alta/Media), m3 «Registrar un mantenimiento correctivo» (Alta/Alta), m4 «Ejecutar un
mantenimiento preventivo» (Alta/Alta), cada una con 3 pasos de texto y **una captura PNG** por tarea (8 Base64). Campo
opcional `t.data` (dato para la tarea, se muestra como `hint`). `setScope` acepta `{modules[], tasks[]}` con
`id, name, steps[≥1]`; `prioritized!==false` define la selección inicial. Un paso puede ser texto o `{text}`.

**Etapas** (barra lateral): 1 Preparación · 2 Evaluación · 3 Resultados. Subtítulos: «Selecciona las tareas y registra
al participante.» / «Observa la ejecución y registra la ayuda necesaria.» / «Pasos comprendidos sin ayuda durante la
primera ejecución.» Reglas `go`: a Evaluación solo con ≥1 tarea seleccionada **y** «primera experiencia» marcada
(toast «Selecciona tareas y confirma que es la primera experiencia del participante.»); a Resultados solo sin pasos
pendientes y B > 0 (toast «Completa el registro de todos los pasos antes de calcular.»).

**1 · Preparación**: «Datos de la evaluación» (Participante [placeholder «Nombre o código»], Evaluador, Fecha
[hoy]); casilla «El participante no ha usado el sistema ni recibido capacitación previa.» (marcada por defecto).
«Tareas priorizadas · Revisa el alcance antes de comenzar.» (N seleccionadas) con casillas por tarea y etiquetas
módulo · «Criticidad: X» · «Frecuencia: X» · «N pasos». Pie: «Los pasos y las vistas de referencia ya están
disponibles para el evaluador.» + «Comenzar evaluación →». Cambiar la selección reinicia el índice a 0.

**2 · Evaluación** (una tarea a la vez): «Tarea i de n», selector de tarea, botón «Vista del participante» (modo foco:
oculta barra lateral, cabecera, panel del evaluador y pies; botón «Volver al registro del evaluador»).
- Panel del participante «Tu tarea»: «Realiza la tarea en el sistema», nombre, «Intenta completarla por tu cuenta. Si no
  sabes cómo continuar, solicita ayuda.», dato opcional, botones «Necesito ayuda» (revela la ayuda del **primer paso sin
  registrar**; si todos registrados: «El evaluador revisará contigo el punto donde necesitas ayuda.») y «Terminé la
  tarea» («Tarea enviada a revisión. El evaluador verificará el resultado.»). Cuadro de ayuda: «Ayuda · Paso i», texto
  del paso, «Ver captura de apoyo» (desplegable con la captura) y «Continúa en el sistema. Si vuelves a necesitar ayuda,
  solicítala.»
- Panel «Registro del evaluador» (k/n registrados): nota «Registra lo observado antes de mostrar ayuda. Las
  instrucciones consultadas no pueden marcarse como «Sin ayuda».» Por paso: «Paso i», «Mostrar ayuda de este paso»,
  texto, selector «Pendiente de observar» / `solo` «Sin ayuda» / `help` «Con ayuda» / `incomplete` «No completado».
  **Regla**: revelar la ayuda de un paso lo marca «Ayuda consultada» (permanente) y, si estaba «Sin ayuda», borra esa
  respuesta; «Sin ayuda» queda deshabilitado para pasos con ayuda consultada. Observaciones por tarea (placeholder
  «Dificultades, errores o ayuda adicional»); «Ver pasos y captura de la tarea» (diálogo con captura y lista).
- Pie: «← Preparación / Tarea anterior», «Siguiente tarea → / Continuar a resultados →».

**3 · Resultados**: si hay pendientes o B = 0: «Falta completar el registro · Hay N pasos pendientes de observar.
Completa el registro antes de calcular.» + «Volver a la evaluación». Si no: tarjetas «Proporción comprendida sin
ayuda» **X con `toFixed(2)` (decimal 0–1, no porcentaje)** «X = A / B»; «A · Pasos comprendidos sin ayuda»
(«Completados correctamente sin consultar instrucciones.»); «B · Pasos necesarios» («Total de pasos de las tareas
seleccionadas.»); «Tareas evaluadas» (participante o «Participante sin identificar»). «Comprensión de los pasos»: barra
verde/ámbar/rosa con leyenda Sin ayuda / Con ayuda / No completados y nota «Unidad de conteo: pasos de las tareas
seleccionadas. Cada paso se cuenta una sola vez. Las capturas e instrucciones de apoyo no añaden unidades.» Tabla
«Detalle de la evaluación»: Tarea · Paso · Resultado · Ayuda consultada (+ fila de observaciones). Pie con evaluador ·
fecha · sistema; «← Revisar evaluación», «Imprimir / PDF», «Descargar ficha» (`KEM_Interfaz_Autoexplicativa_Ficha.html`).

**Fórmula**: B = total de pasos de las tareas seleccionadas; A = pasos `solo`. X = A/B (2 decimales). B = 0 no llega a
resultados (sin «No aplica» explícito).

**Otros**: «Guardar ficha» (= descarga), «Nueva evaluación» (confirmación «Se borrará el registro actual. Guarda la
ficha si deseas conservarlo.» → conserva el alcance y selecciona todas las tareas). Indicaciones (al abrir sin
participante): «Antes de comenzar · Una primera experiencia con el sistema» con 3 bloques: Quién participa / Cómo
realizar la tarea / Cuándo cuenta como comprendido (textos literales en el HTML, líneas 395). El prototipo rotula
«SOFTWARE QUALITY FRAMEWORK», «Aprendizabilidad» y «Capacidad de interacción»: KEM usa su identidad (D-11) y
«Capacidad de aprendizaje» / «Usabilidad».

---

## M4 · UOp-4-S «User interface customizability» (Personalización de la interfaz de usuario)

**Datos embebidos** (`#kem-data`): `{system:"SIGES – Flota Vehicular", evaluator:"", screens:[4]}`: UI-01 «Listado de
vehículos» (Vehículo / Ver vehículos, Alta/Alta), UI-02 «Listado de mantenimientos» (Mantenimiento / Ver mantenimiento,
Alta/Alta), UI-03 «Catálogo de servicios» (Mantenimiento / Ver catálogo, Media/Media), UI-04 «Plan de mantenimiento»
(Mantenimiento / Ver plan de mantenimiento, Media/Media). Imágenes: **4 SVG Base64 (maquetas ilustrativas)**.
`validate`: `screens` obligatorio; id por defecto `UI-NN`, ids únicos; imagen data URL png/jpeg/webp/gif/svg o http(s);
criticidad y frecuencia ∈ {Alta, Media, Baja} (por defecto Media); al importar avance se restauran `answer`/`note`.

**Unidad de evaluación: pantalla** (texto literal «Unidad de evaluación: pantalla. Resultado calculado sobre las
pantallas incluidas en el alcance.»). Evaluador: «Usuario avanzado».

**Etapas**: 1 «Inventario de interfaces» · 2 «Evaluación» · 3 «Resultados» (navegación libre; el prototipo abre en
Evaluación).
- **Inventario**: «Pantallas del alcance según criticidad y frecuencia de uso.» Campos Sistema y «Evaluador · Usuario
  avanzado». Tarjetas con captura, módulo, nombre, submódulo («Sin submódulo»), chips criticidad/frecuencia, id,
  «Editar», «Eliminar» (confirmación «Se eliminará «X» y su respuesta.»). «Importar inventario / avance» (JSON),
  «+ Añadir pantalla», «Vaciar inventario» (confirmación), «Continuar a evaluación →». Formulario de pantalla: Nombre
  (≤180, obligatorio), Módulo (obligatorio), Submódulo, Criticidad, «Frecuencia de uso», «Captura de pantalla»
  (PNG/JPG/WEBP/GIF ≤ 12 MB, **obligatoria**); reemplazar la imagen borra respuesta y observación.
- **Evaluación**: barra «Inventario del alcance · N pantallas» + mini A/B/Revisadas; progreso; módulo / submódulo,
  nombre, chips; «i de n»; visor con flechas ◀ ▶ y «Ampliar ↗»; tira numerada (actual/respondida). Pregunta «¿Cuál es la
  situación de esta pantalla respecto a su personalización?» Opciones: `yes` «Es personalizable» · `should` «No es
  personalizable, pero debería serlo» · `no` «No es personalizable y no requiere personalización». Observaciones
  (opcional), «Limpiar respuesta». Pie: «← Volver al inventario», Anterior, «Siguiente →» / «Ver resultado →»
  (deshabilitado con pendientes).
- **Resultados**: badge «Evaluación completada» / «En curso»; aviso «Quedan N pantallas por revisar.» Tarjetas:
  resultado `Intl es-PE máx. 1 decimal + "%"` («X = a / b», o «B = 0 · Sin pantallas que requieran personalización» y
  «No aplica»; «—» si incompleto), «A · Personalizables / Permiten personalización», «B · Se benefician /
  Personalizables + deberían serlo», «Pantallas revisadas n / total». Barra segmentada (A, deberían, no requieren) con
  leyenda y pendientes. Tabla «Detalle por pantalla»: Pantalla/Módulo · Clasificación · A (0/1) · B (0/1) ·
  Observaciones · «Revisar». Exportaciones: **«Descargar ficha CSV»** (`KEM_User_Interface_Customizability_Ficha.csv`,
  separador `;`, BOM, protección contra inyección de fórmulas `=+@-`), «Imprimir», «Descargar HTML con avance».

**Fórmula**: A = #yes; B = #yes + #should; X = A/B; B = 0 → «No aplica». Solo se calcula con todas revisadas.

**M-02 (análisis real)**: ISO/IEC 25023:2016 UOp-4-S mide la proporción de **elementos de interfaz** que pueden
personalizarse respecto a los que se beneficiarían de ello. El prototipo usa la **pantalla** como unidad de evaluación y
la clasificación de tres valores para formar A y B. Es una adaptación metodológica del prototipo (se conserva; A-05).

**Otros**: «Guardar avance» (JSON `schema:'kem-uop4-v1'` o HTML) → en KEM persistencia PostgreSQL; «Reiniciar
evaluación» (borra respuestas y observaciones, conserva el inventario); Indicaciones al abrir: «User interface
customizability» · «Evalúa qué proporción de las pantallas que se beneficiarían de una personalización permite
realizarla.» · «¿Quién debe realizar la evaluación?» «Un usuario avanzado que conozca el sistema y sus opciones de
configuración.» · «Antes de comenzar» (3 pasos, línea 563 del HTML).

---

## M5 · UOp-5-S «Monitoreo del estado de funciones» (State monitoring)

**Datos**: `{schema:"kem-monitoring-v1", documentId, updatedAt, system:"", evaluator:"", items:[]}` → **sin datos
precargados** (el evaluador registra las funciones). Ítem: `id` (`^[a-zA-Z0-9_-]{1,100}$`), `name` (≤200),
`info` (= estados unidos con «; », ≤6000), `states[]` (1–30 textos), `reason` (≤2000), `answer` (true/false/null),
`note` (≤2000). Máx. 1000 ítems.

**Unidad**: función o proceso que se beneficia del monitoreo; cada función cuenta una vez en B.

**Etapas**: 1 Funciones · 2 Verificación · 3 Resultados. Verificación requiere ≥1 función («Añade al menos una
función.»); Resultados requiere todas respondidas («Completa el checklist de todas las funciones.»).
- **Funciones**: banner «IDENTIFICACIÓN · B» con la pregunta «Con base en las actividades que usted realiza, ¿qué
  información debería monitorearse para asegurar el correcto desarrollo de su trabajo?» y «Considere también información
  que actualmente no puede consultar.»; desplegable «Datos de la evaluación» (Sistema, Evaluador ≤200); «N funciones que
  necesitan monitoreo», «+ Añadir función»; tabla Función o proceso (F01…) · Estados o avance a monitorear (etiquetas) ·
  Motivo · Editar/Eliminar («Se eliminarán la función y su respuesta del cálculo.»). Vacío: «Funciones que necesitan
  seguimiento · Registre una función por cada necesidad identificada.» Pie «Cada función se cuenta una sola vez en B.» +
  «Siguiente: verificar →».
- Formulario «Añadir/Editar función»: «Función o proceso» (≤200), «¿Qué estados o avance necesita conocer?» (≤120,
  «Añadir» o Enter, etiquetas eliminables, sin duplicados normalizados «Este estado o indicador ya está registrado.»,
  máx. 30 «Puede registrar hasta 30 estados o indicadores por función.»), «Registre cada estado o indicador por
  separado.», «Motivo (opcional)» (≤2000). Errores: «Complete la función y registre al menos un estado o indicador.»,
  «Esta función ya está registrada. Edite el registro existente.» (nombre normalizado). Cambiar nombre o estados
  reinicia respuesta y observación («Función actualizada. Verifique nuevamente su monitoreo.»).
- **Verificación**: banner «VERIFICACIÓN · A» «¿El sistema permite conocer el estado de cada función?» «Marque Sí cuando
  el sistema permita consultar los estados o el avance registrados para la función.»; «Checklist de monitoreo» «n de b
  verificadas» + progreso; tabla con Sí/No y «Observación (opcional)» (≤2000). «← Anterior», «Ver resultado →».
- **Resultados**: «Resultado · X = A / B» `(x*100) es-PE máx. 1 decimal + " %"` y «a / b»; «A · Con monitoreo /
  Funciones marcadas Sí»; «B · Necesitan monitoreo / Funciones identificadas»; «Sin monitoreo / Funciones marcadas No»
  (b − a). «Cobertura de monitoreo» («a de b funciones que necesitan seguimiento permiten conocer su estado.» + barra).
  «Detalle de evaluación» (Función · Estados · Monitoreo Sí/No · A · B=1 · Observación). **«Descargar ficha PDF»**.

**Fórmula**: B = número de funciones registradas; A = respuestas Sí; X = A/B. (B ≥ 1 siempre en resultados.)

**Ficha PDF** (`KEM_M5_Ficha_de_observacion.pdf`): generador PDF 1.4 **propio, sin bibliotecas** (Helvetica y
Helvetica-Bold WinAnsi, A4, márgenes 43 pt, tabla de anchos AFM para ajustar líneas, paginado con pie «KEM | UOp-5-S |
Ficha de observación» y número). Contenido: «Ficha de observación», «Monitoreo del estado de funciones», SISTEMA,
EVALUADOR, FECHA DE EMISIÓN (es-PE, larga, America/Lima); «1. Datos del instrumento» (OBJETIVO, PERFIL DEL EVALUADOR,
TÉCNICA Y UNIDAD DE OBSERVACIÓN, PREGUNTA PARA IDENTIFICAR B, PREGUNTA DE VERIFICACIÓN, CRITERIO DE REGISTRO — textos
literales líneas 538–543); «2. Resultado» «A = a | B = b | X = A/B = x (máx. 4 decimales) (p %)» y resumen; «3. Registro
de observación» por función (Fnn | nombre, estados numerados, motivo, «[X] Sí [ ] No», A/B, observación o «Sin
observaciones.»). En KEM se porta a C# sin dependencias nuevas (mismo algoritmo).

**Otros**: menú «Opciones»: Guardar avance (JSON) / Cargar avance / «Reiniciar respuestas» (conserva funciones) /
«Nueva evaluación» (borra funciones, respuestas y datos). Indicaciones al abrir: «Monitoreo del estado de funciones»,
«Evalúa si las funciones que necesitan seguimiento permiten conocer su estado.», «¿Quién debe evaluar?» «Usuarios
líderes, usuarios clave o usuarios con mayor conocimiento de las actividades y procesos del trabajo.», Pasos (3),
Navegación «Anterior, Siguiente y el menú lateral permiten cambiar de paso. Los registros y respuestas se pueden
editar.»; botón «Comenzar».

---

## M6 · UOp-6-S «Capacidad de deshacer» (Undo capability)

**Datos precargados** (`seed`, «Inventario ilustrativo», reemplazable por `KEM.setScope` o «Cargar inventario previo»):
sistema «SIGES – Flota Vehicular»; módulos `vehicle` «Vehículo», `maintenance` «Mantenimiento»; 8 tareas (v1–v4, m1–m4)
con criticidad, frecuencia (Alta/Media/Baja), pasos (3 c/u) y **captura de referencia PNG Base64 por tarea**
(`captureReference=true`, título «Vista de referencia»). En KEM: inventario y capturas pasan a
`datos-demostracion/UOp-6-S/` (JSON + PNG extraídos del prototipo, rotulados «Inventario ilustrativo del prototipo»).
Tareas con `prioritized:false` se excluyen al cargar.

**Validación del inventario** (`normalizeScope`): `system` texto, `modules[]` con id/nombre únicos, cada tarea con id
único, módulo existente, nombre, criticidad y frecuencia ∈ {Alta, Media, Baja}, pasos ≥1 no vacíos; captura válida solo
`data:image/(png|jpeg|webp)`. Mensajes: «El inventario debe incluir system, modules y tasks.», «Los módulos no son
válidos.», «Cada tarea necesita un identificador único, módulo, nombre, criticidad, frecuencia y pasos.»

**Unidad**: tarea priorizada. **Etapas**: 1 Evaluación · 2 Resultados.
- **Evaluación**: «Datos de evaluación» (Sistema solo lectura, Evaluador «Nombre y apellido», Fecha) + etiqueta de
  fuente; aviso «Ya tiene disponibles las tareas por módulo, con su criticidad, frecuencia y pasos. Responda según lo que
  ofrece el sistema. Un aviso mostrado **después** de ejecutar la acción no cuenta como confirmación.»; barra: filtro
  módulo («Todos los módulos»), «Buscar tarea», «Solo sin completar», «n de N tareas respondidas» + progreso. Tabla
  ordenada por criticidad y luego frecuencia (Alta→Baja): «Tarea priorizada» (nombre, módulo, etiquetas, «Ver tarea») ·
  «1. Deshacer la acción» («Después de completar esta tarea, ¿el sistema permite deshacer la acción y recuperar el estado
  anterior?» Sí/No) · «2. Confirmar antes de ejecutar» («Antes de completar esta tarea, ¿el sistema pide confirmar si
  realmente desea realizarla?» Sí/No; «Ej.: «¿Está seguro de eliminar este registro?».») · «3. Necesidad de protección»
  (si alguna Sí: «Esta tarea ya permite deshacer la acción o pide confirmación.»; si ambas No: «Si esta tarea se realiza
  por error, ¿debería el sistema pedir confirmación antes o permitir deshacerla después?» Sí/No; si falta: «Responda las
  dos preguntas anteriores.») · «Observación (opcional)». Cambiar deshacer/confirmar a algo distinto de No/No borra
  `need`. Pie: «Faltan N tareas por responder.» / «Todas las tareas están respondidas.», «Cargar inventario previo»,
  «Continuar a resultados →». Si faltan: resalta filas, activa «Solo sin completar» y «Responda las N tareas que faltan
  antes de continuar.»; sin tareas «Cargue el inventario previo para continuar.»
- **Modal «Ver tarea»**: módulo, nombre, captura («Vista de referencia»/«Captura de la tarea»; sin captura «La captura no
  está disponible en los datos de esta tarea.»), «Pasos de la tarea» numerados, etiquetas.
- **Resultados**: tarjetas «Resultado · X = A / B» (`es-PE` máx. 1 decimal + « %», «A / B · X = x.toFixed(3)»; B=0 →
  «No aplica» y «No se identificaron tareas que requieran protección.»), «A · Con protección», «B · Deben tener
  protección», «Sin protección necesaria» (B−A, «Tareas de B que no cuentan con ninguna opción.»); «Cobertura de
  protección» («Cada tarea se cuenta una sola vez, aunque tenga ambas opciones. Criticidad y frecuencia ordenan la
  revisión; no ponderan el resultado.» + barra + leyenda «Con protección / Deberían tenerla / Fuera de B»); «Ficha de
  evaluación» (tabla Tarea/módulo · Deshacer · Confirmación · Debería tener protección* («Ya tiene»/Sí/No) · A · B ·
  Resultado/observación); «Volver a la evaluación», «Imprimir / PDF», «Descargar ficha».

**Fórmula**: tarea completa = undo y confirm respondidos y, si ambos No, need respondido. A = tareas con undo=Sí o
confirm=Sí. B = A + tareas con ambos No y need=Sí. Fuera de B = ambos No y need=No. X = A/B; **B = 0 → «No aplica»**.
Criticidad y frecuencia no ponderan.

**Ficha** `Ficha_KEM_UOp-6-S.html` (HTML, no PDF): título «Capacidad de deshacer · UOp-6-S», Sistema, Evaluador,
Fecha, Inventario, Objetivo «Determinar la proporción de tareas que ofrecen deshacer o reconfirmación entre las que se
benefician de estas opciones.», A/B/X (`toFixed(3)` y `toFixed(1) %`; B=0 «No aplica (B = 0)»), «Tareas fuera de B»,
tabla Módulo · Tarea y pasos · Criticidad · Frecuencia · Permite deshacer · Solicita confirmación · Debería tener
protección* · A · B · Observación; nota «* Se consulta solo cuando ambas opciones están ausentes. Un mensaje posterior a la
ejecución no cuenta como reconfirmación.»

**Otros**: «Guardar» (HTML portable con snapshot), «Nueva evaluación» («Se borrarán todas las respuestas, observaciones y
datos del evaluador. Se conservarán las tareas, sus capturas y sus pasos.»). Indicaciones: Objetivo «Identificar qué
tareas permiten deshacer una acción o piden confirmación antes de ejecutarla.»; Quién «Un usuario que conozca las tareas
del módulo y las consecuencias de realizarlas por error. Revise el sistema antes de responder.»; 4 pasos; nota «Puede
volver a la evaluación sin perder sus respuestas. Nueva evaluación borra las respuestas y conserva las tareas
disponibles.»; botón «Comenzar evaluación».

---

## M7 · UOp-7-S «Categorización comprensible» (Understandable categorization of information)

**Datos precargados** (`kem-data`): sistema **«SIGES – Comercial»** (distinto de «SIGES – Flota Vehicular»: dato
ilustrativo del prototipo, se registra en PENDIENTES); 1 pantalla `P01` «Nueva venta», tarea «Registrar una venta»,
frecuencia/criticidad Alta, imagen **SVG Base64 (maqueta, no captura real)**; 5 estructuras E1–E5 (Datos generales,
Selección de productos, Facturación, Datos del cliente [Subsección de Facturación], Pago) con `box` [x, y, ancho, alto]
en % de la captura. En KEM: `datos-demostracion/UOp-7-S/` (JSON + SVG extraído), rotulado como maqueta ilustrativa.

**Procesamiento externo**: ninguno (sin notebooks, OCR ni IA). Las estructuras y regiones las define el evaluador o el
alcance cargado; **no hay clasificación automática** → nada que simular.

**Unidad**: estructura (Título, Sección, Subsección, Pestaña) de una pantalla priorizada. **Etapas**: 1 Estructuras ·
2 Evaluación · 3 Resultados (deshabilitado hasta completar).
- **Estructuras**: resumen «N pantallas · M estructuras»; «Cargar alcance», «Añadir pantalla», «Guardar avance» (JSON),
  «Iniciar evaluación →». Por pantalla: nombre, tarea, chips «Frecuencia …», «Criticidad …», imagen, «Editar pantalla»,
  tabla Estructura · Tipo / pertenece a · Editar; «+ Añadir estructura». Pie «Las pantallas conservan la prioridad del
  alcance.», «Vaciar inventario» («Se eliminarán las pantallas, estructuras y respuestas.»).
- **Editar estructura**: Nombre, Tipo (Título/Sección/Subsección/Pestaña), Pertenece a, «Ubicación en la captura»
  (arrastrar para marcar rectángulo; «Marca una zona más amplia.» si ancho o alto < 1 %); cambiar nombre/tipo/padre/zona
  reinicia respuestas; «Eliminar» («La estructura y sus respuestas se eliminarán del total B.»).
- **Editar pantalla**: Pantalla, Tarea, «Reemplazar captura» (PNG/JPG/WEBP ≤ 12 MB, «Selecciona PNG, JPG o WEBP de hasta
  12 MB.»); cambiar nombre/tarea reinicia respuestas de sus estructuras; cambiar captura además reinicia zonas a
  [0,0,100,100] («Captura actualizada. Revisa las ubicaciones de las estructuras.»).
- **Evaluación** (una estructura a la vez): «pantalla / padre», nombre, chip tipo, «n de M completas» + progreso; captura
  con rectángulo resaltado, «Ampliar captura»; preguntas «¿Te resulta familiar?» y «¿Te parece conveniente para las
  tareas que realizas?» (Sí/No); «Observación (opcional)»; tira numerada (actual/respondida); «← Anterior»,
  «Reiniciar respuestas» («Se borrarán las respuestas y observaciones. Se conservarán las estructuras y capturas.»),
  «Siguiente →» / «Ver resultado →». Resultados bloqueado: «Responde las dos preguntas de todas las estructuras.»
- **Resultados**: «Resultado · X = A / B» (`es-PE` máx. 1 decimal + « %», «a / b»), «A · Familiar y conveniente»,
  «B · Total de estructuras», «Evaluación Completa · b de b respondidas»; «Detalle de evaluación» (Pantalla/estructura
  enlazada a la revisión · Familiar · Conveniente · A · B=1 · Observación o «—»); «Criterio de cálculo» (tabla de verdad
  4 filas); «← Revisar respuestas», «Reiniciar respuestas»; **«Descargar ficha»** = CSV `KEM_Categorizacion_Ficha.csv`
  (BOM, `;`, CRLF, comillas, prefijo `'` contra inyección de fórmulas): Métrica, Sistema, A, B, X; cabecera Pantalla ·
  Tarea · Estructura · Tipo · Pertenece a · Familiar · Conveniente · A · B · Observación.

**Fórmula**: A = estructuras con familiar=Sí **y** conveniente=Sí; B = total de estructuras; X = A/B (B ≥ 1 para ver
resultado).

**Validación de alcance cargado**: «El archivo no contiene un alcance válido.», «Revisa los datos de las pantallas.»
(id único; name, task, frequency, criticality, image texto; imagen png/jpeg/webp/svg+xml), «Revisa los datos de las
estructuras.» (id único, pantalla existente, box 4 números 0–100, ancho/alto > 0, dentro de la imagen, respuestas
null/bool). Indicaciones: «Evalúa si las secciones, subsecciones y pestañas te resultan familiares y convenientes para tus
tareas.»; «¿Quién debe responder?» «Un usuario que conozca las pantallas y realice las tareas evaluadas.»; «Antes de
comenzar» (3 pasos); «Navegación» «Usa Anterior y Siguiente para recorrer las estructuras. Los números permiten ir
directamente a una. Puedes regresar desde el menú lateral y modificar tus respuestas.»; fórmula «A: ambas respuestas en
Sí · B: todas las estructuras / X = A / B»; botón «Comenzar».

---

## M8 · UOp-8-S «Consistencia de la apariencia» (Appearance consistency)

**Datos incrustados** (`kem-data`): sistema «SIGES – Flota Vehicular», alcance «Vehículo y Mantenimiento»; 12 pantallas
UI-01…UI-12 (módulo/submódulo, **maquetas SVG Base64**, no capturas reales), `catalogVersion: 2`. **Además contiene un
avance residual de una prueba** (M-06): grupos «Grupo 1» («Comparten registros ») y «Grupo 2» («Comparten lista
iindiferentemente del módulo»), marcas UI-02/UI-03 con notas «Diferencia1»/«Diferecia2», aspectos, `step:1`,
`instanceId:"copy-…"`. **Decisión KEM**: el inventario de 12 pantallas y sus maquetas pasan a
`datos-demostracion/UOp-8-S/` como datos ilustrativos; **los grupos, marcas, notas y aspectos residuales NO se cargan**
(no son datos definitivos ni respuestas del evaluador; P-10/no precargar respuestas). Migración `catalogVersion<2`
(agregar UI-05…UI-12) no aplica en KEM (inventario versionado en el recurso).

**Unidad**: pantalla (interfaz) con elementos similares; cada pantalla se cuenta una vez. **Etapas**: 1 Agrupar ·
2 Comparar · 3 Resultados.
- **Agrupar**: aviso «Agrupe las pantallas que contienen elementos similares y que deberían mantener una apariencia
  similar. Incluya también las que hoy se ven diferentes. Puede combinar módulos y mover las tarjetas arrastrándolas o
  usando su selector.»; «n / N agrupadas», «▦ Inventario del alcance» (modal con tabla y «Cargar inventario o avance»),
  «＋ Crear grupo» (nombre por defecto «Grupo k»). Columna «Pantallas por agrupar» («Todas deben tener un grupo de
  comparación.»; vacía: «✓ Todas las pantallas están agrupadas. Puede devolver aquí una tarjeta para reorganizarla.»).
  Grupo: número, nombre, «· n pantallas», «Eliminar» (con pantallas: «Las pantallas de «…» volverán a estar sin agrupar y
  se borrarán sus respuestas.»), «Nombre del grupo» («Ej.: Registro de operaciones»), «¿Por qué deberían parecerse?»
  («Ej.: Comparten formulario, productos y totales.»), tarjetas (miniatura ampliable, nombre, módulo/submódulo, selector
  «Sin agrupar»/grupos); vacío «Arrastre aquí las pantallas con elementos similares. Mínimo dos pantallas por grupo.»;
  sin grupos «Forme sus grupos de comparación» … «＋ Crear primer grupo». Pie «La agrupación se basa en los elementos y
  tareas, no solo en la apariencia actual.» + «Comparar grupos →» (bloqueado: «Asigne todas las pantallas y complete
  grupos de al menos dos, con nombre y criterio.»). Mover una pantalla a otro grupo borra su marca, nota y aspectos y
  desconfirma ambos grupos; editar nombre/criterio desconfirma el grupo.
- **Problemas** (bloquean Comparar): «Falta el inventario.», «N pantalla(s) sin agrupar.», «Cree los grupos de
  comparación.», «<grupo>: necesita al menos dos pantallas.», «<grupo>: complete el nombre y el criterio de agrupación.»
  → tarjeta «Complete la agrupación / Todas las pantallas deben tener otras pantallas comparables.» + «← Volver a agrupar».
- **Comparar**: pestañas por grupo (✓/○), «Comparación del grupo», nombre, insignia «✓ Revisión confirmada»/«Revisión
  pendiente», criterio; aviso «Marque las pantallas que, aun teniendo elementos similares, presentan una apariencia
  diferente de las demás. Observe colores, símbolos e iconos, tipografía, controles y distribución. Las diferencias
  necesarias para la tarea no implican por sí solas una inconsistencia.»; **carrusel** de 3 (1 en móvil) con ←/→ y
  «i–j de n»; **reordenamiento** por arrastre (asa «⠿ Arrastrar pantalla», flechas ←/→ del teclado) y tira de
  miniaturas; tarjeta: «ID · módulo», nombre, «Presenta una apariencia diferente»; si marcada: **aspectos**
  (Colores, Símbolos e iconos, Tipografía, Botones y campos, Distribución) y «¿Qué diferencia encontró?»; estados «Se
  contabiliza en A.» / «✓ Consistente con el grupo.» / «Pendiente de confirmar la revisión.». «Confirmar revisión del
  grupo» exige aspecto ≥1 y diferencia no vacía en cada discordante («En las pantallas discordantes, indique el aspecto y
  describa la diferencia.»); al confirmar: «Revisión confirmada: las pantallas no marcadas se registraron como
  consistentes.». Pie «← Agrupar», «k de G grupos revisados», «Siguiente grupo →»/«Ver resultados →».
- **Resultados**: si incompleto, aviso «Evaluación pendiente. Complete la agrupación y confirme todos los grupos…»;
  tarjetas «Interfaces comparables · B», «Interfaces discordantes · A», «Grupos revisados k / G», «Consistencia de la
  apariencia» = `X.toFixed(2)` con **coma decimal** y `(X*100).toFixed(1)` coma « % · X = 1 − A/B», o «—». «Ficha de
  evaluación» + «Nombre del evaluador»; tabla Pantalla/módulo · Grupo · Evaluación (Pendiente/Discordante/Consistente) ·
  Observación. «← Volver a comparar», «Nueva evaluación» («Se conservarán el inventario y el alcance. Se borrarán los
  grupos, las marcas y las observaciones de esta evaluación.» + «Guardar copia»).

**Fórmula (verificada en el JS)**: B = Σ pantallas en grupos (= todas al completar); A = pantallas agrupadas y marcadas
discordantes; **X = 1 − A/B** (no A/B). Resultado solo con todos los grupos confirmados. Coincide con CLAUDE.md
(UOp-8-S en Operabilidad, no duplicada en Aesthetics; M-01 pendiente).

**Ficha** `KEM_M8_Ficha_Consistencia_Apariencia.html`: botón «Imprimir / Guardar como PDF», «KEM · Capacidad de
interacción · Operabilidad · M8 / UOp-8-S», «Ficha de evaluación: Consistencia de la apariencia», Sistema, Alcance («Según
inventario heredado»), Evaluador («No consignado»), «Fecha de emisión (Lima)»; Objetivo y Evaluadores; fórmula
`X = 1 − A/B = 1 − a/b = x.toFixed(2) (p.toFixed(1) %)` con A, B y notas; «Inventario del alcance» (ID, Pantalla,
Módulo/submódulo, Grupo); por grupo: criterio, «Revisión: confirmada · n pantallas · d discordantes.», capturas con
estado «Discordante · Contabilizada en A»/«Consistente», aspectos y observación; párrafo de procedimiento.

**Indicaciones**: «Evalúa si las interfaces con elementos similares mantienen una apariencia consistente.»; Objetivo
«Identificar las pantallas que presentan una apariencia discordante dentro de grupos con elementos similares.»; «¿Quién
evalúa?» «Usuarios familiarizados con las tareas que se realizan en el sistema.»; 3 pasos; Navegación «Use el menú
lateral para volver a cada paso. Reordene y amplíe las capturas; las flechas del carrusel permiten recorrer el grupo. El
avance se conserva y puede descargarse para continuar después.»; «X = 1 − A/B — A: interfaces con elementos similares y
apariencia diferente. B: interfaces con elementos similares.»; botón «Comenzar evaluación».

---

## M9 · UOp-9-S «Soporte de dispositivos de entrada» (Input device support)

**Datos iniciales** (`initial`, schema `kem-input-device-support-v2`): sistema «SIGES – Flota Vehicular»; formas de
entrada `['Teclado','Mouse','Voz']`; módulos `vehicle` «Vehículo», `maintenance` «Mantenimiento»; 10 funciones
ilustrativas (Vehículo: Consultar vehículos, Registrar vehículo, Editar vehículo, Reportar avería, Registrar reparación;
Mantenimiento: Consultar catálogos, Registrar mantenimiento correctivo, Crear plan de mantenimiento, Asociar vehículos a un
plan, Ejecutar mantenimiento preventivo), ids `vehicle-0…4`, `maintenance-0…4`, sin respuestas. Catálogo de formas de
entrada: Teclado, Mouse, Voz, Pantalla táctil, Lector de códigos, Lápiz digital + «Otra» (≤50). `setScope` filtra
`prioritized:false`. En KEM: `datos-demostracion/UOp-9-S/alcance.json` (configurable, sin imágenes).

**Validación**: 1–12 formas de entrada únicas no vacías; módulos con id único; funciones con id único, módulo existente,
`supported`/`missing` ⊆ formas de entrada y disjuntos. Función: nombre ≤180, sin duplicado en el mismo módulo
(«Esta función ya existe en el módulo»; vacío «Ingresa el nombre de la función»); editar nombre/módulo desmarca
«Revisada»; eliminar «¿Eliminar “…” y sus respuestas?».

**Unidad**: función priorizada. **Etapas**: 1 Evaluación (matriz) · 2 Resultados.
- **Matriz**: cabecera sistema + «Funciones priorizadas del alcance», «Formas de entrada» (modal: catálogo + Otra;
  «Selecciona al menos una forma de entrada», «Selecciona hasta 12 formas de entrada»; si cambian, se filtran marcas y
  **todas** las funciones quedan sin revisar), «Agregar función». Selector de módulo, «n de m revisadas», «Buscar
  función…», «Solo pendientes», progreso. Tabla: Función (editar/eliminar) · grupo «Actualmente soporta» (una casilla
  por forma de entrada) · grupo «No soporta, pero debería soportar» · «Revisada». Marcar una forma en un grupo la
  desmarca del otro; cualquier cambio desmarca «Revisada». «Revisada» exige al menos una marca («Marca qué soporta la
  función o qué debería soportar»). Si hay faltantes: fila «Observación · <función>» con placeholder «¿Por qué debería
  admitir …?». Nota «Marca únicamente las formas de entrada que correspondan a cada función.»; pie «Puedes modificar tus
  respuestas en cualquier momento.» + «Continuar →» (sin funciones: «Agrega al menos una función para continuar»;
  pendientes: «Revisa las N funciones pendientes antes de continuar»). Vacíos: «Sin funciones para este filtro.» /
  «No hay funciones priorizadas en el alcance.»
- **Resultados**: «Resultado · X = A / B» = **`Math.round(A/B·100)` %** (entero) y «A / B»; «A · Con soporte apropiado /
  Todas las formas de entrada apropiadas»; «B · Funciones evaluadas / Funciones incluidas en el alcance»; «Requieren
  soporte adicional / Falta alguna forma de entrada apropiada» (B − A); «Cobertura de dispositivos de entrada» («a de b
  funciones pueden iniciarse con todas las formas de entrada apropiadas.» + barra + leyenda); «Ficha de evaluación»
  (Módulo · Función · Actualmente soporta · No soporta, pero debería soportar · Observación · Revisada); «← Volver a la
  matriz», «Reiniciar respuestas» («Se borrarán las selecciones y observaciones de esta evaluación.»).

**Fórmula (regla de soporte)**: B = número de funciones (todas revisadas); A = funciones revisadas con ≥1 forma soportada
**y ninguna faltante**. X = A/B. Sin criterio de soporte parcial (M-03 abierto: no se añade). Una función con 0
soportadas y ≥1 faltante cuenta en B y no en A.

**Ficha** `Ficha_M9_Input_Device_Support.html`: «Imprimir / Guardar PDF», «KEM · Operabilidad · Métrica 9», título,
sistema, mismas tarjetas de resultado y cobertura, tabla de detalle. **Indicaciones**: Objetivo «Evaluar si cada función
puede iniciarse con todas las formas de entrada apropiadas.»; Quién «Un usuario que conozca las funciones del módulo.»;
«1. Selecciona un módulo …», «2. Marca las formas de entrada …», «3. Confirma cada revisión …» (textos literales línea
217 del script); botón «Comenzar».

---

## Resumen transversal de escalas y fichas

| Métrica | Fórmula | Unidad | B = 0 | Formato del resultado | Ficha |
|---|---|---|---|---|---|
| ULe-2-S (L_M2) | X = A/B (A: has∧automático; B: has+missing) | campo | «No aplica» | % es-PE máx. 2 decimales | HTML con evidencias |
| ULe-4-S (L_M4) | X = A/B (A: pasos sin ayuda; B: pasos) | paso de tarea | inalcanzable (≥1 paso) | X decimal `toFixed(2)` | HTML |
| UOp-4-S (M4) | X = A/B (A: yes; B: yes+should) | pantalla (A-05) | «No aplica» | % es-PE máx. 1 decimal | CSV |
| UOp-5-S (M5) | X = A/B | función | inalcanzable (≥1) | % es-PE máx. 1 decimal | PDF propio |
| UOp-6-S (M6) | X = A/B | tarea | «No aplica» | % es-PE máx. 1 decimal; X 3 decimales | HTML |
| UOp-7-S (M7) | X = A/B | estructura | inalcanzable (≥1) | % es-PE máx. 1 decimal | CSV |
| UOp-8-S (M8) | **X = 1 − A/B** | pantalla | inalcanzable (grupos ≥2) | X 2 decimales con coma; % 1 decimal | HTML con capturas |
| UOp-9-S (M9) | X = A/B | función | inalcanzable (≥1) | % entero (`Math.round`) | HTML |

KEM persiste X sin redondear (double) y reproduce en la UI y en la ficha el formato de cada prototipo.
