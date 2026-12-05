# Sistema de diseño — KEM · Fase de ejecución

Fuente: auditoría de los 10 prototipos HTML de `Prototipo_KEM` (solo lectura). Implementación:
`src/KEM.Web/wwwroot/css/kem-tokens.css` (tokens) y `kem.css` (reglas globales).

## 1. Referencia base y conflictos

Los prototipos forman **dos familias visuales** coherentes en marca pero con diferencias de detalle:

| Aspecto | Familia A: L_M1, AR_M1 | Familia B: L_M2, L_M4, M4–M9 |
|---|---|---|
| Fuente | `15px/1.5 Inter, system-ui, sans-serif` | `14px Inter, system-ui, -apple-system, …` |
| `--muted` | **#526078** | #68758b |
| Bordes | `--line` **#e0e4ed** | `--border` #e5e9f2 |
| Foco | 3px **#6657ea**, offset 2px | 3px #a5b4fc, offset 3px |
| Paso activo (lateral) | fondo #312e63, círculo cuadrado (7px) #4f46e5 | fondo #332f60, círculo redondo #8078fc |
| Botón | 650, padding 7×12, borde #cfd5e5 | 550, padding 10×15, borde `--border` |
| Encabezados de tabla | fondo #f2f3f8, texto #36415b | fondo #f9fafc, mayúsculas 10px |
| Subtítulo de marca | «KEY EVALUATION MODEL» | también «SOFTWARE QUALITY FRAMEWORK» (L_M4, M6, M9) y «QUALITY EVALUATION FRAMEWORK» (M8) |

**Decisión:** se adopta la **Familia A (L_M1/AR_M1) como base**, porque:
1. son los prototipos más recientes y completos (visor documental, diálogos, accesibilidad);
2. su `--muted` #526078 ofrece mayor contraste sobre blanco que #68758b (requisito de contraste §6);
3. su foco #6657ea es el exigido por el entregable 4.4;
4. coincide con los tokens del entregable 4.1, verificados contra los HTML.

Se conservan de la Familia B los elementos sin equivalente en A: `.badge`, `.chip`, `.eyebrow`, `.progress-track`,
`.formula`, `.notice` de advertencia, `--green`, `--amber`. Las particularidades de cada métrica (carrusel de M8, matriz
de M9, etc.) se preservarán en sus componentes específicos cuando se migren.

## 2. Tokens verificados

| Token | Valor | Fuente |
|---|---|---|
| `--primary` | #4f46e5 | Todos los prototipos (M8: `--p`) ✔ entregable 4.1 |
| `--primary-hover` | #4038c7 | L_M1 `.btn.primary:hover` |
| `--primary-text` | #3931a2 | L_M1/AR_M1 |
| `--soft` | #f1efff | L_M1/AR_M1 |
| `--ink` | #182238 | Todos |
| `--muted` | #526078 | L_M1/AR_M1 (B: #68758b) |
| `--line` | #e0e4ed | L_M1/AR_M1 (B: #e5e9f2) |
| `--bg` | #f5f6fb | Todos ✔ |
| `--side` | #151c30 | L_M1/AR_M1 (`--dark` en B) ✔ |
| `--pass` / `--gap` / `--error` | #166040 / #814704 / #a52d42 | L_M1 `.pass`, `.gap`, `.error` |
| `--green` / `--amber` | #178365 / #ac6815 | L_M2, M4, M5, M7 (M8: #167b60; M9 amber #a66718) |
| Fuente | Inter, system-ui, sans-serif | Todos ✔ (ningún prototipo carga Inter como webfont: se usa si está instalada) |
| Radios | panel 13px · métrica 9px · botón 8px · campo 7px | L_M1 |
| Barra lateral | 235px (195px ≤ 1040px; estática ≤ 750px) | L_M1 (B: 190px ≤ 1050px, estática ≤ 720px) |
| Sombra diálogo | `0 18px 55px #151c3044`, fondo `#151c306b` | L_M1 |
| Logo | 35×35, borde 2px #a5a0ff, radio 11px, «K» | Todos |

## 3. Componentes Blazor compartidos

| Componente | Origen visual | Uso |
|---|---|---|
| `Layout/MainLayout` | `.sidebar`, `.topbar`, `.breadcrumb`, `.wrap` (L_M1) | Estructura global con secciones rellenables |
| `SidebarStepNav` / `FlujoEjecucionNav` | `.nav`, `.circle`, `aria-current=step` | Pasos numerados; bloqueados con `aria-disabled` y motivo |
| `Breadcrumb` | «KEM / … / **actual**» | Ruta de navegación |
| `KemPanel` | `.panel` | Paneles blancos |
| `AlertBox` | `.notice` (L_M1) y aviso ámbar (M4) | Info, advertencia, error, éxito con `aria-live` |
| `ProgressBar` | `.progress-track/.progress-fill` (M4) | Progreso con `role=progressbar` |
| `AvailabilityBadge` | `.badge` (M4) | Implementada / pendiente con prototipo / sin prototipo |
| `MetricCard` | `.choice` (L_M1) | Fila de métrica seleccionable |
| `SubcharacteristicSelector` | `.panel` + `.choice` | Unidad de selección con preselección |
| `SelectionSummary` | `.metrics/.metric/.metric.result` | Cifras de selección |
| `MetricIntroduction` | `.guide-body` (L_M1) + `.formula` (M7/M8) | Cuadro introductorio estandarizado |
| `FormulaBox` | `.formula` (M7) | Presentación de fórmula (sin cálculo) |
| `EstadoBadge` | `.badge` (M4) | Estado de la métrica en la ejecución |
| `Pages/Panel` | `.metrics`, `.panel`, tablas L_M1, `.progress-track` | Panel de ejecución con progreso por subcaracterística y total |
| `Pages/EjecucionMetrica` | `MetricIntroduction` + `.actions` | Acceso directo, anterior/siguiente, retorno al panel, host del flujo de la métrica |
| `KemDialog` | `dialog`, `.dialog-header/body/footer` (L_M1) | Modal accesible (Escape, foco inicial) |
| `Icono` | SVG de trazo de L_M1 (objetivo, persona, ruta) | Iconografía |

