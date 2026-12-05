# Accesibilidad.Web: frontend Blazor

Interfaz en español para el modelo de accesibilidad (WCAG 2.2 e ISO/IEC 25023). Es una **Blazor Web App (.NET 10)**
con render mode **Interactive Server**, global y sin prerender. Consume `Accesibilidad.Api` mediante un cliente HTTP
tipado. Usa tema oscuro por defecto, tiene modo claro y un sistema de diseño propio (sin Bootstrap).

> Todos los datos de ejemplo y las capturas son **sintéticos**.

## Reglas de diseño aplicadas

| Regla | Cómo se cumple |
|---|---|
| El frontend no calcula | Ninguna página calcula X21, X22, índices ni rangos. `Servicios/Formato.cs` solo da formato a los números que llegan (coma decimal; hasta 4 decimales en proporciones y 2 en porcentajes). La barra de X21 dibuja el valor de la API. |
| Sin umbrales ni clasificaciones fijas | `rangoEtiqueta` se muestra tal cual; si es nula o vale `SinDatos`, se muestra "Sin datos". El color del chip solo acompaña al texto: Básico → peligro, Medio → aviso, Alto → info, Muy alto → éxito, Sin datos → gris. Si `umbral` y `alcanzaUmbral` son nulos, se muestra "Umbral pendiente de definir". Los niveles y perfiles de los formularios salen del catálogo de la API. |
| Cliente tipado | `Servicios/AccesibilidadClient.cs`, con el `HttpClient` inyectado. La URL base sale de `"ApiBaseUrl"` en `appsettings.json`; ninguna página escribe URLs. |
| Errores | Los ProblemDetails se muestran en `BloqueProblema`, y los errores por campo junto a cada campo (`ErrorCampo`, con `aria-invalid` y `aria-describedby`). El **422** de `/resultados` y `/reporte` se muestra como el panel **"Faltan respuestas"** con la lista de pendientes y el botón **"Ir a la matriz"**; no se trata como error. |
| Importación | El modo manual agrega funciones con `POST /evaluaciones/{id}/funciones`. El modo **"Cargar SRS o manual y extraer con IA"** (el que aparece seleccionado al abrir) llama a `POST …/funciones/extraer`, muestra la propuesta editable y, solo tras confirmar, la envía a `POST …/funciones/importar`. |

## Pantallas

