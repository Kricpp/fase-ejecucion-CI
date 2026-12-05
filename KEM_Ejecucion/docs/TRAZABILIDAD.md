# Matriz de trazabilidad — norma ↔ prototipo ↔ implementación .NET

Modelo **ISO/IEC 25010:2011**, característica **Usabilidad**; medidas **ISO/IEC 25023:2016**.
Exactamente cuatro subcaracterísticas: Appropriateness Recognizability, Learnability, Operability, User Interface
Aesthetics (interfaz: «Estética de la interfaz de usuario»).

| Subcaracterística | ID ISO 25023 | Prototipo | Correspondencia (M-04) | Implementación .NET | Versión | Pruebas |
|---|---|---|---|---|---|---|
| Reconocimiento de la adecuación | UAp-1-G Description completeness | AR_M1 | **Confirmada por la autora** (inc. 3) con adaptación A-01 | Implementada: `EstrategiasRevisionFunciones.CompletitudDescripcion`, `FlujoUAp1G` | 1 | `RevisionFuncionesPruebas`, `RevisionFuncionesApiPruebas` |
| Capacidad de aprendizaje | ULe-1-G User guidance completeness | L_M1 | **Confirmada por la autora** (inc. 3) | Implementada: `EstrategiasRevisionFunciones.CompletitudOrientacionUsuario`, `FlujoULe1G` | 1 | ídem |
| Capacidad de aprendizaje | ULe-2-S Entry fields defaults | L_M2 | Aceptada (P-06) | **Implementada y probada** (inc. 4): `EvaluacionValoresPredeterminados`, `ProcedimientoValoresPredeterminados`, `FlujoULe2S`; A-04 | 1 | `ValoresPredeterminadosPruebas`, `ValoresPredeterminadosApiPruebas` |
| Capacidad de aprendizaje | ULe-4-S Self-explanatory user interface | L_M4 | Abierta | **Implementada y probada** (inc. 4): `EvaluacionInterfazAutoexplicativa`, `ProcedimientoInterfazAutoexplicativa`, `FlujoULe4S`; A-06 | 1 | `InterfazAutoexplicativaPruebas`, `InterfazAutoexplicativaApiPruebas` |
| Operabilidad | UOp-4-S User interface customizability | M4 | Abierta (M-02) | **Implementada y probada** (inc. 5): `EvaluacionPersonalizacionInterfaz`, `ProcedimientoPersonalizacionInterfaz`, `FlujoUOp4S`; A-05 | 1 | `PersonalizacionInterfazPruebas`, `PersonalizacionInterfazApiPruebas` |
| Operabilidad | UOp-5-S Monitoring capability | M5 | Abierta | **Implementada y probada** (inc. 5): `EvaluacionMonitoreoEstado`, `ProcedimientoMonitoreoEstado`, `GeneradorPdfFicha`, `FlujoUOp5S`; A-07 | 1 | `MonitoreoEstadoPruebas`, `MonitoreoEstadoApiPruebas` |
| Operabilidad | UOp-6-S Undo capability | M6 | Abierta | **Implementada y probada** (inc. 5): `EvaluacionCapacidadDeshacer`, `ProcedimientoCapacidadDeshacer`, `FlujoUOp6S`; A-08 | 1 | `CapacidadDeshacerPruebas`, `CapacidadDeshacerApiPruebas` |
| Operabilidad | UOp-7-S Understandable categorization of information | M7 | Abierta | **Implementada y probada** (inc. 5): `EvaluacionCategorizacion`, `ProcedimientoCategorizacion`, `FlujoUOp7S`; A-09; P-11 | 1 | `CategorizacionPruebas`, `CategorizacionApiPruebas` |
| Operabilidad | UOp-8-S Appearance consistency | M8 | Abierta | **Implementada y probada** (inc. 6): `EvaluacionConsistenciaApariencia`, `ProcedimientoConsistenciaApariencia`, `FlujoUOp8S`; X = 1 − A/B; permanece en Operabilidad (M-01); grupos residuales no cargados (M-06); A-10 | 1 | `ConsistenciaAparienciaPruebas`, `ConsistenciaAparienciaApiPruebas` |
| Operabilidad | UOp-9-S Input device support | M9 | Aceptada (P-06) | **Implementada y probada** (inc. 6): `EvaluacionSoporteEntrada`, `ProcedimientoSoporteEntrada`, `FlujoUOp9S`; sin soporte parcial (M-03); A-11 | 1 | `SoporteEntradaPruebas`, `SoporteEntradaApiPruebas` |
| Estética de la interfaz de usuario | UIn-1-S | — | — | Sin prototipo | — | — |

