# Modelo de Accesibilidad: núcleo de evaluación

Núcleo (API REST) del sistema para evaluar la accesibilidad de aplicaciones web con un modelo basado en
**WCAG 2.2** y en las métricas **UAc-1-G (X21)** y **UAc-2-S (X22)** de **ISO/IEC 25023**.

Esta etapa incluye el dominio, el catálogo de criterios, el cálculo de métricas, la clasificación, la persistencia,
la API, el reporte y las pruebas. **No incluye**: la extracción con LLM, los pesos por nivel, la interfaz gráfica
ni el análisis automático con Axe-Core (solo están las interfaces).

> Todos los datos de ejemplo y de prueba son **sintéticos**. El repositorio no contiene datos de ninguna aplicación real.

---

## 1. Estructura

```
ModeloAccesibilidad.sln
Directory.Build.props            TFM y opciones comunes (net10.0, nullable)
nuget.config                     Fuente local: solo nuget.org (aísla de la configuración global del equipo)
Datos/criterios_catalogo.json    Catálogo de 86 criterios (se copia a bin/Datos)
herramientas/generar_catalogo.py Genera el catálogo desde el libro Excel de criterios
herramientas/recorrido_ui.py     Recorrido automático de aceptación y accesibilidad por la interfaz Web (Edge headless)
herramientas/capturas_ui.py      Capturas de escritorio y móvil con datos sintéticos (→ docs/capturas)
herramientas/cdp_edge.py         Control mínimo de Edge/Chrome por DevTools (usado por los recorridos y capturas)
herramientas/recorrido_extraccion_ui.py  Recorrido de la vía automática del paso 2 por la interfaz (con el simulador)
herramientas/simulador_groq.py   Simulador local de chat/completions (sin LLM real)
herramientas/generar_fixtures_documentos.py  Genera los .docx y .pdf sintéticos de tests/fixtures
docs/capturas/                   Capturas de la interfaz (escritorio 1440 px y móvil 390 px)
src/
  Accesibilidad.Dominio          Enums y entidades (Evaluacion, Criterio, Funcion, Respuesta, IdiomaEvaluado)
  Accesibilidad.Aplicacion       CalculadorMetricas, GeneradorReporte, servicios, puertos (interfaces), configuración
  Accesibilidad.Infraestructura  EF Core (SQLite/SQL Server), catálogo JSON, ImportadorFuncionesJson, AnalizadorAutomaticoNulo
  Accesibilidad.Api              Controladores delgados + ProblemDetails
  Accesibilidad.Web              Frontend Blazor (Interactive Server), solo consume la API → ver src/Accesibilidad.Web/README.md
tests/
  fixtures/funciones_ejemplo.json  Contrato de funciones sintético (sección 7)
  Accesibilidad.Pruebas            xUnit: unitarias (Unitarias/) e integración con WebApplicationFactory (Integracion/)
```

Las fórmulas y la clasificación están **solo** en
[`CalculadorMetricas`](src/Accesibilidad.Aplicacion/Metricas/CalculadorMetricas.cs). Los controladores no contienen
lógica de negocio.

## 2. Cómo correr el proyecto

> **Interfaz web:** para levantar la API y la Web juntas y probar los criterios de aceptación, vea
> [src/Accesibilidad.Web/README.md](src/Accesibilidad.Web/README.md).
>
> **Modal "Antes de comenzar":** aparece la primera vez que el evaluador abre la matriz de respuestas de una
> evaluación (`/evaluaciones/{id}/respuestas`). Indica quién debe evaluar, los tres pasos y el tiempo estimado, que
> obtiene de `GET /evaluaciones/{id}/tiempo-estimado` (sección 11; si ese endpoint falla, solo se omite la tarjeta de
> tiempo). "Aceptar" guarda `localStorage["antesDeComenzar_{id}"] = "visto"`; cerrarlo con la X o con Esc no lo
> guarda. Para volver a verlo, borre esa clave del `localStorage` del navegador.

Requisito: **SDK de .NET 10** (LTS). Se probó con el SDK 10.0.404 y los runtimes Microsoft.NETCore.App y
Microsoft.AspNetCore.App 10.0.15. Comprobar con `dotnet --list-sdks`; si falta, en Windows:
`winget install --id Microsoft.DotNet.SDK.10 --exact`.

Versiones de paquetes: Microsoft.* de EF Core, AspNetCore.Mvc.Testing y Extensions en **10.0.15**, y
Swashbuckle.AspNetCore en **10.0.1**. `Microsoft.OpenApi` está fijado en 2.13.0 porque la versión transitiva 2.3.0
tiene la vulnerabilidad GHSA-v5pm-xwqc-g5wc. `Microsoft.NET.Test.Sdk` (17.11.1) no sigue la numeración 10.0.x de
.NET, así que se dejó como estaba.

```bash
dotnet restore
dotnet run --project src/Accesibilidad.Api
```

