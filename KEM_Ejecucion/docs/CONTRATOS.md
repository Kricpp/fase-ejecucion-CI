# Contratos provisionales — API v1

Contratos **provisionales y versionados** (`VersionContrato = "v1"`). No representan los contratos reales de las
fases existentes, que aún no se conocen (Especificación §4 y §9). JSON en camelCase con enums como texto.
Errores: `application/problem+json` (RFC 9457).

| Método | Ruta | Cuerpo | Respuestas |
|---|---|---|---|
| GET | `/api/v1/catalogo` | — | 200 `CatalogoDto` |
| GET | `/api/v1/catalogo/metricas/{id}` | — | 200 `MetricaDetalleDto` · 404 |
| POST | `/api/v1/ejecuciones` | `CrearEjecucionSolicitud` | 201 `EjecucionDto` (+ `Location`) · 400 · 422 |
| GET | `/api/v1/ejecuciones/{id}` | — | 200 `EjecucionDto` · 404 |
| PUT | `/api/v1/ejecuciones/{id}/seleccion` | `GuardarSeleccionSolicitud` | 200 `EjecucionDto` · 404 · **409** · 422 |
| GET | `/api/v1/ejecuciones?limite=10` | — | 200 `EjecucionResumenDto[]` (más recientes; límite 1–50) |
| GET | `/api/v1/ejecuciones/{id}/panel` | — | 200 `PanelEjecucionDto` · 404 |
| GET | `/api/v1/ejecuciones/{id}/metricas/{metricaId}` | — | 200 `NavegacionMetricaDto` · 404 |
| GET | `/health` | — | 200 |
| GET | `/openapi/v1.json`, `/swagger` | — | Documento y UI |

## Reglas de validación
- `productoSoftware` obligatorio (≤ 200), `evaluador` ≤ 200, `descripcion` ≤ 1000 → 422 si se incumple.
- La selección se valida contra el catálogo con `SeleccionEjecucion.Restaurar`: subcaracterísticas y métricas
  existentes, y cada métrica debe pertenecer a una subcaracterística seleccionada → 422.
- Guardar una selección **reemplaza** la anterior. Si excluye métricas con avance registrado, responde **409** con
  la extensión `metricasAfectadas`; reenviando con `confirmarCambiosConResultados: true` se aplica y el avance se conserva.

## Estados de métrica (`EstadoMetricaEjecucion`)
`Pendiente` (seleccionada e implementada, sin avance) · `EnProgreso` · `Evaluada` · `NoAplicable` (solo con regla de la
métrica y justificación) · `NoImplementada` (seleccionada, sin implementación .NET) · `Excluida` (desmarcada; puede tener
avance conservado). `ProgresoEjecucion` = {seleccionadas, ejecutables, completadas, enProgreso, noImplementadas, excluidas}.
`ordenNavegacion` lista las métricas ejecutables en orden de catálogo; `sugeridaParaReanudar` es la primera en progreso o,
si no hay, la primera pendiente.

## Formas principales
```jsonc
// CatalogoDto
{ "versionContrato": "v1", "versionCatalogo": "2026.12-inc1",
  "caracteristica": { "nombre": "Usabilidad", "nombreIso": "Usability", "modeloCalidad": "ISO/IEC 25010:2011", "normaMedidas": "ISO/IEC 25023:2016" },
  "subcaracteristicas": [ { "codigo": "Learnability", "nombre": "...", "metricas": [
     { "id": "ULe-1-G", "disponibilidad": "PrototipoDisponible", "tipo": "Generica", "formula": null, ... } ] } ] }

// GuardarSeleccionSolicitud
{ "subcaracteristicas": ["Learnability"], "metricas": ["ULe-1-G", "ULe-2-S", "ULe-4-S"] }

// EjecucionDto.resumen (ResumenSeleccion)
{ "subcaracteristicasSeleccionadas": 1, "metricasSeleccionadas": 3,
  "metricasTotalesEnSubcaracteristicasSeleccionadas": 4, "metricasDisponibles": 0, "metricasPendientes": 3,
  "contienePendientes": true, "puedeIniciarEjecucion": false, "porSubcaracteristica": [ ... ] }
```

