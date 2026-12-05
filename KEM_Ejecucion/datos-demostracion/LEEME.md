# Datos de demostración reemplazables

Esta carpeta separa los **recursos de demostración** de la lógica de las métricas (decisión D-21). La API la lee
según `Kem:DatosDemostracion:Ruta` (por defecto `../../datos-demostracion` desde `src/KEM.Api`). Los archivos se leen
en cada solicitud: **sustituirlos no requiere recompilar ni reiniciar**, ni cambia fórmulas, reglas o cálculos.

> **Actualización 2026-12-05 (recursos reales de la autora).** Los inventarios (`inventarios/`), la documentación web
> de ULe-1-G y los alcances de ULe-2-S, ULe-4-S, UOp-4-S, UOp-7-S, UOp-8-S y UOp-9-S proceden del paquete de la autora
> (respaldo de los anteriores en `respaldos/datos-demostracion-2026-12-05/`). Productos: UAp/ULe → SIGES – Gestión
> Comercial; UOp/Estética → SIGES – Flota Vehicular. Ningún archivo contiene respuestas ni resultados. Los recursos
> propuestos o pendientes de validación se rotulan como tales (ver `docs/PENDIENTES_METODOLOGICOS.md`, P-R1…P-R4).
> Desde la V3, UOp-6-S usa las ocho tareas del índice real de Flota (sin maquetas), ULe-4-S incluye `ayudasPasos` y
> `srs/{MetricaId}.json` configura el SRS de referencia descargable (`archivo`, `etiqueta`).
>
> Auxiliares (no son contratos de alcance): `referencias-apoyo.json` (URLs de la autora),
> `ULe-2-S/observaciones-campos.auxiliar.json`, `ULe-4-S/alcance.propuesto.json` (original del paquete; el activo
> `alcance.json` añade `sistemaUrl`, `soporteUrl` y `ayuda` por tarea tomados de `referencias-apoyo.json`).

## Procedimientos de los incrementos 4–6 — `{MetricaId}/`

Cada métrica con procedimiento propio lee su carpeta `datos-demostracion/{MetricaId}/` (reemplazable sin recompilar):

- `alcance.json`: alcance ilustrativo copiado de los datos del propio prototipo (rótulo «Datos ilustrativos del
  prototipo …; no son datos reales de SIGES; reemplazables»). Campos comunes: `metrica`, `etiqueta`, `ilustrativo`,
  `sintetico`, `sistema`.
- `imagenes/`: capturas referenciadas por nombre (PNG/JPG/WEBP; SVG solo para maquetas de demostración, revisadas sin
  scripts ni recursos externos). ≤ 12 MB por imagen; el JSON ≤ 2 MB.
- Al iniciar una evaluación se copia el alcance y su **huella** (SHA-256 del JSON y las imágenes). Si después se
  sustituyen los archivos, la evaluación existente no cambia: la interfaz muestra «Actualizar alcance» y solo esa
  acción explícita (reinicio controlado de esa métrica) aplica los nuevos recursos.

### ULe-2-S (L_M2) — `ULe-2-S/alcance.json`

```json
{ "metrica": "ULe-2-S", "etiqueta": "…", "ilustrativo": true, "sintetico": false,
  "sistema": "SIGES – Flota Vehicular", "ejemplo": true,
  "pantallas": [ { "id": "reg", "nombre": "Registrar vehículo", "tarea": "…", "frecuencia": "Alta", "criticidad": "Alta",
                   "priorizada": true, "conEntradaDatos": true,
                   "capturas": [ { "id": "reg-principal", "nombre": "Principal", "imagen": "reg-principal.png" } ],
                   "campos": [ { "id": "reg1", "nombre": "Placa", "seccion": "Datos del vehículo",
                                 "captura": "reg-principal", "ubicacion": [6.5, 39.8, 40.5, 12.5] } ] } ] }
```

