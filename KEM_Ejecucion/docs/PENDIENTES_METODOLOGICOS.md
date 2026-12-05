# Pendientes metodológicos y técnicos

Se mantienen abiertos **M-01…M-06** y **T-01…T-10** del análisis previo (`Documentacion/KEM_Entregables_Fase_Ejecucion.md`)
hasta su resolución expresa. Este registro añade su estado en KEM y los nuevos pendientes.

| Código | Tema | Estado en el incremento 3 |
|---|---|---|
| M-01 | (análisis previo). UOp-8-S implementada provisionalmente en Operabilidad (X = 1 − A/B), sin duplicar en Aesthetics | Abierto |
| M-02 | UOp-4-S (M4): fórmula y método | **Abierto.** Implementación autorizada (incremento 5) conservando el método del prototipo: unidad de evaluación **pantalla** (ISO/IEC 25023: elementos de interfaz), A = «Es personalizable», B = A + «debería serlo», X = A/B, B = 0 → «No aplica» (A-05). Capturas **reemplazables** en `datos-demostracion/UOp-4-S/imagenes/` (maquetas SVG del prototipo); no se inventan capturas ni resultados. Pendiente: decisión de la autora sobre la unidad de evaluación. |
| M-03 | (análisis previo). UOp-9-S implementada sin criterio de soporte parcial: A = revisada ∧ ≥ 1 forma soportada ∧ ninguna faltante; una función con soporte parcial cuenta en B y no en A | Abierto |
| M-04 | Correspondencia prototipo ↔ ID ISO | **Confirmado por la autora** para L_M1 ↔ ULe-1-G y AR_M1 ↔ UAp-1-G (evidencia en `TRAZABILIDAD.md`). Se mantiene abierto para las demás métricas. |
| M-05, M-06 | (análisis previo). M-06 en UOp-8-S: los grupos, marcas y notas residuales del prototipo M8 **no se cargan**; la evaluación inicia sin grupos | Abiertos |
| T-01…T-10 | (análisis previo) | Abiertos. T-03 (UOp-5-S): el generador PDF propio del prototipo M5 se portó a C# sin bibliotecas (`GeneradorPdfFicha`, A-07); pendiente de validación de la autora. |
| P-01 | Validación final de los textos adaptados de AR_M1 (A-01) | Parcial: la omisión de «Cada escenario debe representar una tarea con un objetivo concreto» fue **aprobada** (inc. 4); el resto de textos adaptados sigue pendiente de la autora |
| P-02 | Inventario definitivo de funciones de SIGES – Flota Vehicular para ULe-1-G y UAp-1-G | Pendiente de la autora (hoy: fixtures sintéticos) |
| P-03 | SRS y manual de usuario reales de demostración | Pendiente de la autora |
| P-04 | Extractor definitivo de funciones desde SRS (sustituye a la simulación) | Pendiente de decisión; requerirá autorización si usa proveedores externos |
| P-05 | Catálogo de «Estética de la interfaz de usuario» (solo UIn-1-S conocido) | Pendiente |
| P-06 | IDs ULe-2-S y UOp-9-S aceptados por respaldo metodológico (ISO 25023:2016); no figuran literalmente en sus HTML | Aceptado; se documenta |
| P-07 | `Documentacion/Especificacion_KEM.md` mencionaba ISO/IEC 25010:2023 / «Capacidad de interacción» como característica raíz | **Resuelto (inc. 4)**: con autorización expresa de la autora se corrigieron solo las dos referencias normativas (párrafo inicial y §3: Usabilidad ISO/IEC 25010:2011, sus cuatro subcaracterísticas, medidas ISO/IEC 25023:2016). Normas originales y prototipos intactos |
| P-09 | Validar los textos de interfaz nuevos de la modalidad «enlace web» de ULe-1-G (A-03) | Pendiente de la autora |
| P-10 | Ejecuciones sintéticas creadas durante el diagnóstico de I-01 (136 «Concurrencia sintetica» —96 del diagnóstico y 40 de la verificación—, 2 de reproducción «Producto sintetico CP/CP2» y 1 «Retest correccion inc. 3») permanecen en `kem_ejecucion`; no se eliminaron (protección de datos) | **Decidido**: se conservan; no se eliminan ni modifican. Las pruebas automáticas usan bases temporales aisladas |
| P-11 | UOp-7-S (M7): el alcance ilustrativo del prototipo usa el sistema «SIGES – Comercial» (pantalla «Nueva venta», captura **maqueta SVG**), distinto de «SIGES – Flota Vehicular» | Pendiente de la autora: alcance real (pantallas priorizadas, estructuras con su ubicación y capturas reales). Se conserva el dato del prototipo, rotulado como ilustrativo, en `datos-demostracion/UOp-7-S/` |
| P-08 | Versión del catálogo persistida (`2026.12-inc1`) no se incrementó al cambiar textos | **Resuelto (inc. 4)**: versionado simple por incremento (`2026.12-incN`), historial compatible en `CatalogoMetricasEstatico.Historial` (D-32, CATALOGO_METRICAS.md) |