## Evidencia M-04 (L_M1 ↔ ULe-1-G, AR_M1 ↔ UAp-1-G)

| Elemento | L_M1 → ULe-1-G | AR_M1 → UAp-1-G |
|---|---|---|
| Nombre ISO | *User guidance completeness* (25023:2016, Learnability) | *Description completeness* (25023:2016, Appropriateness recognizability) |
| Identificador en el HTML | Pie lateral «ULe-1-G»; breadcrumb «KEM / Capacidad de aprendizaje / ULe-1-G» | Pie lateral «UAp-1-G»; breadcrumb «KEM / Reconocimiento de la adecuación / UAp-1-G» |
| Objeto medido | Funciones implementadas descritas en la documentación de usuario | Escenarios (KEM: funciones, A-01) descritos en el SRS |
| Fórmula | X = A/B — confirmada por la autora | X = A/B — prototipo + confirmación |
| Confirmación | Autorización del incremento 3: «Confirma M-04» | ídem |

## Funcionalidades del prototipo ↔ implementación

| Función del prototipo | L_M1 | AR_M1 | .NET (dónde) |
|---|---|---|---|
| Indicaciones al entrar (una vez) y botón «Indicaciones» | ✔ | ✔ | `FlujoRevisionFunciones` + `MetricIntroduction`; `IndicacionesVistas` persistido |
| Adjuntar/cambiar documento (PDF, DOCX, TXT, MD) | ✔ | ✔ (solo SRS) | `POST /documento`; `LectorDocumentos`; evidencia en PostgreSQL |
| Documentación de usuario por enlace web y «Consultar documentación» (pestaña nueva) | (KEM, A-03) | — | `PUT /documentacion/enlace` y `/documentacion/modalidad`; `EnlaceDocumentacion`; `datos-demostracion/documentacion/` |
| Confirmación «es el SRS del sistema evaluado» | — | ✔ | `PUT /documento/confirmacion`; regla `RequiereDocumentoConfirmado` |
| SRS sin texto legible rechazado | — | ✔ | regla `ExigeTextoLegible` |
| Cambiar SRS reinicia revisión, observaciones y confirmación | — | ✔ | `VincularDocumento` + regla `ReiniciaRevisionAlCambiarDocumento` |
| Importar lista (viñetas, numeración, ≤ 250, sin duplicados) | ✔ | ✔ | `ImportarLista`, `ClaveNombre` |
| Inventario inicial por extracción simulada desde SRS | (KEM) | — | `POST /extraccion-srs`, `ExtractorFuncionesSrsSimulado` |
| Precarga de inventario | — | (KEM) | `POST /inventario/demostracion` |
| Verificar (Sí/No), editar, quitar con confirmación | ✔ | ✔ | `PUT /funciones/{id}/verificacion`, `PUT/DELETE /funciones/{id}` |
| Progreso «N de M funciones verificadas» | ✔ | ✔ | `Verificadas` |
| Revisión una a una, barra de progreso, observación ≤ 3000 | ✔ | ✔ | `PUT /funciones/{id}/revision` |
| Siguiente / Revisar pendientes / Ver resultado | ✔ | ✔ | `SiguienteRevisionAsync` (misma lógica que `reviewNext`) |
| Etapas habilitadas (`allowed`) y navegación lateral | ✔ | ✔ | `Permitido`, `PasosPermitidos`, `PUT /navegacion` |
| Visor: búsqueda, resaltado, ↑/↓, paginación PDF/Word/texto | ✔ | ✔ | `VisorDocumento.razor` + `visor-documentos.js` |
| Resultado A, B, X («No aplica» con B = 0) | ✔ | ✔ | `ResultadoProporcion` (Dominio) |
| Descargar ficha HTML | ✔ | ✔ | `GET /ficha`, proxy Web `/descargas/.../ficha` |
| Guardar y reanudar | localStorage + IndexedDB | ídem | PostgreSQL (evaluación, funciones, evidencias) |
| Reiniciar evaluación con confirmación | ✔ | ✔ | `POST /reinicio` |

Nota: los prototipos rotulan la característica como «CAPACIDAD DE INTERACCIÓN» (terminología 25010:2023). Por decisión
de la autora, KEM muestra **«USABILIDAD»** (25010:2011) en el pie lateral, breadcrumbs y panel.