| Página | Ruta | Contenido | Endpoints |
|---|---|---|---|
| Mis evaluaciones | `/`, `/evaluaciones` | Cuadrícula de tarjetas (3, 2 o 1 columnas): perfiles, nivel, evaluador, sistema, fecha y botón **Evaluar**. Tiene estado vacío. | `GET /evaluaciones` |
| Crear evaluación | `/evaluaciones/nueva` | Sistema, URL del ambiente, usuario y contraseña (solo si hay URL; la contraseña con botón Mostrar/Ocultar), nivel objetivo (Muy alto, Alto, Medio o Básico) y perfiles en tarjetas con casilla: panel de introducción, qué es, barreras que revisa, cuándo elegirlo y el número de criterios del nivel elegido (lo da la API). Al menos un perfil. Etiquetas visibles y errores junto a cada campo. | `POST /evaluaciones`, `GET /catalogo/criterios-por-perfil` |
| Resumen | `/evaluaciones/{id}` | Breadcrumb, stepper, tarjetas de resumen, datos y botón **Continuar** al primer paso pendiente. | `GET /evaluaciones/{id}`, `GET …/pendientes` |
| Funciones | `…/funciones` | Tabla de verificación (ID, Función, Estado, Acciones; sin origen ni página fuente) con **Confirmar** y **Descartar** en un diálogo accesible y **Editar** (lápiz, también en las descartadas): la fila pasa a modo edición con Función (obligatorio, máx. 80) y Descripción (máx. 300), y los botones Guardar y Cancelar (Esc cancela). Si la función ya tiene respuestas y cambia el nombre, avisa que no se afectan. Bajo 1200 px las acciones muestran solo el ícono. Debajo, a la derecha, **"Ir a la matriz →"**: deshabilitado (con el motivo "Confirma al menos una función para continuar" como tooltip y como texto visible) hasta que haya una función Confirmada; lleva a `…/respuestas`. Sin funciones, "Agregar funciones" va antes de la tabla; con funciones, después. Con respuestas guardadas, un aviso indica que los cambios regeneran los pares de la matriz. | `POST …/funciones`, `PATCH …/funciones/{fid}` |
| Matriz de respuestas | `…/respuestas` | Paso 2. Una pestaña por perfil evaluado; arriba de cada perfil, barra de progreso "respondidos / total" y pares pendientes en la API. Dentro, una sección expandible por función (la primera abierta) con su nombre fijo arriba al desplazarse, y los criterios agrupados por nivel (A, AA, AAA). Cada criterio tiene tres botones de igual tamaño con texto (Cumple, No cumple, No aplica; radios accesibles con flechas) y una observación. Filtros por nivel y por estado. Un criterio compartido por varios perfiles se responde una vez. Ancho máximo 1100 px y 12 px entre filas. Indicador "Cambios sin guardar" y aviso `aria-live`. Aviso si hay funciones sin confirmar (también entran en la matriz). Enlace "Continuar con los idiomas →" cuando no quedan cambios sin guardar. | `GET …/pendientes`, `PUT …/respuestas` |
| Idiomas | `…/idiomas` | Paso 3. Tabla de idiomas con el nombre completo (el código ISO en el `title`) y su estado; editor con un selector de idiomas por fila, sin duplicados. Enlace "Ver resultados →". | `PUT …/idiomas` |
| Resultados | `…/resultados` | Índice general grande; tarjetas de X21 y X22; una tarjeta por perfil con X21 y barra, chip de rango, tabla de niveles, incumplimientos y funciones. | `GET …/resultados` |
| Reporte | `…/reporte` | Datos de la evaluación, resumen, perfiles, detalle y pendientes abiertos del modelo, con enlace al CSV. | `GET …/reporte` |
| Métricas | `/metricas` | Resultados de todas las evaluaciones (índice, X21, X22 y rango por perfil), o "Faltan respuestas". | `GET /evaluaciones`, `GET …/resultados` (una por evaluación) |
| Catálogo | `/catalogo` | Tabla de criterios con filtros por nivel y perfil (solo lectura). | `GET /catalogo/criterios` |
| Configuración | `/configuracion` | Solo lectura: URL de la API, su estado, la versión de la Web y la plataforma. | `GET /catalogo/criterios` (comprobación) |

**Stepper** (1 Funciones · 2 Idiomas · 3 Matriz · 4 Resultados). Cada paso se marca como completo a partir de los
datos, no de las métricas:

- Funciones: hay al menos una función activa.
- Idiomas: hay al menos un idioma requerido.
- Matriz y Resultados: hay funciones activas y `pendientes.total = 0`.

## Extraer funciones desde un SRS o manual

En **Funciones → Agregar funciones** hay un selector de modo. El primero, y el seleccionado por defecto, es
**"Cargar SRS o manual y extraer con IA"** (`Components/Compartidos/ExtraccionFunciones.razor`). El segundo es
**"Escribir manualmente"**: un formulario con Id, Nombre y Descripción, sin página fuente.

1. Elegir un .docx o .pdf (≤ 10 MB; se valida en el navegador y en la API). La extracción arranca sola. Mientras
   dura, una región `aria-live` anuncia "Extrayendo funciones…".