## Pendientes de validación de los recursos reales (2026-12-05)

| ID | Pendiente | Estado |
|---|---|---|
| P-R1 | ULe-4-S: tareas y ayudas por paso de T01–T04 autorizadas para la demostración; validar en Plazafer QA (en especial entrega inmediata/diferida y tipo de crédito). Las capturas son recortes de referencia del manual y pueden ser de una versión anterior (la de T04-P03 muestra «Inmediata» seleccionada). | Abierto |
| P-R2 | UOp-4-S: frecuencia y criticidad de las 4 pantallas, provisionales (autorizadas para la demostración; no son mediciones). | Abierto |
| P-R3 | UOp-5-S: las 4 funciones propuestas están autorizadas para la demostración; falta contrastarlas con un SRS de Flota. | Abierto |
| P-R4 | UOp-9-S: 8 funciones propuestas (FV-F01…F08) y formas de entrada editables, autorizadas para la demostración. | Abierto |
| P-R5 | UOp-6-S: procedimientos de las 8 tareas pendientes de comprobar; solo T01, T02, T05 y T06 tienen manual específico. Criticidad/frecuencia heredadas del alcance anterior en T01–T04 y T06 (equivalencia por nombre; T06 «confirmar» ≈ «aprobar»); sin definir en T05, T07 y T08. | Abierto |
| P-R6 | SRS de SIGES – Gestión Comercial: borrador de referencia, no oficial validado. Las variantes de entrega y la consulta de ventas del inventario no figuran literalmente en él. | Abierto |
| P-R7 | UAp-2-S: hay un prototipo nuevo (`referencias/UAp-2-S_Demonstration_Coverage_SIGES.html` en el paquete V3). **Prototipo disponible, métrica no implementada**; migrar solo con autorización. | **Resuelto (inc. 7)**: implementada con autorización |
| P-R8 | ULe-2-S: frecuencia y criticidad «Alta» de las 2 pantallas, asignadas por la autora para la demostración; no son mediciones. | Abierto |

## Pendientes del incremento 7 (2026-12-05)

| ID | Pendiente | Estado |
|---|---|---|
| P-I7-01 | UIn-1-S: el rigor (A/B/C) y los umbrales (6/5/4 sobre 7) se heredan de fases previas en el prototipo; al no integrarse esas fases se usa el valor por defecto independiente (B, ≥ 5.00), rotulado «no normativo» | Pendiente de la autora |
| P-I7-02 | UOp-3-S (Personalización funcional): sin prototipo; visible como pendiente, no implementada | **Resuelto (2026.12-inc8)**: prototipo recibido e implementado |
| P-I7-03 | UIn-1-S: el ID se toma de ISO/IEC 25023:2016 (Appearance aesthetics of user interfaces); el HTML lo rotula solo como «Estética de la interfaz · CALISTA» | Aceptado; se documenta |
| P-I8-01 | UOp-3-S: el inventario de 6 funciones procede del análisis de código precalculado en el prototipo (5 parámetros AdminTI y 1 función de catálogo); las rutas de Flota no se comprobaron en el ambiente QA | Pendiente de la autora |