Solo entran pantallas priorizadas, con entrada de datos y frecuencia y criticidad altas (filtro del prototipo).
`ubicacion` = [izquierda, arriba, ancho, alto] en % de la imagen (opcional).

`ULe-2-S/deteccion-simulada.json` — **SIMULACIÓN** de «Detectar etiquetas» (A-04): `{ "metrica": "ULe-2-S",
"capturas": { "<idCaptura>": [ { "nombre", "seccion", "ubicacion" } ] } }`. No se analiza la imagen. En el alcance
ilustrativo coincide con los campos existentes (no añade duplicados); las capturas nuevas no tienen candidatos.

**Recursos definitivos que debe aportar la autora:** lista priorizada de pantallas de SIGES con entrada de datos,
capturas reales por pantalla y (opcional) los campos y su ubicación.

### ULe-4-S (L_M4) — `ULe-4-S/alcance.json`

```json
{ "metrica": "ULe-4-S", "etiqueta": "…", "ilustrativo": true, "sintetico": false,
  "sistema": "SIGES – Flota Vehicular", "fuente": "Inventario ilustrativo",
  "modulos": [ { "id": "vehicle", "nombre": "Vehículo" } ],
  "tareas": [ { "id": "v1", "modulo": "vehicle", "nombre": "Dar de baja un vehículo", "criticidad": "Alta",
                "frecuencia": "Baja", "priorizada": true, "pasos": ["…", "…"], "dato": null, "captura": "v1.png" } ] }
```

Las tareas `priorizada: true` quedan seleccionadas al iniciar; `captura` (opcional) es la imagen de apoyo en
`ULe-4-S/imagenes/`. Campos opcionales: `sistemaUrl` y `soporteUrl` (raíz) y `ayuda` (por tarea): enlaces http(s) que se
abren en una pestaña nueva; abrir la ayuda registra el paso como «Con ayuda». **Activo desde 2026-12-05:** 4 tareas de
SIGES – Gestión Comercial (pasos propuestos, P-R1). Los datos actuales son los ilustrativos del prototipo L_M4 (no son datos reales de SIGES).

**Recursos definitivos que debe aportar la autora:** tareas priorizadas reales con sus pasos (y dato de entrada si
aplica) y una captura de apoyo por tarea.

### UOp-4-S (M4) — `UOp-4-S/alcance.json`

```json
{ "metrica": "UOp-4-S", "etiqueta": "…", "ilustrativo": true, "sintetico": false, "sistema": "SIGES – Flota Vehicular",
  "pantallas": [ { "id": "UI-01", "nombre": "Listado de vehículos", "modulo": "Vehículo", "submodulo": "Ver vehículos",
                   "criticidad": "Alta", "frecuencia": "Alta", "captura": "UI-01.svg" } ] }
```

Criticidad y frecuencia ∈ {Alta, Media, Baja} (por defecto Media); `id` por defecto `UI-NN`. Las capturas actuales son
**maquetas SVG** del prototipo (no capturas reales).

**Recursos definitivos que debe aportar la autora:** inventario de pantallas del alcance y una captura real (PNG/JPG/
WEBP/GIF) por pantalla.

### UOp-5-S (M5) — `UOp-5-S/monitoreo-propuesto.json` (opcional, auxiliar)

Sin alcance: el evaluador registra las funciones. Si existe el archivo auxiliar
`{ "metrica": "UOp-5-S", "sistema": "…", "funciones": [ { "nombre": "…", "estadoAComprobar": "…" } ] }`, el botón
«Cargar funciones propuestas» agrega las que no estén registradas (sin respuestas). Actual: 4 funciones propuestas de
Flota (P-R3).

### UOp-6-S (M6) — `UOp-6-S/alcance.json` y `UOp-6-S/referencias.json`

`referencias.json` (`{ "metrica": "UOp-6-S", "manualUrl": "https://…" }`) es el repositorio general que abre
«Consultar procedimiento» cuando la tarea no tiene manual específico; no forma parte del alcance ni de su huella.
El formato vigente está en «Campos V3» (al final); el ejemplo siguiente muestra la estructura base.