## Estrategia de DTO compartidos
- Los DTO están en `KEM.Aplicacion/Contratos/V1`. `KEM.Web` referencia `KEM.Aplicacion` (nunca Infraestructura).
- Reutilizan tipos inmutables del dominio (`CodigoSubcaracteristica`, `DisponibilidadMetrica`, `IntroduccionMetrica`,
  `ResumenSeleccion`) para no duplicarlos.
- Un cambio incompatible creará `Contratos.V2` y rutas `/api/v2`, manteniendo V1 mientras existan consumidores.

## Integración con la fase previa (incremento 9)
- Detalle completo en `docs/INTEGRACION_FRAMEWORK.md`. Rutas `/api/v1/integracion/*` protegidas con `X-Kem-Clave`.
- `POST /api/v1/integracion/evaluaciones` (`IniciarEvaluacionExternaSolicitud` → `EvaluacionExternaDto`): crea (201) o reabre
  (200) la ejecución con `OrigenContexto.FasePrevia`, idempotente por (sistema, id externo).
- `GET /api/v1/integracion/evaluaciones/{sistema}/{id}` y `…/resultados` (`ResultadosEvaluacionExternaDto`: A, B, X por medida
  y promedio por subcaracterística, sin ponderar).
- `GET /api/v1/ejecuciones/{id}/vinculo` (`VinculoEjecucionDto`, 204 si no tiene) para KEM.Web.
- `urlRetorno` opcional en el `POST` (botón «Volver a Framework»).
- Modo conectado (clave configurada): `POST /api/v1/ejecuciones` → 403 (`OperacionNoPermitida`); `PUT …/seleccion` de una
  evaluación recibida → 403 en cualquier modo. `Kem:CreacionManual` fuerza el modo.
- Lecturas para KEM.Web: `GET /api/v1/configuracion/modo` (`ModoKemDto`), `GET /api/v1/ejecuciones/recibidas`
  (`EvaluacionRecibidaDto`). `EjecucionResumenDto` agrega `Origen` (campo nuevo, compatible).

## Revisión de funciones (incremento 3 · ULe-1-G y UAp-1-G)
Base: `/api/v1/ejecuciones/{id}/metricas/{metricaId}/revision-funciones`. Todas las mutaciones devuelven
`EvaluacionRevisionFuncionesDto`. 404 si la ejecución no existe o la métrica no usa este procedimiento; 422 por reglas
de dominio (mensajes del prototipo).

| Método | Ruta | Cuerpo | Notas |
|---|---|---|---|
| GET | `/` | — | Estado: funciones, documento, etapa, `pasosPermitidos[4]`, contadores, `resultado` (solo completo), `estado`, `inventarioDemostracion` |
| POST | `/inventario` | `ImportarInventarioSolicitud{texto}` | Una función por línea; sin duplicados |
| POST | `/inventario/demostracion` | — | Solo UAp-1-G (modo Precarga) |
| POST | `/extraccion-srs` | multipart `archivo` | Solo ULe-1-G: **extracción simulada** |
| PUT | `/funciones/{funcionId}` | `EditarFuncionSolicitud{nombre, referencia?}` | Cambiar el nombre reinicia verificación/revisión/observación |
| DELETE | `/funciones/{funcionId}` | — | |
| PUT | `/funciones/{funcionId}/verificacion` | `{implementada}` | |
| PUT | `/funciones/{funcionId}/revision` | `{revision?, observacion?}` | `revision`: `Documentada` / `NoDocumentada`; null conserva |
| PUT | `/navegacion` | `{paso, indiceRevision?}` | Cae en la última etapa permitida |
| POST | `/indicaciones-vistas` | — | |
| POST | `/documento` | multipart `archivo` | PDF/DOCX/TXT/MD ≤ 20 MB |
| PUT | `/documento/confirmacion` | `{confirmado}` | UAp-1-G |
| PUT | `/documentacion/enlace` | `EnlaceDocumentacionSolicitud{nombre, url}` | Solo ULe-1-G (corrección C1). URL absoluta http/https ≤ 2000, sin credenciales; nombre ≤ 200. No requiere archivo. 422 en UAp-1-G |
| PUT | `/documentacion/modalidad` | `ModalidadDocumentacionSolicitud{modalidad}` | Solo ULe-1-G: `EnlaceWeb` (usa el enlace guardado o el configurado) / `ArchivoAdjunto`. Conserva el otro, las respuestas y el progreso |
| GET | `/documento/contenido?srsExtraccion=false` | — | Binario del documento |
| POST | `/reinicio` | — | Borra documentos, funciones y respuestas; estado → Pendiente |
| GET | `/ficha` | — | HTML (`attachment`); 422 si no está completa |