## ULe-2-S (L_M2) — funcionalidades del prototipo ↔ implementación (incremento 4)

| Función del prototipo | .NET (dónde) |
|---|---|
| Indicaciones al entrar y botón «Indicaciones» | `FlujoProcedimientoBase` + `MetricIntroduction`; `IndicacionesVistas` persistido (se conserva tras «Importar alcance») |
| Alcance filtrado (priorizadas, con entrada de datos, frecuencia y criticidad altas) | `EvaluacionValoresPredeterminados.Crear`; `datos-demostracion/ULe-2-S/alcance.json` |
| «Importar alcance» | acción `cargar-alcance` (reinicio controlado); aviso «Actualizar alcance» si cambia la huella |
| Selectores Pantalla / Captura con ✓, progreso de capturas | `FlujoULe2S` (inventario) |
| «+ Añadir capturas» (PNG/JPG/WEBP ≤ 12 MB, varias) | `agregar-captura` multipart; validación por contenido en `ProcedimientoMetrica.GuardarImagenAsync` |
| Editar captura, reemplazar imagen (quita campos), quitar captura | `editar-captura`, `quitar-captura` |
| Tabla de campos, clic resalta el recuadro | `ImagenConMarcas` |
| «Detectar etiquetas» (OCR) | **simulado** (A-04): `detectar-etiquetas`, `IDetectorCamposCaptura` |
| «Importar de IA» (instrucción fija + JSON) | `importar-campos`, `LeerCandidatos` (admite ```json y `{fields}`) |
| «+ Campo» / Editar campo con recuadro arrastrado (mín. 0,3 %) | `agregar-campo`/`editar-campo`; `kemMarcado` (JS); `Ubicacion.Crear` (validateBox) |
| Confirmar captura / Confirmar pantalla (bloqueo sin campos) | `confirmar-captura`; `ConfirmarCaptura` |
| Clasificación (Sí, tiene / No tiene, pero debería / No aplica), ← Anterior / Siguiente → | `clasificar`, `navegar` |
| Verificación Sí/No, observación ≤ 2000, evidencia por pegado (Ctrl+V) o subida, ver/quitar | `verificar`, `observar`, `adjuntar-evidencia`, `quitar-evidencia`; `kemPegado` (JS) |
| «No hay campos para verificar» | `FlujoULe2S` |
| Resultado X = A/B (es-PE, máx. 2 decimales), «No aplica» con B = 0 | `ResultadoMedida.Proporcion`; `FormatoMedida.Porcentaje(x, 2)`; estado No aplicable con justificación |
| Detalle por campo, distribución de B | `FlujoULe2S` (resultados) |
| «Descargar ficha» `KEM_Ficha_Valores_Predeterminados.html` con evidencias incrustadas | `GenerarFichaAsync` + `FichaHtml`; proxy `/descargas/.../procedimientos/ULe-2-S/ficha` |
| «Reiniciar evaluación» (conserva inventario) | `reiniciar` |
| «Guardar HTML» | sustituido por PostgreSQL (D-31) |

## ULe-4-S (L_M4) — funcionalidades del prototipo ↔ implementación (incremento 4)

| Funcionalidad del prototipo | Implementación .NET |
|---|---|
| Cuadro introductorio «Una primera experiencia con el sistema» | `MetricIntroduction` + catálogo (textos literales) |
| Datos de la evaluación (participante, evaluador, fecha) y confirmación de primera experiencia | `DefinirDatos` (cada campo por separado), `DefinirPrimeraExperiencia` |
| Tareas priorizadas con módulo, criticidad, frecuencia y nº de pasos; selección | `Crear` (priorizadas seleccionadas), `Seleccionar`; `datos-demostracion/ULe-4-S/alcance.json` |
| Reglas de etapas (`go`) | `Permitido`, `Navegar` (mensajes literales) |
| Vista del participante («Tu tarea», «Necesito ayuda», «Terminé la tarea», «Ayuda · Paso i», captura de apoyo) | `VistaParticipante` + `SolicitarAyuda` (primer paso sin registrar) |
| Registro del evaluador por paso (Pendiente / Sin ayuda / Con ayuda / No completado), «Mostrar ayuda de este paso», ayuda consultada | `Responder`, `MostrarAyuda` (borra «Sin ayuda» previo y lo bloquea) |
| Observaciones por tarea | `Observar` (≤ 3000) |
| Resultados: X = A/B (`toFixed(2)`), tarjetas A, B, tareas; barra sin ayuda / con ayuda / no completados; detalle | `Conteos`, `Resultado`, `AResultado` (`FormatoMedida.Fijo(x, 2)`), `FlujoULe4S` |
| «Guardar ficha» `KEM_Interfaz_Autoexplicativa_Ficha.html`, «Imprimir / PDF» | `GenerarFichaAsync`; proxy `/descargas/.../procedimientos/ULe-4-S/ficha`; `print` (A-06) |
| «Nueva evaluación» (confirmación; selecciona todas las tareas) | `NuevaEvaluacion` |
| `localStorage` | PostgreSQL `EstadosMetrica` (A-06) |

## UOp-4-S (M4) — funcionalidades del prototipo ↔ implementación (incremento 5)

| Funcionalidad del prototipo | Implementación .NET |
|---|---|
| Indicaciones «User interface customizability» (abre al iniciar) | `MetricIntroduction` + catálogo |
| Inventario: Sistema, «Evaluador · Usuario avanzado», tarjetas con captura, chips, id, Editar / Eliminar, «+ Añadir pantalla», «Vaciar inventario», «Continuar a evaluación →» | `DefinirDatos`, `AgregarPantalla` (captura obligatoria), `EditarPantalla` (nueva captura borra respuesta), `EliminarPantalla`, `Vaciar` |
| «Importar inventario / avance» | `cargar-alcance` (inventario configurado; A-05) |
| Evaluación: barra con A/B/Revisadas, progreso, visor con ◀ ▶ y «Ampliar ↗», tira numerada, 3 opciones, observaciones, «Limpiar respuesta», «Ver resultado →» bloqueado con pendientes | `FlujoUOp4S`; `Responder`, `Observar`, `LimpiarRespuesta`, `Navegar` |
| Resultados: badge, aviso de pendientes, 4 tarjetas, barra segmentada, leyenda, unidad «pantalla», detalle con «Revisar» | `Conteos`, `Resultado`, `AResultado` (`Intl es-PE` máx. 1 decimal + «%») |
| «Descargar ficha CSV» (BOM, `;`, protección `=+@-`), «Imprimir» | `GenerarFichaAsync` + `FichaHtml.Csv`; `ImprimirAsync` |
| «Reiniciar evaluación» | `Reiniciar` (conserva inventario) |
| «Guardar avance» / «Descargar HTML con avance» | Persistencia PostgreSQL (A-05) |

## UOp-5-S (M5) — funcionalidades del prototipo ↔ implementación (incremento 5)

| Funcionalidad del prototipo | Implementación .NET |
|---|---|
| Sin datos precargados; registro de funciones (F01…), estados como etiquetas (Enter / «Añadir», sin duplicados normalizados, máx. 30), motivo, Editar / Eliminar | `AgregarFuncion`, `EditarFuncion` (cambio de nombre/estados borra la respuesta: «Función actualizada…»), `EliminarFuncion`, `Normalizar`; `FlujoUOp5S` |
| «Datos de la evaluación» (Sistema, Evaluador) y línea de contexto | `DefinirDatos` |
| Etapas con bloqueo («Añade al menos una función.», «Completa el checklist de todas las funciones.») | `Permitido`, `Navegar` |
| Checklist Sí/No con progreso y observación | `Responder`, `Observar` |
| Resultados: 4 tarjetas, cobertura, detalle | `Conteos`, `AResultado` (`es-PE` máx. 1 decimal + « %») |
| «Descargar ficha PDF» `KEM_M5_Ficha_de_observacion.pdf` con generador PDF propio | `GeneradorPdfFicha` (port de `buildFichaPDF`, sin bibliotecas) + `GenerarFichaAsync` |
| Menú «Opciones»: Reiniciar respuestas / Nueva evaluación | `ReiniciarRespuestas`, `NuevaEvaluacion` |
| «Guardar avance» / «Cargar avance» (JSON), `localStorage` | Persistencia PostgreSQL (A-07) |

## UOp-6-S (M6) — funcionalidades del prototipo ↔ implementación (incremento 5)

| Funcionalidad del prototipo | Implementación .NET |
|---|---|
| Inventario ilustrativo (`seed`, 8 tareas con pasos y captura de referencia PNG) reemplazable | `datos-demostracion/UOp-6-S/alcance.json` + `imagenes/*.png`; `ProcedimientoCapacidadDeshacer.CrearNuevaAsync` |
| `normalizeScope` (módulos únicos, tarea válida, `prioritized:false` excluida) y sus mensajes | `EvaluacionCapacidadDeshacer.Crear` |
| «Datos de evaluación» (Sistema solo lectura, Evaluador, Fecha) + etiqueta de fuente | `DefinirDatos`, `Fuente`; `FlujoUOp6S` |
| Filtro por módulo, «Buscar tarea», «Solo sin completar», progreso, orden criticidad → frecuencia | `FlujoUOp6S.Visibles` (estado de interfaz, no persistido, como el prototipo) |
| Preguntas 1–3 Sí/No; cambiar deshacer/confirmar borra «necesidad» | `Responder` |
| «Ver tarea» (captura de referencia o aviso de captura no disponible, pasos, etiquetas) | Diálogo `verTarea` + `UrlImagen` |
| «Continuar a resultados»: resalta pendientes, activa «Solo sin completar», «Responda las N tareas…» / «Cargue el inventario previo…» | `ContinuarAsync` + `Navegar` (validación también en el Dominio) |
| Resultados: 4 tarjetas, cobertura, ficha en pantalla con `outcome(t)` | `Conteos`, `AResultado`, `Resultado(t)` |
| «Descargar ficha» `Ficha_KEM_UOp-6-S.html`; «Imprimir / PDF» | `GenerarFichaAsync` (mismo HTML y estilos); `ImprimirAsync` |
| «Nueva evaluación» (conserva tareas, capturas y pasos) | `NuevaEvaluacion` |
| «Cargar inventario previo» (archivo JSON) | Recarga del inventario configurado (A-08) |
| «Guardar» (HTML portable) y `localStorage` | Persistencia PostgreSQL por (ejecución, métrica) (A-08) |

## UOp-7-S (M7) — funcionalidades del prototipo ↔ implementación (incremento 5)

| Funcionalidad del prototipo | Implementación .NET |
|---|---|
| Alcance `kem-data` (sistema, pantallas con captura, estructuras con `box` en %) | `datos-demostracion/UOp-7-S/alcance.json` + `imagenes/P01.svg` (maqueta del prototipo); `ProcedimientoCategorizacion.CrearNuevaAsync` |
| `validate(raw)` y sus mensajes | `EvaluacionCategorizacion.Crear` |
| Estructuras: resumen, chips, tabla por pantalla, «+ Añadir estructura», «Vaciar inventario» | `FlujoUOp7S` paso 0; `GuardarEstructura`, `Vaciar` |
| Editar estructura: Nombre, Tipo (Título/Sección/Subsección/Pestaña), Pertenece a, zona por arrastre (≥ 1 %: «Marca una zona más amplia.»); cambios reinician respuestas; «Eliminar» | `kemMarcado` (kem.js, opción `conservar`) + `GuardarEstructura`, `EliminarEstructura` |
| Editar / añadir pantalla: Pantalla, Tarea, «Reemplazar captura» PNG/JPG/WEBP ≤ 12 MB; captura nueva reinicia zonas y respuestas («Captura actualizada…») | `GuardarPantalla` + evidencia `CapturaEvaluacion` (se libera al reemplazar o vaciar) |
| Evaluación una estructura a la vez: captura con zona resaltada, «Ampliar captura», dos preguntas Sí/No, observación, tira numerada, Anterior/Siguiente/Ver resultado, «Reiniciar respuestas» | `FlujoUOp7S` paso 1; `Responder`, `Observar`, `Navegar`, `ReiniciarRespuestas` |
| Resultados: 4 tarjetas, detalle enlazado a la revisión, «Criterio de cálculo» | `FlujoUOp7S` paso 2; `Conteos`, `AResultado` |
| «Descargar ficha» `KEM_Categorizacion_Ficha.csv` | `GenerarFichaAsync` (`FichaHtml.Csv`: BOM, `;`, CRLF, protección contra fórmulas) |
| «Cargar alcance» (JSON), «Guardar avance» (JSON), «Guardar HTML» | Recarga del alcance configurado; persistencia PostgreSQL (A-09) |
| Procesamiento automático | **Ninguno en el prototipo** (sin OCR, notebooks ni IA): nada simulado; estructuras y zonas las define el evaluador o el alcance |

## UOp-8-S (M8) — funcionalidades del prototipo ↔ implementación (incremento 6)

| Funcionalidad del prototipo | Implementación .NET |
|---|---|
| Inventario `kem-data` (sistema, alcance, pantallas con módulo/submódulo y captura) | `datos-demostracion/UOp-8-S/alcance.json` + 12 maquetas SVG; `ProcedimientoConsistenciaApariencia.CrearNuevaAsync` (solo sistema, alcance y pantallas: M-06) |
| `validate`/`setInventory` y sus mensajes (ids `UI-n` por defecto, captura obligatoria) | `EvaluacionConsistenciaApariencia.Crear` |
| Agrupar: tablero «Pantallas por agrupar», «＋ Crear grupo» («Grupo k»), nombre y «¿Por qué deberían parecerse?», arrastre y selector de grupo, «Eliminar» con confirmación | `FlujoUOp8S` paso 0 (arrastre HTML5 + selector); `CrearGrupo`, `EditarGrupo`, `Mover`, `EliminarGrupo` |
| `problems()` y bloqueo de «Comparar grupos →» | `Problemas()`, `IrAComparar` (`MensajeAgrupacionIncompleta`) |
| Comparar: pestañas ✓/○, carrusel de 3 «i–j de n», arrastre por barra superior y miniaturas, «Presenta una apariencia diferente», aspectos, «¿Qué diferencia encontró?», «Confirmar revisión del grupo», «Siguiente grupo →»/«Ver resultados →» | `FlujoUOp8S` paso 1; `Reordenar` (también con flechas de teclado), `Marcar`, `DefinirAspectos`, `Observar`, `ConfirmarGrupo` |
| Editar tras confirmar desconfirma el grupo; mover a otro grupo borra la marca | `ReemplazarMarca`, `EditarGrupo`, `Mover` |
| Resultados: B, A, grupos revisados, X con 2 decimales y coma, «%·X = 1 − A/B», tabla y evaluador | `FlujoUOp8S` paso 2; `Conteos`, `AResultado` |
| «↓ Descargar ficha» `KEM_M8_Ficha_Consistencia_Apariencia.html` con capturas | `GenerarFichaAsync` (capturas incorporadas como data URI) |
| «Nueva evaluación» (conserva inventario), «Inventario del alcance», «Cargar inventario o avance» | `NuevaEvaluacion`; recarga del alcance configurado (A-10) |
| Procesamiento automático | **Ninguno en el prototipo**: nada simulado |

## UOp-9-S (M9) — funcionalidades del prototipo ↔ implementación (incremento 6)

| Funcionalidad del prototipo | Implementación .NET |
|---|---|
| Datos `initial`/`setScope` (sistema, formas de entrada, módulos, funciones; `prioritized:false` excluidas) | `datos-demostracion/UOp-9-S/alcance.json`; `ProcedimientoSoporteEntrada.CrearNuevaAsync` |
| `valid()` y sus mensajes («Datos inválidos», «Alcance inválido», «Función inválida») | `EvaluacionSoporteEntrada.Crear` |
| Matriz: selector de módulo, «n de m revisadas», «Buscar función…», «Solo pendientes», progreso, grupos «Actualmente soporta» / «No soporta, pero debería soportar», «Revisada» | `FlujoUOp9S` paso 0 |
| Marcar en un grupo desmarca el otro; cualquier cambio desmarca «Revisada»; «Revisada» exige una marca | `Marcar`, `Revisar` (`MensajeMarcaRequerida`) |
| Fila «Observación · función» con «¿Por qué debería admitir …?» | `Observar` (no desmarca «Revisada») |
| «Formas de entrada» (catálogo + Otra ≤ 50; 1–12; si cambian, se filtran marcas y todo queda sin revisar) | `DefinirFormas` |
| «Agregar función» / «Editar función» / «Eliminar función» y sus mensajes | `GuardarFuncion`, `EliminarFuncion` |
| «Continuar →» con «Agrega al menos una función…» / «Revisa las N funciones pendientes…» | `Navegar` |
| Resultados: tarjetas, cobertura con barra y leyenda, ficha en pantalla, «Reiniciar respuestas» | `FlujoUOp9S` paso 1; `Conteos`, `AResultado` (`Math.round` → `PorcentajeEntero`), `ReiniciarRespuestas` |
| «Descargar ficha» `Ficha_M9_Input_Device_Support.html` | `GenerarFichaAsync` (mismo `metricSummary()` + `detail()`) |
| «Guardar» (HTML portable con estado) y `localStorage` | Persistencia PostgreSQL (A-11) |
| Procesamiento automático | **Ninguno en el prototipo**: nada simulado |