2. La propuesta aparece en una **tabla compacta** (filas de ~40 px, encabezado fijo): ID | Función (en negrita) |
   Descripción (una línea con puntos suspensivos; el texto completo en el `title` y al hacer clic) | Estado
   (Propuesta, Confirmada o Descartada, con texto) | Origen ("Extraída por IA") | Acciones (Confirmar, Descartar y
   un lápiz que abre nombre y descripción en la fila). Las descartadas se ven atenuadas. Con más de 15 funciones se
   muestran 15 y un botón "Mostrar más". Arriba: "X funciones · N descartadas · las descartadas no cuentan en las
   métricas". Bajo 1200 px la descripción va en una segunda línea bajo el nombre y el origen se indica arriba; bajo
   1400 px las acciones muestran solo el ícono (el texto sigue para lectores de pantalla y en el `title`). No hay
   actor ni página fuente: si el LLM los devuelve, se descartan.
   **Idiomas requeridos:** chips con el nombre completo ("Español"; el código va en el `title`) y una X para quitar.
   "Agregar idioma" abre un selector que excluye los ya elegidos. Sin idiomas: "El documento no menciona idiomas.
   Agrega los que el sistema debe soportar." También se ven las notas y advertencias del LLM.
3. **"Confirmar e importar"** abre un diálogo de confirmación y luego llama a `/importar`: cada función va con el
   estado elegido en la tabla (las que no se tocaron, como Propuesta). Hasta ese momento no se guarda nada.
4. **Verificación:** las funciones importadas aparecen en la tabla de verificación con ese estado (origen
   `ImportadoJson`, igual que las del JSON). Se pueden seguir confirmando o descartando; las descartadas siguen en
   la lista, atenuadas, y no cuentan en las métricas.
5. **Continuar a Idiomas:** con al menos una función Confirmada se habilita "Continuar con la selección de idiomas →".
6. Si el extractor falla (501, 502, 503 o 400), se muestra el ProblemDetails. El archivo **se conserva**: se puede
   pulsar "Volver a extraer" o pasar al modo manual y volver sin perder nada, porque ambos modos quedan montados y
   ocultos con `hidden`.

El cliente HTTP de la Web tiene un timeout de 120 s porque la extracción puede reintentar una vez.

## Estructura de estilos

```
wwwroot/
  css/tokens.css   Variables de diseño: colores (por tema), tipografía, radios, espacios, tamaños de toque
  app.css          Reglas (solo usan variables): base, layout, barra lateral, botones, chips, tarjetas,
                   formularios, tablas, paneles, stepper, matriz, diálogo y utilidades
  js/interfaz.js   Tema (data-theme + localStorage), preferencia de barra colapsada y <dialog> modal
Components/
  Layout/MainLayout.razor           Barra lateral (240 px, colapsable a 64 px; barra superior en < 768 px)
  Compartidos/Icono.razor           Íconos SVG en línea, siempre aria-hidden
  Compartidos/ChipRango.razor       Rango (rangoEtiqueta) con ícono, texto y color
  Compartidos/ChipValor.razor       Cumple / No cumple / No aplica / Pendiente / Sin datos con ícono y texto
  Compartidos/EncabezadoEvaluacion  Breadcrumb, título, stepper y tarjetas de resumen
  Compartidos/DialogoConfirmacion   Diálogo modal nativo para confirmar y descartar
  Compartidos/ErrorCampo            Error de la API junto al campo
```

- **Tokens**: `--bg #0B0E14`, `--surface #141924`, `--surface-2 #1B2230`, `--border #263043`, `--text #E6E9F0`,
  `--text-muted #A3ADBF` (7,78:1 sobre `--surface`), `--accent #5B5FE6`, `--accent-hover`, `--success`,
  `--warning`, `--danger`, `--info` y `--focus #93A5FF`. Se agregaron cuatro grupos derivados, cada uno por una
  razón de contraste:
  - `--control-border`: el borde de los controles necesita ≥ 3:1 (1.4.11).
  - `--accent-text`: el acento como texto sobre fondo oscuro daba 3,5:1.
  - `--*-text`: estados usados como texto.
  - `--on-status`: texto oscuro sobre un color de estado sólido.
- **Escala**: tipografía de 12, 14, 16, 20 y 28 px (system-ui, o Inter si está instalada); radios de 12 px en
  tarjetas y 8 px en controles; espaciado en múltiplos de 4 px.