```json
{ "metrica": "UOp-6-S", "etiqueta": "…", "ilustrativo": true, "sintetico": false, "sistema": "SIGES – Flota Vehicular",
  "fuente": "Inventario ilustrativo",
  "modulos": [ { "id": "vehicle", "nombre": "Vehículo" } ],
  "tareas": [ { "id": "v1", "modulo": "vehicle", "nombre": "Dar de baja un vehículo", "criticidad": "Alta",
                "frecuencia": "Baja", "priorizada": true, "pasos": ["…"], "captura": "v1.png" } ] }
```

Reglas (`normalizeScope` del prototipo): módulos con id y nombre únicos; cada tarea con id único, módulo existente,
nombre, criticidad y frecuencia ∈ {Alta, Media, Baja} y al menos un paso; las tareas `priorizada: false` se excluyen.
`captura` (opcional) es un archivo de `UOp-6-S/imagenes/`; `capturaReferencia` (por defecto `true`) muestra el título
«Vista de referencia» (desde la V3 la interfaz de M6 no muestra imágenes). «Cargar inventario previo» recarga este
archivo.

**Pendiente de la autora:** comprobar los procedimientos y definir criticidad/frecuencia faltantes (P-R5).

### UOp-7-S (M7) — `UOp-7-S/alcance.json`

```json
{ "metrica": "UOp-7-S", "etiqueta": "…", "ilustrativo": true, "sintetico": false, "sistema": "SIGES – Comercial",
  "pantallas": [ { "id": "P01", "nombre": "Nueva venta", "tarea": "Registrar una venta", "frecuencia": "Alta",
                   "criticidad": "Alta", "captura": "P01.svg" } ],
  "estructuras": [ { "id": "E1", "pantalla": "P01", "nombre": "Datos generales", "tipo": "Sección",
                     "perteneceA": "Nueva venta", "ubicacion": [2.5, 18.4, 95, 18.4] } ] }
```

Reglas (`validate` del prototipo): ids únicos; cada pantalla con nombre, tarea, frecuencia, criticidad y captura
(archivo de `UOp-7-S/imagenes/`); cada estructura con pantalla existente, nombre y `ubicacion` [x, y, ancho, alto] en %
(0–100, ancho y alto > 0, dentro de la imagen). Los datos actuales son los del prototipo M7: sistema **«SIGES –
Comercial»** y captura **maqueta SVG** (no real; P-11). «Cargar alcance» recarga este archivo.

**Recursos definitivos que debe aportar la autora:** pantallas priorizadas reales, sus estructuras (tipo, pertenencia
y ubicación) y una captura real por pantalla.

### UOp-8-S (M8) — `UOp-8-S/alcance.json`

```json
{ "metrica": "UOp-8-S", "etiqueta": "…", "ilustrativo": true, "sintetico": false, "sistema": "SIGES – Flota Vehicular",
  "alcance": "Vehículo y Mantenimiento",
  "pantallas": [ { "id": "UI-01", "nombre": "Listado de vehículos", "modulo": "Vehículo", "submodulo": "Ver vehículos",
                   "captura": "UI-01.svg" } ] }
```

Reglas (`validate` del prototipo): al menos una pantalla; ids únicos (por defecto `UI-n`); cada pantalla con captura
(archivo de `UOp-8-S/imagenes/`). Se incluyen todas las pantallas, sin priorización. **Solo se leen `sistema`, `alcance`
y `pantallas`**: los grupos, marcas y notas que traía el prototipo no se cargan (M-06); el evaluador forma los grupos.
Las capturas actuales son las 12 **maquetas SVG** del prototipo (no capturas reales). «Cargar inventario o avance»
recarga este archivo.

**Recursos definitivos que debe aportar la autora:** inventario de pantallas del alcance (módulo y submódulo) y una
captura real por pantalla.