Campos añadidos al DTO (corrección C1, opcionales para clientes anteriores): `modalidad` (`ArchivoAdjunto`/`EnlaceWeb`),
`enlace{nombre, url}` (en uso), `enlaceConfigurado{nombre, url}` (de `datos-demostracion/documentacion/`) y
`reglas.permiteEnlaceWeb`. KEM nunca descarga ni reenvía el contenido de la URL.

`ResultadoProporcionDto{a, b, x, aplica, porcentaje}`: `x` null y `porcentaje` «No aplica» con B = 0.
Proxy Web (mismo origen, para el visor): `GET /descargas/ejecuciones/{id}/metricas/{metricaId}/{documento|srs-extraccion|ficha}`.

## Procedimientos de medición (incrementos 4–6) — D-31

Rutas por métrica (`{m}` = ID de la métrica implementada):

| Método | Ruta | Cuerpo | Notas |
|---|---|---|---|
| GET | `/api/v1/ejecuciones/{id}/metricas/{m}/procedimiento` | — | Estado completo (DTO propio de la métrica) |
| POST | `…/procedimiento/acciones` | acción JSON con `tipo` | Aislada por (ejecución, métrica); 422 regla de negocio; 400 si falta `tipo` o es desconocido |
| POST | `…/procedimiento/acciones/imagen` | multipart: `accion` (JSON) + `archivo` | PNG/JPG/WEBP ≤ 12 MB comprobados por contenido |
| GET | `…/procedimiento/ficha` | — | Ficha en el formato del prototipo; 422 si la evaluación no está completa |
| GET | `…/procedimiento/imagenes/{Demostracion\|Evidencia}/{clave}` | — | `nosniff`, CSP restrictiva; una evidencia solo se sirve en su (ejecución, métrica) |

Encabezado común `EncabezadoProcedimientoDto{ejecucionId, metricaId, versionMetrica, estado, alcance}`;
`alcance{etiqueta, fuente, ilustrativo, actualizacionDisponible, aviso}`;
`ResultadoMedidaDto{a, b, x, aplica, formula, valor, detalle}` (`valor` con el formato del prototipo; `x` null si B = 0).
Proxy Web: `/descargas/ejecuciones/{id}/procedimientos/{m}/ficha` y `/…/imagenes/{origen}/{clave}`.

### ULe-2-S

DTO `EvaluacionValoresPredeterminadosDto{encabezado, sistema, ejemplo, pantallas[{id, nombre, tarea, frecuencia,
criticidad, capturas[{id, nombre, imagen{origen, clave}, revisada}], campos[{id, capturaId, nombre, seccion,
ubicacion{x,y,ancho,alto}, clasificacion, automatico, observacion, evidencia}], confirmada}], paso, campoActual,
indicacionesVistas, pasosPermitidos[4], capturasRevisadas, capturasTotales, pantallasConfirmadas, camposClasificados,
camposTotales, camposVerificados, camposVerificacion, resultado, deteccionSimulada, mensaje}`.

Acciones (`tipo`): `indicaciones-vistas`, `navegar{paso, campoId}`, `agregar-captura{pantallaId, nombre}` (multipart),
`editar-captura{pantallaId, capturaId, nombre}` (imagen opcional), `quitar-captura`, `confirmar-captura`,
`agregar-campo{pantallaId, capturaId, nombre, seccion, ubicacion[4]}`, `editar-campo`, `quitar-campo`,
`detectar-etiquetas` (simulada), `importar-campos{json}`, `clasificar{campoId, clasificacion: Tiene|FaltaPeroDeberia|NoAplica}`,
`verificar{campoId, automatico}`, `observar{campoId, observacion}`, `adjuntar-evidencia` (multipart), `quitar-evidencia`,
`reiniciar`, `cargar-alcance`.