- **Verificación automática**: `tests/…/Unitarias/TokensContrastePruebas.cs` calcula el contraste WCAG de 25 pares en
  cada tema (texto ≥ 4,5:1; bordes de control y foco ≥ 3:1). También comprueba que ambos temas definan las mismas
  variables, que `app.css` no tenga colores fijos y que las hojas tengan las llaves balanceadas.

## Modo claro y oscuro

- El tema oscuro es el predeterminado. El botón **"Modo claro"** de la barra lateral (con `aria-pressed`) cambia el
  atributo `data-theme` de `<html>` entre `dark` y `light`.
- Los dos temas redefinen **las mismas variables** en `tokens.css`. `app.css` no cambia entre temas.
- La elección se guarda en `localStorage` (`acc-tema`). Un script en línea en `App.razor` la aplica antes de pintar,
  así no hay destello del tema equivocado. Si `localStorage` no está disponible, se usa el tema oscuro.
- La barra colapsada también se recuerda (`acc-barra`).

## Accesibilidad de la interfaz

- **Navegación y estructura**:
  - enlace "Saltar al contenido";
  - `<nav aria-label="Navegación principal">` y `<main id="contenido">`;
  - el foco va al `<h1>` en cada navegación;
  - `aria-current="page"` en el ítem activo de la barra y `aria-current="step"` en el paso actual del stepper;
  - breadcrumb como `<nav aria-label="Ruta de navegación">`.
- **Teclado**: todo es operable con Tab, Enter, Espacio y flechas. Las respuestas de la matriz son grupos de radios
  nativos (`fieldset` + `legend`), que se cambian con las flechas. El diálogo es un `<dialog>` nativo con
  `showModal()`: aísla el fondo, mantiene el foco dentro, se cierra con Esc y devuelve el foco al botón que lo abrió.
  No hay trampas de foco.
- **Mensajes**: guardar respuestas, idiomas y funciones anuncia el resultado en regiones `role="status"` /
  `aria-live="polite"` que siempre están en el DOM. Los errores usan `role="alert"`.
- **No solo color**: cada estado lleva texto, y además ícono en rangos, valores, pasos, idiomas y funciones.
- **Íconos**: los decorativos tienen `aria-hidden="true"`. Los botones con nombre ambiguo llevan un texto
  visualmente oculto ("Evaluar *Sistema X*", "Descartar *F-01 …*").
- **Foco**: `outline` de 2 px con `--focus` en todos los controles.
- **Tamaños**: los botones, la navegación y los controles miden 44 px de alto. Los controles densos (botones chicos,
  opciones de la matriz) miden entre 32 y 40 px, por encima del mínimo de 24 px.

## Cómo levantar API y Web

```bash
# Terminal 1: API (http://localhost:5062, Swagger en /swagger)
dotnet run --project src/Accesibilidad.Api
# Terminal 2: Web (http://localhost:5080)
dotnet run --project src/Accesibilidad.Web
```

Para otra URL de API: `"ApiBaseUrl"` en `appsettings.json`, o `dotnet run --project src/Accesibilidad.Web -- --ApiBaseUrl http://localhost:5099`.

## Prueba manual de los criterios de aceptación

1. **Mis evaluaciones** → **+ Crear evaluación**: escriba un sistema sintético, elija Nivel objetivo = Medio (evalúa A), marque
   *Visual* y pulse **Crear evaluación**.
2. **Funciones**: Id = `F-01` y un nombre → **Agregar función**.
3. **Resultados** (paso 4): aparece el panel "Faltan respuestas" con 24 pendientes y el botón "Ir a la matriz".
4. **Idiomas**: **Agregar idioma** dos veces: `es` (Requerido + Implementado) y `en` (solo Requerido) → **Guardar idiomas**.
5. **Matriz**: "Completar pendientes visibles con **Cumple**", ponga 2.1.1 en **No cumple** y pulse **Guardar**.
   Debe anunciarse "Registradas: 24 · Actualizadas: 0".