### UOp-9-S (M9) — `UOp-9-S/alcance.json`

```json
{ "metrica": "UOp-9-S", "etiqueta": "…", "ilustrativo": true, "sintetico": false, "sistema": "SIGES – Flota Vehicular",
  "formasEntrada": ["Teclado", "Mouse", "Voz"],
  "catalogoFormasEntrada": ["Teclado", "Mouse", "Voz", "Pantalla táctil", "Lector de códigos", "Lápiz digital"],
  "modulos": [ { "id": "vehicle", "nombre": "Vehículo" } ],
  "funciones": [ { "id": "vehicle-0", "modulo": "vehicle", "nombre": "Consultar vehículos", "priorizada": true } ] }
```

Reglas (`valid`/`setScope` del prototipo): 1–12 formas de entrada únicas no vacías (≤ 50 caracteres); módulos con id
único; funciones con id único y módulo existente; las `priorizada: false` se excluyen. `catalogoFormasEntrada`
(opcional) son las opciones del diálogo «Formas de entrada» (por defecto, las del prototipo). Sin imágenes. Los datos
actuales son las 10 funciones ilustrativas del prototipo M9 (no son datos reales de SIGES).

**Recursos definitivos que debe aportar la autora:** funciones priorizadas reales por módulo y las formas de entrada
apropiadas para el producto.

## Inventarios de funciones — `inventarios/{MetricaId}.json`

| Archivo | Métrica | Uso en la interfaz |
|---|---|---|
| `ULe-1-G.json` | ULe-1-G · Completitud de la documentación de usuario | Botón «Obtener funciones» (sin SRS ni IA); también la extracción **simulada** opcional |
| `UAp-1-G.json` | UAp-1-G · Completitud de la descripción | Botón «Cargar funciones candidatas» (exige SRS confirmado) |

Formato (se admiten comentarios `//`):

```jsonc
{
  "metrica": "ULe-1-G",                       // debe coincidir con el nombre del archivo
  "etiqueta": "Texto del aviso visible",      // se muestra al evaluador y en la ficha
  "sintetico": false,                         // true solo para fixtures sintéticos
  "funciones": [
    { "nombre": "Nombre de la función (≤ 250)", "referencia": "Opcional (≤ 250)" }
  ]
}
```

Reglas: entre 1 y 500 funciones; archivo ≤ 1 MB. Los duplicados (sin distinguir mayúsculas, tildes ni espacios) se
omiten al cargarlos, igual que en la importación manual de los prototipos.

Para UAp-1-G el inventario debe representar las **funciones existentes** del producto, no solo las encontradas en el SRS
evaluado (así se detectan funciones existentes sin descripción).

## Documentación web — `documentacion/{MetricaId}.json`

Documentación de usuario publicada en la web (solo **ULe-1-G**, adaptación A-03). Mientras el evaluador no elija otra
modalidad, KEM propone este enlace; en «Revisar documentación» aparece el botón «Consultar documentación», que abre la
URL en una pestaña nueva. KEM **no descarga, no indexa ni envía** el contenido de la URL.

```jsonc
{
  "metrica": "ULe-1-G",          // debe coincidir con el nombre del archivo
  "modalidad": "EnlaceWeb",      // única modalidad configurable (los archivos los adjunta el evaluador)
  "nombre": "Repositorio de ayuda de SIGES – Flota Vehicular",   // ≤ 200 caracteres
  "url": "https://soporteflota.tsolperu.com/repositorio/"        // absoluta http/https, ≤ 2000, sin usuario:clave
}
```

El archivo actual contiene la URL indicada por la autora para SIGES – Flota Vehicular (no es un dato sintético).
Para otro producto, cambie `nombre` y `url` o elimine el archivo (el evaluador puede escribir la URL o adjuntar un
archivo en «Preparar evaluación»). Una configuración inválida se ignora y no bloquea la evaluación.