### ULe-4-S

DTO `EvaluacionInterfazAutoexplicativaDto{encabezado, sistema, fuente, modulos[{id, nombre}], tareas[{id, modulo,
nombre, criticidad, frecuencia, pasos[], dato, captura{origen, clave}}], seleccionadas[], participante, evaluador, fecha,
primeraExperiencia, registros[{tareaId, resultados[SinAyuda|ConAyuda|NoCompletado|null], ayudaConsultada[], observacion}],
paso, indice, indicacionesVistas, pasosPermitidos[3], sinAyuda, conAyuda, noCompletados, pendientes, pasosTotales,
resultado, ayudaRevelada, mensaje}`.

Acciones (`tipo`): `indicaciones-vistas`, `navegar{paso, indice}`, `datos{participante, evaluador, fecha}` (null =
sin cambios), `primera-experiencia{valor}`, `seleccionar{tareaId, seleccionada}`, `responder{tareaId, paso, resultado}`,
`mostrar-ayuda{tareaId, paso}`, `solicitar-ayuda{tareaId}`, `observar{tareaId, observacion}`, `nueva-evaluacion`,
`cargar-alcance`. No admite imágenes del evaluador (422). Ficha: `KEM_Interfaz_Autoexplicativa_Ficha.html`.

### UOp-4-S

DTO `EvaluacionPersonalizacionInterfazDto{encabezado, sistema, evaluador, pantallas[{id, nombre, modulo, submodulo,
criticidad, frecuencia, captura{origen, clave}, respuesta: Personalizable|DeberiaSerlo|NoRequiere|null, observacion}],
paso, indice, indicacionesVistas, a, b, revisadas, total, deberian, noRequieren, pendientes, resultado, mensaje}`.

Acciones (`tipo`): `indicaciones-vistas`, `navegar{paso, indice}`, `datos{sistema, evaluador}` (null = sin cambios),
`responder{pantallaId, situacion}`, `observar{pantallaId, observacion}`, `limpiar-respuesta{pantallaId}`,
`agregar-pantalla{nombre, modulo, submodulo, criticidad, frecuencia}` (multipart, captura obligatoria PNG/JPG/WEBP/GIF),
`editar-pantalla{pantallaId, …}` (captura opcional), `eliminar-pantalla{pantallaId}`, `vaciar`, `reiniciar`,
`cargar-alcance`. Ficha: `KEM_User_Interface_Customizability_Ficha.csv` (disponible con inventario no vacío).

### UOp-5-S

DTO `EvaluacionMonitoreoEstadoDto{encabezado, sistema, evaluador, funciones[{id, nombre, estados[], motivo, respuesta:
bool|null, observacion}], paso, indicacionesVistas, pasosPermitidos[3], a, b, respondidas, resultado, mensaje}`.

Acciones (`tipo`): `indicaciones-vistas`, `navegar{paso}`, `datos{sistema, evaluador}`, `agregar-funcion{nombre,
estados[], motivo}`, `editar-funcion{funcionId, nombre, estados[], motivo}`, `eliminar-funcion{funcionId}`,
`responder{funcionId, valor}`, `observar{funcionId, observacion}`, `reiniciar-respuestas`, `nueva-evaluacion`.
Ficha: `KEM_M5_Ficha_de_observacion.pdf` (`application/pdf`, solo con el checklist completo).

### UOp-6-S

DTO `EvaluacionCapacidadDeshacerDto{encabezado, sistema, fuente, evaluador, fecha, modulos[], tareas[{id, modulo, nombre,
criticidad, frecuencia, pasos[], captura, capturaReferencia, deshacer, confirmar, necesita, observacion}], tareasCompletas[],
paso, indicacionesVistas, total, respondidas, pendientes, a, b, sinProteccion, fueraDeB, tareasAlcanceConfigurado,
sistemaAlcanceConfigurado, resultado, mensaje}`.