6. **Resultados**: Visual X21 = 0, chip **Básico**, X22 = 0,5 e índice **25 %**.
7. **Matriz**: 2.1.1 → **Cumple** → **Guardar** ("Actualizadas: 1"). **Resultados**: X21 = 1, **Medio** e índice **75 %**.

### Verificación automática

- `dotnet test`:
  - `ClienteWebPruebas`: cliente tipado y DTOs contra la API en memoria.
  - `TokensContrastePruebas`: contrastes y validez de los CSS.
- `herramientas/recorrido_ui.py`: recorre los pasos anteriores **a través de la interfaz real** (Edge headless con el
  protocolo DevTools). Además comprueba la accesibilidad:
  - el breadcrumb, `aria-current` (página y paso) y el stepper;
  - el panel 422;
  - los radios operados con flechas, el indicador de cambios y la región `aria-live`;
  - en el diálogo: que el foco entre, que Esc lo cierre y que el foco vuelva;
  - el error junto al campo, el modo claro (`aria-pressed`) y la barra colapsable (`aria-expanded`).

  Son 29 comprobaciones; todas pasaron el 15/11/2026.
- `herramientas/capturas_ui.py`: siembra cuatro evaluaciones sintéticas y genera `docs/capturas/escritorio` (1440 px,
  17 imágenes; incluye modo claro, diálogo y barra colapsada) y `docs/capturas/movil` (390 px, 13 imágenes).

## Pendientes y cambios pedidos al backend

| # | Estado | Descripción |
|---|---|---|
| B-1 | Abierto | El Swagger no documenta las respuestas de casi ningún endpoint ni los enums. Solo `importar` y el nuevo `GET /evaluaciones` declaran su respuesta. |
| B-2 | **Bug abierto** | `fecha` y `fechaRegistro` pierden la `Z` (UTC) al leerse de SQLite. Las tarjetas solo muestran el día, pero un cliente podría interpretar la hora como local. |
| B-3 | Abierto | Los 400 de validación de la API no traen `type` ni `traceId`. |
| B-4 | **Resuelto** | Se agregó `GET /evaluaciones` (resumen: id, sistema, nivelObjetivo, perfilesEvaluados, evaluador, fecha) en `Accesibilidad.Api/Consultas/ConsultaEvaluaciones.cs`, con la prueba `Listar_evaluaciones_devuelve_el_resumen_sin_detalle`. |
| B-5 | Abierto | No hay un endpoint de matriz completa; la Web usa `pendientes ∪ respuestas`. |
| B-6 | Abierto | `GET /evaluaciones/{id}` incluye las respuestas de funciones descartadas; la Web las oculta. |
| B-8 | Nuevo | La API no tiene **fecha de actualización**. La tarjeta muestra la *fecha de la evaluación* y la rotula como "Fecha". |
| B-9 | Nuevo | La API no expone su **versión**; Configuración lo indica. |
| B-10 | Nuevo | **Métricas** hace una consulta de resultados por evaluación (hasta 4 en paralelo). Un `GET /metricas` agregado evitaría N llamadas. |
| W-1 | Abierto | No se pueden editar funciones (solo confirmar y descartar) ni cargar evidencia. |
| W-2 | Supuesto | Los cuatro valores de respuesta están fijos en la matriz (la API no los publica; ver B-1). Los nombres legibles de los perfiles ("Física", "Auditiva-habla") son solo presentación. |
| W-3 | Supuesto | La cultura de presentación es `es` (coma decimal). |
| W-4 | Supuesto | Se agregó "Catálogo" a la barra lateral, además de Evaluaciones, Métricas y Configuración, para que siga accesible. |
| W-5 | No hecho | No se ejecutó axe-core sobre la interfaz: el entorno no permitió cargarlo desde la CDN. La accesibilidad se verificó con `recorrido_ui.py` y `TokensContrastePruebas`. |