## Documentos — `documentos/`

Documentos sintéticos para probar manualmente la carga, el visor y la búsqueda:

- `SRS_SINTETICO_demostracion.md`: SRS de demostración (ULe-1-G: extracción simulada; UAp-1-G: documento de referencia).
- `MANUAL_SINTETICO_demostracion.md`: documentación de usuario de demostración (ULe-1-G).

Los documentos se adjuntan desde la interfaz (no se cargan automáticamente). Los documentos reales de la autora
pueden guardarse aquí localmente; esta carpeta no debe publicarse si contiene documentos reales.

## Campos V3

- `ULe-4-S/alcance.json` · por tarea, opcional `ayudasPasos`: un `{ "texto", "capturaUrl" }` por paso (solo http/https).
- `UOp-6-S/alcance.json` · por tarea, `manualUrl` (específico) y `consulta`; `pasos`, `criticidad` y `frecuencia` pueden quedar vacíos si hay referencia al manual.
- `srs/{MetricaId}.json` · `{ "metrica", "archivo", "etiqueta" }`; el archivo está en la misma carpeta (máx. 20 MB).

## Ayudas por paso — `ULe-4-S/ayudas-por-paso.json` (QA 2026-12-05)

Contenido de «Mostrar ayuda». Se enlaza con `alcance.json` por id de tarea y orden de paso (1..n; si no coinciden se informa un error).
Cada paso aporta texto e imágenes locales de `ULe-4-S/imagenes/` (`imagenes` e `imagenesExternasArchivos`); un archivo ausente se
señala en el diálogo. Reemplaza a `ayudasPasos` cuando el archivo existe.

## Incremento 7 — recursos extraídos de los prototipos (2026-12-05)

Extraídos por script desde los HTML originales (sin modificarlos); sustituibles sin recompilar.

| Carpeta | Archivos | Contenido |
|---|---|---|
| `UAp-2-S/` | `alcance.json`, `catalogo.json` | 24 tareas del SRS de Gestión Comercial (6 áreas), 12 priorizadas, enlaces al manual; SRS en `srs/` |
| `UAp-3-S/` | `alcance.json`, `catalogo.json` | 4 puntos de entrada con sus URL |
| `ULe-3-S/` | `alcance.json`, `catalogo.json` | Catálogo de 1 203 mensajes del backend (745 errores candidatos), resultados simulados de Semgrep/LLM |
| `UOp-2-G/` | `alcance.json`, `catalogo.json` | 354 mensajes de Flota Vehicular (166 textos recuperados), situaciones y preguntas de instrucción |
| `UOp-1-G/` | `tareas.json`, `imagenes/T0n_nn.ext` | 6 tareas con sus pasos; 61 capturas (SHA-256 verificado). Las rutas `imagenes/T01/01.png` del JSON se resuelven a `T01_01.png` (el repositorio de recursos no admite subcarpetas) |
| `UIn-1-S/` | `alcance.json`, `imagenes/` | 5 pantallas con puntaje CALISTA precalculado, rigor y umbrales del prototipo (no normativos, P-I7-01) |

La extracción, la clasificación y la consulta CALISTA son **simuladas**: se leen los resultados guardados en estos archivos; no se llama a ningún LLM ni servicio externo.

## UOp-3-S — Personalización funcional (2026.12-inc8)

| Carpeta | Archivos | Contenido |
|---|---|---|
| `UOp-3-S/` | `catalogo.json`, `alcance.json`, `imagenes/` | `catalogo.json` es el JSON `functions-data` del prototipo sin cambios, salvo `data` (Base64) sustituido por `file`. Contiene 6 funciones (P01–P05 parámetros AdminTI, C01 catálogo de actividades), sus evidencias de código, pasos y `base_url` del ambiente QA. `alcance.json` las preselecciona en el orden del prototipo. Hay 2 capturas de C01 con SHA-256 verificado |