Acciones (`tipo`): `indicaciones-vistas`, `navegar{paso}` (0 Evaluación, 1 Resultados), `datos{evaluador, fecha}`,
`responder{tareaId, pregunta: Deshacer|Confirmar|Necesita, valor}`, `observar{tareaId, observacion}`, `nueva-evaluacion`,
`cargar-alcance`. Ficha: `Ficha_KEM_UOp-6-S.html` (solo con todas las tareas respondidas).

### UOp-9-S

DTO `EvaluacionSoporteEntradaDto{encabezado, sistema, formas[], catalogo[], modulos[{id, nombre}], funciones[{id, modulo,
nombre, soporta[], faltan[], observacion, revisada}], paso, indicacionesVistas, total, revisadas, pendientes, a, b,
resultado, mensaje}`.

Acciones (`tipo`): `indicaciones-vistas`, `navegar{paso}`, `formas{seleccionadas[], otra}`, `guardar-funcion{funcionId|null,
modulo, nombre}`, `eliminar-funcion{funcionId}`, `marcar{funcionId, grupo: Soporta|Falta, forma, valor}`,
`revisar{funcionId, revisada}`, `observar{funcionId, observacion}`, `reiniciar-respuestas`, `cargar-alcance`.
Resultado: `valor` = `Math.round(A/B·100)` + « %» (entero); `detalle` = «A / B». Ficha: `Ficha_M9_Input_Device_Support.html`.

### UOp-8-S

DTO `EvaluacionConsistenciaAparienciaDto{encabezado, sistema, alcance, evaluador, pantallas[{id, nombre, modulo, submodulo,
captura}], grupos[{id, nombre, criterio, confirmado, pantallas[]}], marcas[{pantallaId, discordante, aspectos[], observacion}],
sinAgrupar[], problemas[], paso, grupoActivo, indicacionesVistas, a, b, gruposConfirmados, resultado, mensaje}`.

Acciones (`tipo`): `indicaciones-vistas`, `navegar{paso}`, `ir-a-comparar`, `activar-grupo{grupoId}`, `crear-grupo`,
`editar-grupo{grupoId, nombre|null, criterio|null}`, `eliminar-grupo{grupoId}`, `mover{pantallaId, grupoId|null, antesDe|null}`,
`reordenar{pantallaId, posicion}`, `marcar{pantallaId, discordante}`, `aspectos{pantallaId, aspectos[]}`,
`observar{pantallaId, observacion}`, `confirmar-grupo{grupoId}`, `evaluador{evaluador}`, `nueva-evaluacion`, `cargar-alcance`.
Resultado: `valor` = X con 2 decimales y coma («0,92»); `detalle` = «91,7 % · X = 1 − 1/12». Ficha:
`KEM_M8_Ficha_Consistencia_Apariencia.html`.

### UOp-7-S

DTO `EvaluacionCategorizacionDto{encabezado, sistema, pantallas[{id, nombre, tarea, frecuencia, criticidad, captura}],
estructuras[{id, pantalla, nombre, tipo, perteneceA, ubicacion{x, y, ancho, alto}, familiar, conveniente, observacion}],
paso, indice, indicacionesVistas, a, b, respondidas, resultado, mensaje}`.

Acciones (`tipo`): `indicaciones-vistas`, `navegar{paso, indice}`, `responder{estructuraId, pregunta: Familiar|Conveniente,
valor}`, `observar{estructuraId, observacion}`, `guardar-estructura{estructuraId|null, pantallaId, nombre, tipoEstructura,
perteneceA, ubicacion[4]|null}`, `eliminar-estructura{estructuraId}`, `guardar-pantalla{pantallaId|null, nombre, tarea}`
(multipart con captura PNG/JPG/WEBP; obligatoria al añadir), `vaciar`, `reiniciar-respuestas`, `cargar-alcance`.
Nota: la propiedad se llama `tipoEstructura` porque `tipo` es el discriminador de la acción. Ficha: `KEM_Categorizacion_Ficha.csv`.