Pendientes de crear con su métrica: tablas editables, carga de evidencias (`.file-trigger`), visor documental,
tarjeta de resultado A/B/X y descarga de ficha.

## 4. Cuadro introductorio (`MetricIntroduction`)

Los prototipos muestran el cuadro «Indicaciones» con campos distintos; se conservan **tal cual**, en su orden:

| Métrica | Campos del original |
|---|---|
| UAp-1-G, ULe-1-G | Objetivo · Quién evalúa · Navegación (lista) |
| ULe-2-S | Objetivo · ¿Quién evalúa? · Navegación (párrafo) |
| ULe-4-S | «Antes de comenzar» · Quién participa · Cómo realizar la tarea · Cuándo cuenta como comprendido |
| UOp-4-S | Resumen · ¿Quién debe realizar la evaluación? · Antes de comenzar |
| UOp-5-S | Resumen · ¿Quién debe evaluar? · Pasos · Navegación |
| UOp-6-S | Objetivo · Quién debe evaluar · Cómo realizar la evaluación · nota final |
| UOp-7-S | Resumen · ¿Quién debe responder? · Antes de comenzar · Navegación · Fórmula |
| UOp-8-S | Resumen · Objetivo · ¿Quién evalúa? · Pasos de evaluación · Navegación · Fórmula |
| UOp-9-S | Subtítulo · Objetivo · Quién debe evaluar · pasos 1–3 |

Campos sin dato en el original (requisitos previos, entradas/evidencias) quedan vacíos; no se inventan. Las negritas
internas de M6/M7 se conservan como texto plano (pendiente menor de fidelidad tipográfica).

## 5. Accesibilidad
Foco visible 3px #6657ea · enlace «Saltar al contenido» · `aria-current=step` · `aria-live` en avisos y resumen ·
etiquetas explícitas en controles · diálogos con `aria-labelledby` y cierre con Escape · diseño responsive (1040/750/485 px).

## 6. Verificación visual
Capturas locales de la Web (navegador integrado, 2026-12-04) comparadas con los prototipos: barra lateral, logo,
pasos, topbar, paneles, avisos y cuadro de indicaciones mantienen colores, tipografía y patrones de L_M1/AR_M1.

## 7. Incremento 3 — procedimiento de revisión de funciones
- Identidad: marca «KEM» + subtítulo **«KEY EVALUATION MODEL»** (como L_M1/AR_M1); descripción del framework como
  `title`. Pie lateral «USABILIDAD» (los prototipos dicen «CAPACIDAD DE INTERACCIÓN»; corregido por la autora).
- Barra lateral: bajo «FASE DE EJECUCIÓN» se añade **«PROCESO DE EVALUACIÓN»** con los cuatro pasos de L_M1/AR_M1
  como botones (`.nav button.nav-item`, deshabilitados según `allowed()`).
- Barra superior: «Indicaciones» + «Volver al panel» (L_M1 `#showGuide`).
- Reglas CSS copiadas del `<style>` de L_M1/AR_M1 a `kem.css` (sección «Incremento 3»): `.manual-tools`,
  `.file-control/.file-trigger`, `.choice`, `.checks`, `.ref`, `.empty`, `.observation`, revisión (`#reviewBar`,
  `#reviewQuestion`, `#reviewChoices`, `#reviewName` → clases `review-*`), visor (`.manual-dialog` 860 px,
  `.manual-page-view`, `.viewer-*`, `.pager`, capas PDF, `mark`, `.word-paper`). Sin colores nuevos.
- Iconos añadidos a `Icono.razor` desde los SVG del prototipo: `clip` (adjuntar), `libro` (abrir visor), `descargar`.
- Aviso de datos de demostración con `.notice.warn` (no existe en L_M1; se reutiliza la variante de M4).
- Componentes nuevos: `VisorDocumento.razor`, `Metricas/RevisionFunciones/FlujoRevisionFunciones.razor`,
  `FlujoULe1G.razor`, `FlujoUAp1G.razor`.

## 8. Incrementos 4–6 — procedimientos con capturas

- Base `FlujoProcedimientoBase<TDto,TAccion>`: misma barra lateral «PROCESO DE EVALUACIÓN» (`nav-item`/`circle`),
  herramientas «Indicaciones» · «Reiniciar evaluación» · «Volver al panel», `KemDialog` + `MetricIntroduction` al
  entrar; acciones encoladas y descarte de respuestas de otra métrica (I-01).
- Clases nuevas en `kem.css` (sin colores nuevos fuera de los tokens, salvo el resaltado del campo activo #e11d48 y
  la porción B − A #f59e0b tomados de las leyendas de los prototipos): `proc-head`, `proc-grid` (1 columna < 900 px),
  `proc-select`, `proc-form`, `captura` / `captura.marcable`, `campo-box` / `campo-box.activa`, `kem-marca`,
  `captura-tools`, `link-btn`, `paste-zone`, `dist-bar` / `dist-a` / `dist-b`, `kem-dialog.wide-dialog`.
- JS mínimo en `kem.js` (sin lógica de evaluación): `kemMarcado.iniciar/leer/limpiar` (recuadro en % sobre una
  captura) y `kemPegado` (pegar una imagen del portapapeles en un `InputFile`).
- Componente `ImagenConMarcas` (captura + recuadros de campos).