- En el entorno `Development` (perfil por defecto de `launchSettings.json`), Swagger está en `http://localhost:5062/swagger`.
- **Extractor LLM:** para configurar `GROQ_API_KEY` (user-secrets, variable de entorno) y comprobarla con
  `GET /api/diagnostico/extractor-llm`, vea
  [src/Accesibilidad.Infraestructura/Extraccion/README.md](src/Accesibilidad.Infraestructura/Extraccion/README.md#configurar-la-clave-de-groq).
  Sin la clave, `POST …/funciones/extraer` responde **503** y la Web muestra "El extractor LLM no está disponible".
- Al iniciar se carga el catálogo y se crea la base SQLite `accesibilidad.db` si no existe. Si el catálogo es
  inválido, la aplicación no arranca y muestra todos los errores.
- Si tenés `accesibilidad.db` con datos, borrá el archivo antes de arrancar para que se creen las columnas nuevas
  (`ObjetivoDeclarado`, `UsuarioAmbientePrueba`, `ContrasenaAmbientePruebaCifrada`). `EnsureCreated` no altera una
  base que ya existe.

### Configuración (`src/Accesibilidad.Api/appsettings.json`)

| Clave | Valor por defecto | Uso |
|---|---|---|
| `BaseDatos:Proveedor` | `Sqlite` | `Sqlite` o `SqlServer`. Se cambia sin tocar código. |
| `ConnectionStrings:Accesibilidad` | `Data Source=accesibilidad.db` | Cadena del proveedor elegido. |
| `Catalogo:Ruta` | `Datos/criterios_catalogo.json` | Relativa a la carpeta de la aplicación. |
| `Metricas:NoAplicaCuentaComoCumpleEnClasificacion` | `true` | D7. |
| `Metricas:UmbralAprobadoPorPerfil` | `null` | P1. Ejemplo: `{ "Visual": 0.8 }`. |
| `Metricas:AlcanceClasificacion` | `PorPerfil` | P2. Es el único valor implementado; cualquier otro detiene el arranque. |
| `Metricas:DecimalesReporte` | `4` | Redondeo **solo** del reporte. Los cálculos internos no redondean. |
| `Metricas:PendientesCerrados` | `[]` | Marca como cerrados P2–P5 en el reporte (P1 se cierra al definir un umbral). |
| `Evidencia:ExtensionesPermitidas` | png, jpg, jpeg, gif, webp, pdf, txt, mp4, webm | Validación de `RutaEvidencia`. |

El esquema se crea con `EnsureCreated()` en lugar de migraciones para que no dependa del proveedor. Si la tesis
necesita un esquema versionado, se pueden agregar migraciones por proveedor.

## 3. Cómo correr las pruebas

```bash
dotnet test
```

Resultado actual (net10.0): **397 pruebas, 0 fallos**. Incluyen 39 de los tiempos estimados (sección 11), 47 de
componentes Blazor con **bUnit** 2.13.3 (`Web/AntesDeComenzarModalPruebas.cs`, P28–P35, y
`Web/NuevaEvaluacionPruebas.cs`, `Web/AgregarFuncionesPruebas.cs`, `Web/VerificacionFuncionesPruebas.cs`) y 34 del objetivo declarado y las credenciales
(`Unitarias/MapearObjetivoSeleccionadoPruebas.cs`, `Integracion/ObjetivoYCredencialesPruebas.cs`). El proyecto de pruebas
referencia `Accesibilidad.Web` con el alias `web` (extern alias), así su `Program` no choca con el de la API. Incluyen 13 de `Integracion/ClienteWebPruebas.cs`, 55 de
`Unitarias/TokensContrastePruebas.cs`, 43 del extractor LLM del paso 2 (sección 10) y 7 del diagnóstico de la clave
(`Integracion/DiagnosticoPruebas.cs`, P25–P27).

| # | Prueba | Archivo |
|---|---|---|
| 1 | `P01_Caso_sintetico_B8_A6_…` y `P01_Extremo_a_extremo_…` (por HTTP) | `Unitarias/CalculadorMetricasPruebas.cs`, `Integracion/ApiPruebas.cs` |
| 2 | `P02_NoAplica_no_entra_en_B` | `Unitarias/CalculadorMetricasPruebas.cs` |
| 3 | `P03_Un_NoCumple_…_no_usable` | ídem |
| 4 | `P04_Par_Pendiente_…_422` (HTTP) y `P04_…_bloquea_el_calculo` | `Integracion/ApiPruebas.cs`, `Unitarias/…` |
| 5 | `P05_Con_L_A_un_NoCumple_en_AA_…` | `Unitarias/CalculadorMetricasPruebas.cs` |
| 6 | `P06a_…`, `P06b_…` | ídem |
| 7 | `P07_Con_L_A_un_par_Pendiente_de_nivel_AAA_no_bloquea` | ídem |
| 8–10 | `P08_P09_P10_Clasificacion_por_nivel_objetivo` (teoría con 9 casos) | ídem |
| 11 | `P11_El_catalogo_carga_86_criterios_31_24_31` | `Unitarias/CatalogoEImportadorPruebas.cs` |
| 12 | `P12_Respuesta_sobre_criterio_fuera_del_nivel_objetivo_responde_400` | `Integracion/ApiPruebas.cs` |
| 13 | `P13_Respuesta_sobre_criterio_sin_perfil_evaluado_responde_400` | ídem |
| 14 | `P14_Importar_el_JSON_de_ejemplo_crea_las_funciones_con_sus_estados` y `Importar_fixture_funciones_ejemplo_responde_200_o_201` (también `Swagger_muestra_el_request_body_…`) | ídem |
| 15 | `P15_Perfil_solo_con_NoAplica_devuelve_SinDatos` (con L = A, AA y AAA) | `Unitarias/CalculadorMetricasPruebas.cs` |
| 16 | `P16_Perfil_SinDatos_queda_fuera_del_promedio_de_X21` | ídem |
| 17 | `P17_Todos_los_perfiles_SinDatos_…` y `P17_Resultados_…` (por HTTP) | ídem, `Integracion/ApiPruebas.cs` |
| 18 | `P18_Etiquetas_de_rango_con_texto_exacto` y `P18_P19_Resultados_incluyen_rangoEtiqueta_…` (HTTP, los 5 rangos) | `Unitarias/…`, `Integracion/ApiPruebas.cs` |
| 19 | `P19_Niveles_son_exactamente_los_menores_o_iguales_…` y la misma teoría HTTP | ídem |
| 20 | `P20_Nivel_sin_Cumple_ni_NoCumple_devuelve_SinDatos_…` | `Unitarias/CalculadorMetricasPruebas.cs` |
| 21 | `P21_Reporte_CSV_tiene_una_fila_por_perfil_y_nivel_con_el_estado` | `Integracion/ApiPruebas.cs` |

Caso 1: hay 10 funciones. F-01 a F-08 tienen al menos un `Cumple` (B = 8); F-07 y F-08 tienen además un
`NoCumple` (A = 6); F-09 y F-10 solo tienen `NoAplica`. Con 2 de 3 idiomas, X21 = 0,75, X22 = 0,6667 e
índice = 0,7083 (70,83 %). Coincide con el "Ejemplo ilustrativo" de la ficha (≈ 0,71).

## 4. API

Todos los errores usan `ProblemDetails` (`application/problem+json`): **400** validación, **404** no existe,
**409** conflicto, **422** pendientes (D8). Los enums viajan como texto.

| Método | Ruta | Cuerpo / notas |
|---|---|---|
| POST | `/evaluaciones` | `{ sistema, urlAmbiente?, usuarioAmbientePrueba?, contrasenaAmbientePrueba?, nivelObjetivo: "MuyAlto"\|"Alto"\|"Medio"\|"Basico", perfilesEvaluados: ["Visual","Fisica","AuditivaHabla","Cognitiva"] }`. `nivelObjetivo` es la **etiqueta de negocio** (ver "Objetivo declarado vs. resultado"); `"A"`, `"AA"` o `"AAA"` responden 400. La fecha la pone el servidor (UTC) y `evaluador` queda `"Anónimo"`; el documento de origen se sube en "Agregar funciones". Las credenciales son opcionales, requieren `urlAmbiente` y la contraseña se cifra con Data Protection antes de guardarse. |
| GET | `/evaluaciones/{id}` | Evaluación con funciones, idiomas y respuestas, `objetivoDeclarado` y `credencialesAmbiente: { tieneUsuario, tieneContrasena }`. **Nunca** devuelve la contraseña. |
| GET | `/evaluaciones/{id}/credenciales-ambiente` | **Interno, solo Development** (en otro entorno, 404). Comprueba que la contraseña se descifra: `usuarioAmbientePrueba`, `tieneContrasena`, `descifradoCorrecto`, `longitudContrasena`. No devuelve la contraseña y registra el acceso en el log. |
| POST | `/evaluaciones/{id}/funciones/importar` | Cuerpo obligatorio `[FromBody] ImportacionFuncionesSolicitud`: el contrato de la sección 7 (ver `tests/fixtures/funciones_ejemplo.json`). Swagger muestra el *Request body* con su esquema. El `evaluacionId` del cuerpo debe ser igual al `{id}` de la ruta: el fixture trae `00000000-…` de relleno, así que hay que reemplazarlo. Responde 200 con las funciones creadas. |
| POST | `/evaluaciones/{id}/funciones/extraer` | `multipart/form-data`, campo `archivo` (.docx o .pdf, ≤ 10 MB). Devuelve la **propuesta** del extractor LLM (`importacion` = contrato de `/importar`, más `fuente`, `notas`, `reglasDeNegocio` y `advertencias`). **No crea funciones.** Errores: 400, 404, 501, 502 y 503 (ver la sección 10). |
| GET | `/api/diagnostico/extractor-llm` | **Solo Development** (en otro entorno, 404). Dice si `GROQ_API_KEY` está cargada sin exponerla: `claveConfigurada`, `longitudClave`, `prefijoClave` (4 caracteres) y `origenProbable`. Grupo "Diagnóstico" en Swagger. |
| POST | `/evaluaciones/{id}/funciones` | Alta manual: `{ id, nombre, descripcion? }` (sin `paginaFuente`). Crea la función con Estado = `Agregada` y `paginaFuente = null`. Compatible con clientes legacy: un `paginaFuente` enviado se ignora (no responde 400) y el campo queda en null al persistir. `/importar` sigue aceptando `paginaFuente` opcional (fixture de la sección 7). |
| PATCH | `/evaluaciones/{id}/funciones/{funcionId}` | `{ accion: "Confirmar"\|"Editar"\|"Descartar", nombre?, descripcion?, paginaFuente? }`. **Editar** cambia nombre (obligatorio, no solo espacios, máx. 80) y descripción (opcional, máx. 300) sin cambiar el id ni el estado, y registra `fechaUltimaEdicion`; las respuestas de la matriz (por id) no se tocan. Una función descartada también se puede editar y volver a confirmar. |
| PUT | `/evaluaciones/{id}/respuestas` | `{ respuestas: [ { funcionId, criterioId, valor, observacion?, evidencia? } ] }`; lote atómico. |
| PUT | `/evaluaciones/{id}/idiomas` | `{ idiomas: [ { codigo, requerido, implementado } ] }`; reemplaza la lista. |
| GET | `/evaluaciones/{id}/pendientes` | Pares que bloquean el cálculo (siempre 200). |
| GET | `/evaluaciones/{id}/tiempo-estimado` | Tiempo estimado de la evaluación completa según la prueba piloto (sección 11), en **segundos**: `segundos`, `texto`, `fuente` y `desglose` por perfil (`segundosTotal`, `textoTotal`, `tramos` con `segundosIncremental`, `segundosAcumulado` y `textoIncremental`). 404 si la evaluación no existe. |
| GET | `/evaluaciones/{id}/resultados` | Métricas completas (incluye el detalle por función) o 422. |
| GET | `/evaluaciones/{id}/reporte?formato=json\|csv` | Reporte de la sección 10 o 422. El CSV usa formato largo: `seccion,perfil,indicador,valor,detalle`. |
| GET | `/catalogo/criterios?nivel=A\|AA\|AAA&perfil=…` | Filtro por nivel **exacto** y por perfil. |
| GET | `/catalogo/criterios-por-perfil` | Para cada etiqueta del nivel objetivo (`MuyAlto`, `Alto`, `Medio`, `Basico`) y cada perfil: cuántos criterios del catálogo se aplicarán (rango acumulativo; Alto = A + AA). Lo usan las tarjetas de perfil de "Crear evaluación". |
| GET | `/evaluaciones` | Listado resumido (id, sistema, nivelObjetivo, perfilesEvaluados, evaluador, fecha), de la más reciente a la más antigua. Lo usa la pantalla "Mis evaluaciones" de la Web. |

### Rango por perfil y por nivel (en `/resultados` y `/reporte`)

Cada perfil evaluado incluye:

```json
{
  "perfil": "Visual",
  "rango": "Medio",
  "rangoEtiqueta": "Medio",
  "niveles": [
    { "nivel": "A",  "estado": "Cumple",   "criteriosNoCumplidos": 0 },
    { "nivel": "AA", "estado": "NoCumple", "criteriosNoCumplidos": 1 }
  ]
}
```

- `rango`: `Basico` | `Medio` | `Alto` | `MuyAlto` | `SinDatos` (enum como texto).
- `rangoEtiqueta`: `Básico` | `Medio` | `Alto` | `Muy alto` | `Sin datos`. Lo genera el servidor; el frontend solo lo muestra.
- `niveles`: un elemento por cada nivel ≤ NivelObjetivo, en orden A, AA, AAA.
  - `Cumple`: hay al menos un Cumple/NoCumple en el nivel y ningún NoCumple (NoAplica cuenta como cumplido).
  - `NoCumple`: al menos un par (f,c) del nivel y perfil tiene NoCumple.
  - `SinDatos`: ningún par del nivel y perfil tiene Cumple ni NoCumple.
  - `criteriosNoCumplidos`: número de **criterios distintos** del nivel con al menos un NoCumple (ver F-15).
- En el CSV hay una fila por perfil y nivel: `nivel,<perfil>,<nivel>,<estado>,criterios_no_cumplidos=<n>`. La fila
  `rango` lleva el enum en `valor` y la etiqueta en `detalle` (p. ej. `perfil,Visual,rango,Basico,Básico`).

Esta salida solo expone D7 por nivel; las reglas de rango no cambian.

### Objetivo declarado vs. resultado

El selector "Nivel objetivo" usa cuatro etiquetas de negocio. Cada una se guarda en dos campos:

| Etiqueta en la UI | Valor enviado | `nivelObjetivo` (qué se evalúa) | `objetivoDeclarado` (lo que se guarda) |
|---|---|---|---|
| Muy alto | `MuyAlto` | AAA | `MuyAlto` |
| Alto | `Alto` | AA | `Alto` |
| Medio | `Medio` | A | `Medio` |
| Básico | `Basico` | A | `Basico` |

**Por qué se guardan los dos.** `nivelObjetivo` define qué criterios se piden y se cuentan (D4) y el techo del rango
(D7). `objetivoDeclarado` registra lo que el evaluador esperaba. Medio y Básico evalúan lo mismo (A); se diferencian
en la expectativa: Básico es la línea base de un sistema que no se hizo pensando en accesibilidad. Sin el objetivo
declarado, el reporte no podría distinguirlos.

En `/resultados` y `/reporte`, cada perfil lleva `comparacionObjetivo`. El reporte repite además `objetivoDeclarado`
y `nivelObjetivoWcag` en la sección `evaluacion`, y `/resultados` lleva `objetivoDeclarado` en el nivel superior:

```json
"comparacionObjetivo": {
  "objetivoDeclarado": "Basico",
  "nivelObjetivoWcag": "A",
  "rangoResultado": "Medio",
  "rangoEtiqueta": "Medio",
  "nota": "Resultado superó el objetivo declarado"
}
```

- La comparación es **por perfil**, porque cada perfil tiene su propio rango. El orden es Básico < Medio < Alto <
  Muy alto.
- `nota` = "Resultado superó el objetivo declarado" si el rango quedó por encima del objetivo (p. ej. objetivo
  Básico, resultado Medio).
- `nota` = "Resultado no alcanzó el objetivo declarado" si quedó por debajo (p. ej. objetivo Medio, resultado
  Básico).
- `nota` = `null` si coinciden o si el perfil es SinDatos (no hay resultado que comparar).
- La clasificación D7 no cambia: la comparación se agrega a la salida ya calculada (`ServicioEvaluaciones`), no a
  `CalculadorMetricas` ni a `GeneradorReporte`. El CSV no la incluye.

Flujo típico: crear la evaluación → importar las funciones → confirmar, editar o descartar → `GET /pendientes` →
responder por lotes → registrar los idiomas → `GET /resultados` y `GET /reporte`.

En la Web, las pestañas van en este orden: **Funciones → Matriz → Idiomas → Resultados**.

1. **Crear evaluación:** el evaluador elige los perfiles en tarjetas (qué es, barreras que revisa, cuándo elegirlo y
   el número de criterios que se aplicarán con el nivel elegido, que da `GET /catalogo/criterios-por-perfil`). Hace
   falta al menos uno. Al crear, la Web lleva a Funciones.
2. **Funciones:** sin funciones, "Agregar funciones" aparece arriba, antes de la tabla, con las dos vías (cargar un
   SRS o manual, o escribirlas a mano). El flujo es **Extracción → Verificación (Confirmar/Descartar/Editar) → Ir
   a la matriz**: el botón "Ir a la matriz →" (abajo a la derecha) se habilita con al menos una función Confirmada.
   La tabla tiene ID, Función, Estado y Acciones (el origen se conserva en los datos, pero no se muestra).
3. **Matriz:** una pestaña por perfil; dentro, una sección expandible por función con los criterios del perfil
   agrupados por nivel (A, AA, AAA), tres botones de igual tamaño (Cumple, No cumple, No aplica), barra de progreso
   "respondidos / total" y filtros por nivel y estado. Un par sin responder queda Pendiente, y "Pares pendientes" se
   actualiza al guardar. Entran **solo las funciones confirmadas** × perfiles elegidos × nivel, igual que en el
   cálculo (F, sección 8). Las propuestas o agregadas sin confirmar no generan pares; la matriz avisa cuántas son.
4. **Idiomas** (si no hay idiomas requeridos, un aviso no bloqueante explica que X22 quedará sin datos) y luego
   **Resultados**.

**Qué pasa con los pares y las respuestas:**
- Los pares de una función aparecen al confirmarla. Una respuesta ya guardada nunca se borra ni se sobrescribe al
  regenerarlos: solo se completa lo que falta.
- **Descartar una función confirmada** saca sus pares de la matriz y del cálculo. Sus respuestas quedan guardadas
  en la API y vuelven a contar si se la confirma de nuevo.
- Editar nombre o descripción no toca las respuestas; si la función ya tiene respuestas, la fila lo avisa.

Si el evaluador vuelve a Funciones con respuestas ya guardadas, la página avisa que agregar, confirmar o descartar
funciones regenera los pares de la matriz. Descartar pide confirmación e indica cuántas respuestas tiene la
función; no se borra ninguna (la API las conserva).

## 5. Fórmulas implementadas

L = NivelObjetivo; F = funciones confirmadas (Estado = Confirmada, o Editada de versiones anteriores); d = perfil evaluado. Cada fórmula está comentada en el
código con la sección de la ficha que implementa (citada por **título**; ver duda **F-1**).

| Fórmula | Ficha |
|---|---|
| C_L(f,d) = { c : d ∈ c.Perfiles, c.nivel ≤ L, valor(f,c) ∈ {Cumple, NoCumple} } | "Cálculo" › B(d) |
| B_L(d) = #{ f ∈ F : \|C_L(f,d)\| ≥ 1 } | "Cálculo" › B(d) (duda 5 de la ficha) |
| usable_L(f,d) ⇔ ningún c ∈ C_L(f,d) tiene NoCumple | "Regla para decidir si una función es usable" › Regla A (conjuntiva) |
| A_L(d) = #{ f : \|C_L(f,d)\| ≥ 1 ∧ usable_L(f,d) } | "Cálculo" › A(d) |
| X21_d(L) = A_L(d) / B_L(d); nulo si B_L(d) = 0 | "Cálculo" › X21 por perfil (UAc-1-G) |
| X21(L) = promedio de los X21_d no nulos (con aviso) | "Cálculo" › X21 global |
| X22 = idiomas requeridos implementados / idiomas requeridos | "Cálculo" › X22 (UAc-2-S) |
| Índice = (X21 + X22) / 2, en %; nulo si X21 o X22 es nulo (con aviso) | "Cálculo" › Índice general (constante `DivisorIndiceGeneral`, P3) |
| Rango por perfil (D7): SinDatos si B_L(d) = 0; si no, Básico / Medio / Alto / Muy alto | "Clasificación por nivel WCAG" |

## 6. Decisiones tomadas (D1–D9)

- **D1.** La unidad evaluada es la **función**: una acción del sistema, por ejemplo "Iniciar sesión".
- **D2.** Cada par (función, criterio) se responde **una sola vez**. El perfil solo decide a qué métrica suma el
  criterio. La clave primaria de `Respuestas` es (EvaluacionId, FuncionId, CriterioId).
  **⚠ Cambio respecto a la ficha original:** la ficha ("Cómo funciona el modelo", punto 3; "Registro de criterios y
  evidencia") pedía responder los criterios *por cada función y cada perfil*, así que un criterio compartido por
  varios perfiles se preguntaba varias veces. La hoja "Inconsistencias" del libro VERSION_02 muestra que, en la
  prueba piloto, eso produjo respuestas contradictorias para el mismo criterio. Con D2 eso ya no puede ocurrir.
- **D3.** Valores: `Pendiente` (inicial; un par sin respuesta vale Pendiente), `Cumple`, `NoCumple`, `NoAplica`.
- **D4.** `NivelObjetivo` ∈ {A, AA, AAA} es obligatorio y acumulativo. Los criterios de nivel superior no se piden,
  no se validan y no se cuentan.
- **D5.** Un criterio cuenta para d si pertenece a d, tiene nivel ≤ L y su valor es Cumple o NoCumple. NoAplica no cuenta.
- **D6.** Regla conjuntiva y sin pesos: f es usable para d si ningún criterio de C_L(f,d) es NoCumple.
- **D7 (confirmada; reemplaza a la versión anterior).** Clasificación por perfil d dentro del rango L:
  - Si **B_L(d) = 0** (ninguna función con criterios verificados para d), el rango es **SinDatos**. SinDatos no cuenta
    como cumplido, no recibe el rango máximo y no entra en el promedio de X21.
  - Si **B_L(d) ≥ 1**, un nivel "se cumple" si ningún par (f,c) de ese nivel y del perfil d tiene NoCumple (aquí
    NoAplica cuenta como cumplido). El rango es Básico si no se cumple A; Medio si se cumple A y el objetivo llega a AA
    sin cumplirlo; Alto si se cumplen A y AA y el objetivo llega a AAA sin cumplirlo; Muy alto si se cumplen todos
    los niveles del objetivo. El máximo depende de L: con A es Medio; con AA, Alto; con AAA, Muy alto.
  - Si X21 es nulo (todos los perfiles son SinDatos), el índice general también es nulo y el reporte lo avisa.
- **D8.** Si queda un par Pendiente de nivel ≤ L en un perfil evaluado, `/resultados` y `/reporte` responden **422**
  con la lista. Los pares de nivel superior se ignoran.
- **D9.** No hay pesos. El lugar donde irían está marcado con `// PENDIENTE: pesos por nivel (sin fuente); no se usan`.

## 7. Pendientes abiertos (P1–P5)

El reporte (`pendientesAbiertos`) los lista mientras sigan abiertos.

- **P1. Umbral aprobado por perfil** (meta de X21_d): `Metricas:UmbralAprobadoPorPerfil = null`. Si se define, el
  reporte indica `alcanzaUmbral` por perfil. No altera ninguna fórmula.
- **P2. Alcance de la clasificación** (por perfil o global): **implementado por perfil, POR CONFIRMAR**.
  `Metricas:AlcanceClasificacion = "PorPerfil"`.
- **P3. Cláusula ISO que respalda el índice (X21 + X22) / 2**: constante `CalculadorMetricas.DivisorIndiceGeneral`
  con el comentario "PENDIENTE: confirmar cláusula".
- **P4. Mapeo de reglas Axe-Core → criterios**: **sigue abierto**, para la siguiente etapa. Hoy existen
  `IAnalizadorAutomatico` y `AnalizadorAutomaticoNulo` (devuelve una lista vacía).
- **P5. Validación oficial criterio-perfil**: el catálogo usa la asignación "de trabajo" del libro de criterios.

| Pendiente | Estado | Aclaración |
|---|---|---|
| P1 | Abierto | Sin umbral definido. |
| P2 | Abierto | Implementado por perfil, por confirmar. |
| P3 | Abierto | Cláusula ISO del índice por confirmar. |
| **P4** | **Abierto** | Axe-Core (análisis automático de **criterios**) sigue pendiente. El extractor LLM (sección 10) **no es P4**: es la vía automática del **paso 2** (proponer **funciones** e idiomas desde el SRS o manual) y no responde ningún criterio. |
| P5 | Abierto | Asignación criterio-perfil "de trabajo". |

## 8. Catálogo de criterios

**El archivo `criterios_catalogo.json` mencionado como adjunto no estaba en el proyecto.** Se generó con
`herramientas/generar_catalogo.py` a partir de `WCAG_2.2_criterios_por_discapacidad_VERSION_02.xlsx` (la versión
revisada del libro de la prueba piloto):

```bash
python -I herramientas/generar_catalogo.py "<ruta>/WCAG_2.2_criterios_por_discapacidad_VERSION_02.xlsx" Datos/criterios_catalogo.json
```

- Los perfiles de cada criterio son la unión de las hojas Visual, Física, Auditiva-habla y Cognitiva donde aparece.
  Las hojas Tiempos, Cambios e Inconsistencias se omiten.
- El resultado tiene 86 criterios (31 A, 24 AA, 31 AAA), y las preguntas v2 coinciden en todas las hojas.
- `como_verificar` viene de la columna "Cómo verificarlo" y **está vacío en 57 de los 86 criterios** porque el libro
  aún no lo completa. `recomendacion` está vacía en todos ("por redactar").
- Si llega el JSON oficial, basta con reemplazar `Datos/criterios_catalogo.json`: el cargador usa los nombres de
  campo de la sección 6 y acepta perfiles con tildes o guiones ("Física", "Auditiva-habla").

## 9. Dudas de la ficha y criterios adoptados (por confirmar)

Siguiendo la instrucción de no decidir en silencio, estos son los puntos que la ficha o el encargo no fijan, junto con
lo que se implementó:

| Id | Duda | Lo implementado |
|---|---|---|
| F-1 | La ficha **no numera sus secciones**. La tabla "Pasos del flujo" habla de "sección 7" (cálculo) y "sección 9" (reporte), pero esos números no coinciden con el orden de los títulos. | El código cita las secciones por título. Conviene numerar la ficha y actualizar las citas. |
| F-2 | ~~Rango de un perfil sin datos (B = 0).~~ **CERRADO.** | Resuelto por la D7 confirmada: el rango es `SinDatos` (pruebas P15–P17). |
| F-3 | **X22 o X21 nulos** (sin idiomas requeridos o sin datos). | El índice general queda nulo, con aviso. El caso de X21 nulo está confirmado (D7); el de X22 nulo sigue siendo un criterio adoptado. |
| F-4 | Un idioma **implementado pero no requerido** en X22. | No suma: X22 solo mira los idiomas requeridos. |
| F-5 | **Fuente del idioma** importado: el encargo dice "Manual" por ahora. | Los idiomas importados quedan con `Fuente = "ImportadoJson"` y los registrados por `PUT /idiomas`, con `"Manual"`. |
| F-6 | **Reimportar** funciones con ids que ya existen. | 409 y no se importa nada. Los ids nuevos sí se pueden importar en otra llamada. |
| F-7 | **Respuestas de una función descartada.** | Se conservan, pero no cuentan (F las excluye) y no se aceptan respuestas nuevas para ella. |
| F-8 | La ficha ("Registro de criterios y evidencia") tiene la columna **Fuente (Axe-Core o Manual)** por respuesta. | No está en `Respuesta`, porque el encargo no la lista. Se sugiere agregarla junto con P4. |
| F-9 | Qué pasa con `NoAplicaCuentaComoCumpleEnClasificacion = false`. | Un NoAplica impide que el nivel se considere cumplido. No afecta a X21. |
| F-10 | Filtro `nivel` del catálogo: ¿exacto o acumulativo? | Exacto. |
| F-11 | **Evidencia**: no hay carga de archivos en esta etapa. | Se valida el formato (URL http/https o ruta relativa sin `..`, con extensión permitida); no se comprueba que el archivo exista. |
| F-12 | **Agregar funciones**: el estado `Agregada` existe, pero la API mínima no tiene forma de crear funciones manualmente. | Se agregó `POST /evaluaciones/{id}/funciones`. |
| F-13 | ~~LTS de .NET.~~ **CERRADO.** | Se migró a .NET 10 LTS (`net10.0`, SDK 10.0.404, paquetes 10.0.15). Ver la sección 2. |
| F-14 | Valor `Pendiente` en un lote. | Se acepta y sirve para reiniciar un par a su estado inicial. |
| F-15 | `criteriosNoCumplidos`: ¿cuenta criterios o pares (f,c)? | Cuenta **criterios distintos**: si un criterio falla en 3 funciones, suma 1. El detalle por función está en `noCumple` / `incumplimientos`. |
| F-16 | **Estado por nivel frente al rango.** Con B_L(d) ≥ 1, un nivel que solo tiene NoAplica sale `SinDatos` en `niveles`, pero para D7 cuenta como cumplido (p. ej., L = AA, A verificado y AA solo con NoAplica da rango Alto). Además, `niveles` siempre trata NoAplica como cumplido, aunque `NoAplicaCuentaComoCumpleEnClasificacion = false`. | Se implementó tal como se pidió, sin cambiar D7 (prueba P20). ¿Un nivel `SinDatos` debería limitar el rango? |

## 10. Extractor LLM de funciones (vía automática del paso 2)

Es un modo **paralelo** al manual. El evaluador sube el SRS o el manual (.docx o .pdf, ≤ 10 MB). El LLM propone
funciones, idiomas y reglas, y el evaluador **revisa y edita** la propuesta en la Web (Funciones → "Extraer desde
SRS o manual"). Solo al confirmar se envía al `POST …/funciones/importar` existente. El modo manual no cambia, y las
fórmulas, `CalculadorMetricas`, `GeneradorReporte` y las decisiones D1–D9 tampoco.

> **No es P4.** P4 (Axe-Core, análisis automático de *criterios*) sigue abierto; esto solo propone *funciones*.

### Activar o desactivar

| Qué | Dónde | Valor |
|---|---|---|
| Bandera | `ExtractorLlm:ProveedorNombre` en `src/Accesibilidad.Api/appsettings.json` | `"Groq"` lo activa; cualquier otro valor (p. ej. `"Nulo"`) lo desactiva y `/extraer` responde **501**. |
| Clave | `GROQ_API_KEY`: con `dotnet user-secrets` en desarrollo (recomendado) o como variable de entorno (producción). | Nunca en el código ni en los appsettings. Si falta, `/extraer` responde **503**. |
| Ajustes | `ExtractorLlm:Modelo`, `TimeoutSegundos` (30) y `MaxCaracteresDocumento` (60 000). `UrlBase` solo para pruebas locales o un proxy. | Se validan al arrancar. |

```powershell
cd src\Accesibilidad.Api
dotnet user-secrets set "GROQ_API_KEY" "gsk_..."   # una sola vez; persiste entre terminales
dotnet run
# Comprobar: GET http://localhost:5062/api/diagnostico/extractor-llm → "claveConfigurada": true
```

Los detalles (componentes, errores y privacidad) están en
[src/Accesibilidad.Infraestructura/Extraccion/README.md](src/Accesibilidad.Infraestructura/Extraccion/README.md).

### Arquitectura

- **Dominio**: el enum `FuenteDatos` (`Manual`, `ImportadoJson`, `ExtraidoDeDocumento`). Las entidades no cambian.
- **Aplicación** (`Aplicacion/Funciones/`):
  - puertos `IExtractorFuncionesDesdeDocumento` e `ILectorDocumento`;
  - `ServicioExtraccionFunciones` (valida extensión, tamaño, MIME y firma; lee el texto; llama al puerto; traduce los fallos a 400/404/501/502/503);
  - `OpcionesExtractorLlm`.
- **Infraestructura** (`Infraestructura/Extraccion/`): `LectorDocumentoDocx` (OpenXml), `LectorDocumentoPdf`
  (PdfPig), `GroqHttpClient` (IHttpClientFactory), `ExtractorFuncionesGroq` y `ExtractorFuncionesNulo`, todos
  registrados en `ExtensionesInfraestructura.cs` según la bandera.
- **API**: `POST /evaluaciones/{id}/funciones/extraer` en `EvaluacionesController`. Swagger documenta el multipart,
  los códigos de error y un ejemplo de respuesta (`Swagger/EjemploExtraccionFuncionesFiltro.cs`).
- **Web**: `Components/Compartidos/ExtraccionFunciones.razor` (selector de archivo, tabla editable y confirmación),
  con `AccesibilidadClient.ExtraerFuncionesAsync` / `ImportarFuncionesAsync`.

### Diferencias con el encargo (y por qué)

| # | Encargo | Implementado | Motivo |
|---|---|---|---|
| E-1 | El puerto devuelve `ImportacionFuncionesSolicitud`. | Devuelve `ResultadoExtraccionFunciones`, que **contiene** esa `ImportacionFuncionesSolicitud` intacta en `importacion`. | El contrato de `/importar` no tiene campos para `notas`, `reglas_de_negocio` ni `Fuente`, y agregarlos cambiaría `/importar` (prohibido): su importador rechaza campos no reconocidos. |
| E-2 | El puerto recibe `Stream contenido`. | Recibe el **texto** ya leído. | El encargo pide que el servicio delegue la lectura a los lectores; por eso los lectores son un puerto aparte (`ILectorDocumento`). |
| E-3 | "Usa el enum `Fuente` existente". | No existía (el origen era texto). Se creó `FuenteDatos`. | La función importada sigue guardando `Origen = "ImportadoJson"`: `/importar` no puede recibir la fuente sin cambiar su contrato. |
| E-4 | Paquete `UglyToad.PdfPig` (MIT). | Paquete **`PdfPig` 0.1.16**. Su espacio de nombres es `UglyToad.PdfPig` y su licencia es **Apache-2.0** (permisiva). | Ese es el id real en NuGet. DocumentFormat.OpenXml 3.5.1 sí es MIT. |
| E-5 | Sin otras dependencias. | `FrameworkReference Microsoft.AspNetCore.App` en Infraestructura (no es un paquete NuGet). | Es lo que aporta `IHttpClientFactory`; la API ya usa ese framework. |
| E-6 | `DependencyInjection.cs` / "controlador de funciones". | `ExtensionesInfraestructura.cs` / `EvaluacionesController`. | Son los archivos que existen. |
| E-7 | — | Opción `ExtractorLlm:UrlBase` (por defecto, Groq). | Permite probar la interfaz con `herramientas/simulador_groq.py` sin enviar datos a un servicio externo. |
| E-8 | — | El timeout del cliente HTTP de la Web pasó de 30 a 120 s. | Una extracción puede hacer dos intentos de 30 s más la espera de `Retry-After`. |
| E-9 | — | Una clave ausente responde **503**; una clave rechazada (401/403), **502**. | No encajan exactamente en los casos enumerados; se eligió el código más cercano. |

### Pruebas

- **Unitarias**: `LectoresDocumentoPruebas` (DOCX con tabla, PDF por página, archivos dañados),
  `ExtractorFuncionesGroqPruebas` (prompt exacto, modelo, temperatura 0.1, `json_object`, truncado, 429 con
  `Retry-After`, JSON inválido, timeout, clave ausente o rechazada, mapeo aceptado por el importador real) y
  `ServicioExtraccionFuncionesPruebas` (extensión, tamaño, MIME, firma, 404 y mapeo a 501/502/503).
- **Integración**: `P22_…docx_devuelve_200…` (extractor falso; luego `/importar` con la propuesta), `P23_…400…`,
  `P24_…Nulo…501`, el 404, Swagger (multipart y ejemplo) y `ClienteWebExtraccionPruebas` (extraer → editar → importar).
- **Interfaz**: `herramientas/recorrido_extraccion_ui.py` con `herramientas/simulador_groq.py`: 18 comprobaciones,
  sin llamar a un LLM real.
- **Fixtures** sintéticos: `tests/fixtures/manual_sintetico.docx` y `srs_sintetico.pdf`, generados con
  `herramientas/generar_fixtures_documentos.py`.

## 11. Tiempos estimados

`GET /evaluaciones/{id}/tiempo-estimado` informa cuánto lleva una evaluación completa. Para cada perfil evaluado
toma la duración acumulada hasta el nivel objetivo y las suma. Es **solo informativo**: no participa en X21, X22,
los rangos ni el reporte.

Fuente: **prueba piloto de accesibilidad (WCAG 2.2), noviembre de 2026**, con el instrumento
`WCAG_2.2_criterios_por_discapacidad_y_nivel_Prueba_Piloto_VERSION_01.xlsx`. En esta carpeta está guardado como
`../WCAG_2.2_criterios_por_discapacidad_y_nivel (Prueba Piloto)_ VERSION_01.xlsx`; esa copia tiene los criterios y
las observaciones, pero no la columna de tiempos, así que los valores se cargaron a mano en
`src/Accesibilidad.Aplicacion/Evaluaciones/EstimadorTiempoEvaluacion.cs`.

> Los tiempos del piloto se registraron en formato MM:SS en Excel. Son duraciones cortas por criterio: el piloto
> completo (los 4 perfiles con nivel AAA) duró unos 30 minutos.

Duración **acumulada** (MM:SS; cada nivel incluye los anteriores). Internamente se guardan como `TimeSpan` en
**segundos**, no en minutos (entre paréntesis):

| Perfil | Hasta A | Hasta AA | Hasta AAA |
|---|---|---|---|
| Visual | 05:30 (330 s) | 09:30 (570 s) | 11:30 (690 s) |
| Física | 03:50 (230 s) | 06:40 (400 s) | 08:10 (490 s) |
| AuditivaHabla | 01:00 (60 s) | 01:15 (75 s) | 02:00 (120 s) |
| Cognitiva | 03:00 (180 s) | 05:30 (330 s) | 09:00 (540 s) |

- **Total** (`segundos`, `texto`): suma de los perfiles al nivel objetivo. Por ejemplo, Visual + Cognitiva en AA =
  570 + 330 = 900 s, que se muestra como "15 min"; los 4 perfiles en AAA suman 1840 s, "30 min 40 seg".
- **Desglose por perfil** (`segundosTotal`, `textoTotal`, `tramos`): una entrada por nivel hasta el objetivo, con
  `segundosIncremental` (diferencia con el nivel anterior; en A es igual al acumulado), `segundosAcumulado` y
  `textoIncremental`. Por ejemplo, Visual en AAA: A = 330/330, AA = 240/570, AAA = 120/690.
- **Texto** (`FormatearTiempo`): "menos de 30 seg" (< 30 s), "45 seg" (< 1 min), "5 min 30 seg" o "15 min"
  (< 1 h) y "1 h 5 min" solo desde 1 hora, que con estos valores no ocurre. El incremento de un tramo
  (`textoIncremental`) usa la misma regla **sin** el umbral de 30 s, para informar exactos los tramos cortos:
  AuditivaHabla en AA agrega "15 seg".
- La Web muestra los textos tal como llegan; no recalcula duraciones.
- Pruebas: `Unitarias/EstimadorTiempoEvaluacionPruebas.cs`, `Integracion/TiempoEstimadoPruebas.cs` y
  `Web/AntesDeComenzarModalPruebas.cs`.

## 12. Cambios

- Funciones: botón "Ir a la matriz →"; sin columna Origen (el dato se conserva); edición en la fila (nombre ≤ 80,
  descripción ≤ 300, sin cambiar id ni estado, con `fechaUltimaEdicion`). **F pasa a ser solo las funciones
  confirmadas**: la matriz, los pares pendientes y el cálculo ignoran las propuestas o agregadas sin confirmar (las
  fórmulas no cambian). Editar ya no pasa la función a "Editada". Columna nueva `FechaUltimaEdicion`: borrá
  `accesibilidad.db` (o renombrala) antes de arrancar.

- Extracción sin "actor": el prompt ya no lo pide y el parser lo ignora; la Web oculta el "Actor: X." de las
  descripciones guardadas antes (el dato no cambia). Vista previa del extractor de nuevo en tabla compacta (ID,
  Función, Descripción, Estado, Origen, Acciones) con "Mostrar más" de a 15. Se quita `actores` de `/extraer`.
- Idiomas con nombre completo: selector de idiomas en la página Idiomas y chips con X en la propuesta del extractor;
  se siguen guardando códigos ISO (un código guardado que no está en la lista, p. ej. `pt-br`, se muestra como
  "Portugués (BR)" y se conserva). Vista previa del extractor en tarjetas con casilla Confirmada/Descartada y actor
  aparte (`actores` en la respuesta de `/extraer`). Matriz por perfil con funciones expandibles, niveles, progreso y
  filtros. Sin cambios en el cálculo.

- Nuevo prompt del extractor LLM (rol de analista, esquema con idiomas `{ codigo, nombre }` y notas como lista, siete
  reglas, sin reglas de negocio). El parser acepta el formato nuevo y el anterior; el contrato de `/extraer` no
  cambia.

- "Crear evaluación": panel de introducción y tarjetas de perfil con el número de criterios por nivel (calculado desde
  el catálogo, nuevo `GET /catalogo/criterios-por-perfil`). Pestañas en el orden Funciones → Matriz → Idiomas →
  Resultados; el botón de Funciones pasa a "Ver matriz →"; avisos en Matriz (funciones sin confirmar) y al volver a
  Funciones con respuestas guardadas. Sin cambios en el cálculo.

- Quitada columna "Página Fuente" de la tabla de funciones; agregado botón "Continuar con la selección de idiomas"
  habilitado tras confirmar al menos una función.

- Simplificada la pantalla "Agregar funciones": quitado el campo "Página fuente" del formulario manual y de la tabla
  del extractor; modo automático queda como primera opción. `Funcion.PaginaFuente` pasa a ser nullable (solo la
  trae `/importar`): requiere borrar `accesibilidad.db`.

- Formulario "Crear evaluación" simplificado: sin fecha, evaluador ni documento de origen; selector de objetivo con
  cuatro etiquetas de negocio (`objetivoDeclarado` + nivel WCAG) y credenciales opcionales del ambiente de prueba,
  cifradas con Data Protection. Requiere borrar `accesibilidad.db` (columnas nuevas).

- Rango "Bajo" renombrado a "Básico" para consistencia con la UI del nuevo selector de objetivo (enum `Basico`,
  etiqueta `Básico`). Solo cambia el nombre: la regla D7 es la misma. El rango no se guarda en la base (se calcula
  en cada consulta), así que no hace falta migrar; si se quiere partir de cero, borrá `accesibilidad.db` antes de
  arrancar.
