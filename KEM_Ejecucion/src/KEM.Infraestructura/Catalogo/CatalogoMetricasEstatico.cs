using KEM.Aplicacion.Puertos;
using KEM.Dominio.Catalogo;
using static KEM.Dominio.Catalogo.TipoSeccionIntroduccion;

namespace KEM.Infraestructura.Catalogo;

/// <summary>
/// Adaptador de catálogo estático y versionado.
/// - IDs y nombres ISO verificados contra ISO/IEC 25023:2016 (Documentacion/ISO_IEC_25023_2016).
/// - Nombres en español, fórmulas e indicaciones copiados literalmente de los prototipos (Prototipo_KEM).
/// - No se inventan textos: los campos que el prototipo no muestra quedan en null.
/// Ver docs/CATALOGO_METRICAS.md para la trazabilidad de cada valor.
/// </summary>
public sealed class CatalogoMetricasEstatico : ICatalogoMetricas
{
    /// <summary>Versión vigente (P-08: avanza con cada incremento que cambia el catálogo).</summary>
    public const string VersionActual = "2026.12-inc8";

    /// <summary>
    /// Historial compatible (D-32). Una ejecución conserva la versión con la que se guardó su selección; al volver a
    /// guardarla adopta la vigente. Ninguna versión elimina métricas ni cambia sus IDs.
    /// </summary>
    public static IReadOnlyList<VersionCatalogo> HistorialVersiones { get; } =
    [
        new("2026.12-inc1", "Incrementos 1 a 3",
            "Catálogo inicial (ISO/IEC 25023:2016, 22 métricas). En el incremento 3 se implementaron ULe-1-G y UAp-1-G y se adaptaron textos (A-01) sin publicar versión nueva (origen de P-08)."),
        new("2026.12-inc4", "Incremento 4",
            "Versionado por incremento (P-08). ULe-2-S y ULe-4-S implementadas. Sin cambios de IDs ni de fórmulas de métricas existentes."),
        new("2026.12-inc7", "Incremento 7",
            "UAp-2-S, UAp-3-S, ULe-3-S, UOp-1-G, UOp-2-G y UIn-1-S con prototipo e implementadas. UOp-3-S sigue sin prototipo. Sin cambios de IDs ni de fórmulas existentes."),
        new("2026.12-inc8", "UOp-3-S",
            "UOp-3-S (Personalización funcional) con prototipo e implementada: las 17 métricas del catálogo tienen prototipo. Sin cambios de IDs ni de fórmulas existentes."),
    ];

    public IReadOnlyList<VersionCatalogo> Historial => HistorialVersiones;

    private static readonly IReadOnlyList<string> Vacio = [];

    public string Version => VersionActual;

    public CaracteristicaRaiz Caracteristica { get; } =
        new("Usabilidad", "Usability", "ISO/IEC 25010:2011", "ISO/IEC 25023:2016");

    /// <summary>Asignación definitiva de productos por subcaracterística (autora, actualización de recursos reales).</summary>
    public const string ProductoGestionComercial = "SIGES – Gestión Comercial";
    public const string ProductoFlotaVehicular = "SIGES – Flota Vehicular";

    public IReadOnlyList<Subcaracteristica> Subcaracteristicas { get; } =
    [
        new(CodigoSubcaracteristica.AppropriatenessRecognizability, "Reconocimiento de la adecuación",
            "Appropriateness recognizability", "AppropriatenessRecognizability", 1, null, ProductoGestionComercial),
        new(CodigoSubcaracteristica.Learnability, "Capacidad de aprendizaje",
            "Learnability", "Learnability", 2, null, ProductoGestionComercial),
        new(CodigoSubcaracteristica.Operability, "Operabilidad",
            "Operability", "Operability", 3, null, ProductoFlotaVehicular),
        new(CodigoSubcaracteristica.Aesthetics, "Estética de la interfaz de usuario",
            "User interface aesthetics", "Aesthetics", 4,
            "ISO/IEC 25023:2016 solo define UIn-1-S (prototipo A1 · CALISTA).", ProductoFlotaVehicular),
    ];

    public IReadOnlyList<MetricaDefinicion> Metricas { get; } = Construir();

    private static IReadOnlyList<MetricaDefinicion> Construir() =>
    [
        // ───────────── Reconocimiento de la adecuación ─────────────
        new()
        {
            Id = "UAp-1-G", Orden = 1, Subcaracteristica = CodigoSubcaracteristica.AppropriatenessRecognizability,
            Nombre = "Completitud de la descripción", NombreIso = "Description completeness",
            ReferenciaPrototipo = "AppropriatenessRecognizability/AR_M1_Descripiton_ Completeness.html",
            Formula = "X = A/B",
            FuenteFormula = "Prototipo AR_M1; variables confirmadas por la autora (incremento 3) con la adaptación A-01 (funciones en lugar de escenarios de uso; el SRS es el único documento fuente).",
            VersionMetrica = "1",
            Pendientes = ["A-01: textos adaptados de «escenarios de uso» a «funciones» pendientes de validación final por la autora (docs/ADAPTACIONES_METODOLOGICAS.md)."],
            Introduccion = new()
            {
                Titulo = "Indicaciones", TextoAccion = "Entendido",
                Fuente = "AR_M1 · <dialog id=\"guide\"> · adaptado según A-01 (original en docs/TRAZABILIDAD.md)",
                Secciones =
                [
                    new(Objetivo, "Objetivo",
                        "Medir qué proporción de las funciones existentes está descrita en el SRS. Resultado: X = A/B, donde A son las funciones descritas y B las funciones existentes evaluadas.", Vacio),
                    new(QuienEvalua, "Quién evalúa",
                        "Una persona que conozca el sistema y pueda contrastar sus funciones con el SRS.", Vacio),
                    new(Navegacion, "Navegación", null,
                    [
                        "Adjunta el SRS, confirma el tipo de documento e importa la lista de funciones del sistema.",
                        "Confirma qué funciones existen en el sistema.",
                        "Consulta el SRS y comprueba si describe cada función. Registra la sección o página en las observaciones si lo necesitas.",
                        "Consulta el resultado y descarga la ficha.",
                    ]),
                ],
                Formula = new("X = A/B",
                [
                    new("A", "funciones descritas suficientemente en el SRS."),
                    new("B", "funciones existentes dentro del alcance evaluado."),
                ]),
            },
        },
        new()
        {
            Id = "UAp-2-S", Orden = 2, Subcaracteristica = CodigoSubcaracteristica.AppropriatenessRecognizability,
            Nombre = "Cobertura de demostraciones", NombreIso = "Demonstration coverage",
            ReferenciaPrototipo = "AppropriatenessRecognizability/UAp-2-S_Demonstration_Coverage_SIGES (2).html",
            Formula = "X = A / B", FuenteFormula = "Prototipo UAp-2-S (tally(): A = tareas con demostración; B = A + tareas que deberían tenerla; «No necesita demostración» sale de B; B = 0 → no calculable)",
            VersionMetrica = "1",
            Pendientes =
            [
                "Tareas del SRS de referencia (versión 0.1, borrador) y priorización precargadas en el prototipo; se conservan sin cambios en datos-demostracion/UAp-2-S.",
            ],
            Introduccion = new()
            {
                Encabezado = "Reconocimiento de la adecuación · UAp-2-S", Titulo = "Cobertura de demostraciones", TextoAccion = "Comenzar",
                Resumen = "Revisa qué tareas tienen demostraciones de cómo se realizan en SIGES: un ejemplo con pasos y capturas, un video o un recorrido guiado.",
                Fuente = "Prototipo · diálogo «Indicaciones»",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe responder?", "Un usuario que conozca las tareas y pueda consultar los manuales del sistema.", Vacio),
                    new(Pasos, "Antes de comenzar", null,
                    [
                        "Carga las tareas del SRS y pulsa Priorizar tareas.",
                        "Consulta el manual de cada tarea y elige una respuesta.",
                        "Completa las tareas seleccionadas para consultar el resultado.",
                    ]),
                    new(Navegacion, "Navegación", "Usa Anterior y Siguiente para recorrer las tareas. Puedes elegir una desde la lista y modificar tus respuestas.", Vacio),
                ],
                Formula = new("X = A / B",
                [
                    new("A", "tareas con demostración."),
                    new("B", "tareas con demostración más las que deberían tenerla. Las que no necesitan demostración quedan fuera del cálculo."),
                ]),
            },
        },
        new()
        {
            Id = "UAp-3-S", Orden = 3, Subcaracteristica = CodigoSubcaracteristica.AppropriatenessRecognizability,
            Nombre = "Claridad de los puntos de entrada", NombreIso = "Entry point self-descriptiveness",
            ReferenciaPrototipo = "AppropriatenessRecognizability/UAp-3-S_Entry_Point_SIGES.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo UAp-3-S (A = páginas que explican su propósito; B = páginas seleccionadas evaluadas)",
            VersionMetrica = "1",
            Pendientes =
            [
                "Cuatro puntos de entrada de SIGES incorporados en el prototipo (datos-demostracion/UAp-3-S).",
            ],
            Introduccion = new()
            {
                Encabezado = "Reconocimiento de la adecuación · UAp-3-S", Titulo = "Claridad de los puntos de entrada", TextoAccion = "Comenzar",
                Resumen = "Revisa si las páginas de entrada explican para qué sirve el sitio o sistema.",
                Fuente = "Prototipo · diálogo «Indicaciones»",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe responder?", "Una persona que pueda consultar las páginas de SIGES.", Vacio),
                    new(Pasos, "Antes de comenzar", null,
                    [
                        "Confirma las páginas y abre cada enlace.",
                        "Responde Sí o No.",
                        "Si respondes Sí, puedes pegar una captura y añadir una observación.",
                    ]),
                    new(Navegacion, "Navegación", "Usa Anterior y Siguiente. Las páginas se abren en otra pestaña; vuelve aquí para responder.", Vacio),
                ],
                Formula = new("X = A / B",
                [
                    new("A", "páginas que explican su propósito."),
                    new("B", "total de páginas evaluadas."),
                ]),
            },
        },

        // ───────────── Capacidad de aprendizaje ─────────────
        new()
        {
            Id = "ULe-1-G", Orden = 1, Subcaracteristica = CodigoSubcaracteristica.Learnability,
            Nombre = "Completitud de la documentación de usuario", NombreIso = "User guidance completeness",
            ReferenciaPrototipo = "Learnability/L_M1_User_Guidance_Completeness (2).html",
            Formula = "X = A/B",
            FuenteFormula = "Confirmada por la autora (incremento 3) según ISO/IEC 25023:2016; el prototipo L_M1 calcula documentadas / implementadas.",
            VersionMetrica = "1",
            Pendientes = ["Inventario definitivo de funciones de SIGES – Flota Vehicular pendiente de la autora (hoy: extracción simulada con datos sintéticos)."],
            Introduccion = new()
            {
                Titulo = "Indicaciones", TextoAccion = "Entendido",
                Fuente = "L_M1 · <dialog id=\"guide\">",
                Secciones =
                [
                    new(Objetivo, "Objetivo",
                        "Medir qué proporción de las funciones que requieren documentación está explicada con suficiente detalle para usarlas.", Vacio),
                    new(QuienEvalua, "Quién evalúa",
                        "Una persona que conozca el sistema y pueda consultar su documentación de usuario.", Vacio),
                    new(Navegacion, "Navegación", null,
                    [
                        "Adjunta la documentación de usuario e importa la lista de funciones del sistema.",
                        "Confirma qué funciones están implementadas.",
                        "Consulta la documentación y revisa cada función. Anota observaciones si lo necesitas.",
                        "Consulta el resultado y descarga la ficha.",
                    ]),
                ],
                Formula = new("X = A/B",
                [
                    new("A", "funciones descritas suficientemente en la documentación de usuario y/o mecanismos de ayuda."),
                    new("B", "funciones implementadas que requieren ser documentadas."),
                ]),
            },
        },
        new()
        {
            Id = "ULe-2-S", Orden = 2, Subcaracteristica = CodigoSubcaracteristica.Learnability,
            Nombre = "Valores predeterminados de campos de entrada", NombreIso = "Entry fields defaults",
            ReferenciaPrototipo = "Learnability/L_M2_Entry_Fields_Defaults.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo L_M2 (pantalla de resultado)",
            VersionMetrica = "1",
            Pendientes =
            [
                "El ID ULe-2-S no aparece literalmente en el prototipo; se asigna según la especificación y la ISO.",
                "T-01 / A-04: «Detectar etiquetas» usa una detección SIMULADA (sin OCR por CDN ni LLM) hasta autorización; «Importar de IA» es un pegado manual.",
            ],
            Introduccion = new()
            {
                Titulo = "Valores predeterminados de campos de entrada", TextoAccion = "Empezar en el inventario →",
                Fuente = "L_M2 · función intro()",
                Secciones =
                [
                    new(Objetivo, "Objetivo", "Comprobar qué campos se completan con un valor predeterminado.", Vacio),
                    new(QuienEvalua, "¿Quién evalúa?",
                        "Una persona que conoce las operaciones y las reglas de negocio del sistema.", Vacio),
                    new(Navegacion, "Navegación",
                        "Confirma los campos y verifica el llenado. Usa el menú lateral para volver a un paso.", Vacio),
                ],
            },
        },
        new()
        {
            Id = "ULe-3-S", Orden = 3, Subcaracteristica = CodigoSubcaracteristica.Learnability,
            Nombre = "Comprensibilidad de los mensajes de error", NombreIso = "Error messages understandability",
            ReferenciaPrototipo = "Learnability/ULe-3-S_Error_Messages_Understandability.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo ULe-3-S (qualifies(): A = explica la causa y orienta la solución o justifica que no es posible; B = mensajes evaluados)",
            VersionMetrica = "1",
            Pendientes =
            [
                "Extracción (Semgrep) y clasificación (LLM) precalculadas en el prototipo: KEM solo las consulta (simulación, sin llamadas a LLM).",
            ],
            Introduccion = new()
            {
                Encabezado = "Capacidad de aprendizaje · ULe-3-S", Titulo = "Comprensibilidad de los mensajes de error", TextoAccion = "Comenzar",
                Resumen = "Evalúa si los mensajes de error explican por qué ocurrió el problema y cómo resolverlo.",
                Fuente = "Prototipo · diálogo «Indicaciones»",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe responder?", "Un usuario que conozca el sistema y realice las tareas evaluadas.", Vacio),
                    new(Pasos, "Antes de comenzar", null,
                    [
                        "Consulta los mensajes detectados y pulsa Priorizar mensajes.",
                        "Lee cada mensaje y responde las dos preguntas. Si no es posible sugerir una solución, justifica tu respuesta.",
                        "Completa los mensajes seleccionados para consultar el resultado.",
                    ]),
                    new(Navegacion, "Navegación", "Usa Anterior y Siguiente para recorrer los mensajes. Puedes elegir uno directamente desde la lista y modificar tus respuestas.", Vacio),
                ],
                Formula = new("X = A / B",
                [
                    new("A", "explican la causa y ofrecen solución (o justifican que no es posible)."),
                    new("B", "todos los mensajes evaluados."),
                ]),
            },
        },
        new()
        {
            Id = "ULe-4-S", Orden = 4, Subcaracteristica = CodigoSubcaracteristica.Learnability,
            Nombre = "Interfaz autoexplicativa", NombreIso = "Self-explanatory user interface",
            ReferenciaPrototipo = "Learnability/L_M4_Self_Explanatory_UI.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo L_M4 (pantalla de resultado)",
            VersionMetrica = "1",
            Pendientes = ["T-05: el resultado se muestra como proporción decimal con toFixed(2), igual que el prototipo (no porcentaje)."],
            Introduccion = new()
            {
                Encabezado = "Antes de comenzar", Titulo = "Una primera experiencia con el sistema", TextoAccion = "Entendido",
                Fuente = "L_M4 · función intro()",
                Secciones =
                [
                    new(QuienEvalua, "Quién participa",
                        "Una persona que usa el sistema por primera vez, sin capacitación previa. El evaluador observa y registra los resultados.", Vacio),
                    new(Pasos, "Cómo realizar la tarea",
                        "Muestra la vista del participante. Deja que lo intente en el sistema y registra cada paso. Si necesita ayuda, muestra únicamente el paso donde se detuvo.", Vacio),
                    new(Criterio, "Cuándo cuenta como comprendido",
                        "Cuando completa correctamente el paso sin instrucciones, capturas de ayuda ni asistencia del evaluador. No abrir ayuda, por sí solo, no demuestra comprensión.", Vacio),
                ],
            },
        },

        // ───────────── Operabilidad ─────────────
        new()
        {
            Id = "UOp-1-G", Orden = 1, Subcaracteristica = CodigoSubcaracteristica.Operability,
            Nombre = "Consistencia operativa", NombreIso = "Operational consistency",
            ReferenciaPrototipo = "Operability/UOp-1-G_Operational_Consistency.html",
            Formula = "X = 1 − A / B", FuenteFormula = "Prototipo UOp-1-G (tally(): A = tareas con diferencias, cada una una sola vez; B = tareas agrupadas comparadas)",
            VersionMetrica = "1",
            Pendientes =
            [
                "Tareas, pasos y capturas del manual de SIGES Flota incorporados en el prototipo (datos-demostracion/UOp-1-G); evidencia documental, no ejecución actual del sistema.",
            ],
            Introduccion = new()
            {
                Encabezado = "Operabilidad · UOp-1-G", Titulo = "Consistencia operativa", TextoAccion = "Comenzar",
                Resumen = "Compara si las tareas similares mantienen la misma apariencia y forma de realizarse.",
                Fuente = "Prototipo · diálogo «Indicaciones»",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe responder?", "Una persona que conozca las tareas de SIGES Flota.", Vacio),
                    new(Pasos, "Antes de comenzar", null,
                    [
                        "Agrupa las tareas similares. Cada grupo necesita al menos dos.",
                        "Revisa sus pasos y abre las capturas si las necesitas.",
                        "Responde por grupo y señala las tareas que presentan diferencias.",
                    ]),
                    new(Navegacion, "Navegación", "Usa Grupo anterior y Siguiente grupo. Comprueba las acciones en SIGES si las capturas no bastan.", Vacio),
                ],
                Formula = new("X = 1 − A / B",
                [
                    new("A", "tareas inconsistentes."),
                    new("B", "tareas comparadas. Una tarea se cuenta una sola vez, aunque tenga varias diferencias."),
                ]),
            },
        },
        new()
        {
            Id = "UOp-2-G", Orden = 2, Subcaracteristica = CodigoSubcaracteristica.Operability,
            Nombre = "Claridad de los mensajes", NombreIso = "Message clarity",
            ReferenciaPrototipo = "Operability/M2_Message_Clarity.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo M2 (qualifies(): A = respuesta favorable en cada función aplicable del mensaje; B = mensajes priorizados evaluados)",
            VersionMetrica = "1",
            Pendientes =
            [
                "Extracción (Semgrep) y clasificación (LLM) precalculadas en el prototipo: KEM solo las consulta (simulación, sin llamadas a LLM).",
            ],
            Introduccion = new()
            {
                Encabezado = "Operabilidad · UOp-2-G", Titulo = "Claridad de los mensajes", TextoAccion = "Comenzar",
                Resumen = "Evalúa si los mensajes comunican correctamente lo que ocurrió o indican qué debes hacer.",
                Fuente = "Prototipo · diálogo «Indicaciones»",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe responder?", "Un usuario que conozca el sistema y realice las tareas evaluadas.", Vacio),
                    new(Pasos, "Antes de comenzar", null,
                    [
                        "Consulta los mensajes detectados y pulsa Priorizar mensajes.",
                        "Lee la situación y el mensaje. Responde la pregunta sobre el resultado, las instrucciones o ambas, según corresponda.",
                        "Completa los mensajes seleccionados para consultar el resultado.",
                    ]),
                    new(Navegacion, "Navegación", "Usa Anterior y Siguiente para recorrer los mensajes. Puedes elegir uno directamente desde la lista y modificar tus respuestas.", Vacio),
                ],
                Formula = new("X = A / B",
                [
                    new("A", "comunican correctamente el resultado o las instrucciones que corresponden."),
                    new("B", "todos los mensajes priorizados evaluados."),
                ]),
            },
        },
        new()
        {
            Id = "UOp-3-S", Orden = 3, Subcaracteristica = CodigoSubcaracteristica.Operability,
            Nombre = "Personalización funcional", NombreIso = "Functional customizability",
            ReferenciaPrototipo = "Operability/UOp-3-S_Functional_Customizability.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo UOp-3-S (tally(): A = funciones que se pueden personalizar; B = A + funciones que deberían poder personalizarse; «No necesita personalización» sale de B; B = 0 → no calculable)",
            VersionMetrica = "1",
            Pendientes =
            [
                "Inventario propuesto del código (análisis precalculado en el prototipo): KEM solo lo consulta; la propuesta no cuenta en A/B hasta que el evaluador responde.",
                "Las funciones se prueban en el ambiente QA de SIGES – Flota Vehicular con el usuario ADMIN-TI; KEM no accede al ambiente ni guarda credenciales.",
            ],
            Introduccion = new()
            {
                Encabezado = "Operabilidad · UOp-3-S", Titulo = "Personalización funcional", TextoAccion = "Comenzar",
                Resumen = "Comprueba las funciones que el análisis del código propone como personalizables.",
                Fuente = "Prototipo · diálogo «Indicaciones»",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe responder?", "Un administrador TI que conozca SIGES Flota Vehicular. El código restringe la edición de parámetros al rol AdminTI.", Vacio),
                    new(Pasos, "Antes de comenzar", null,
                    [
                        "Ingresa a SIGES Flota con el usuario ADMIN-TI y vuelve al prototipo.",
                        "Revisa las funciones propuestas. Puedes añadir alguna que falte.",
                        "Abre la configuración en SIGES Flota y comprueba sus opciones.",
                        "Indica si se pueden personalizar, si sería útil hacerlo o si no lo necesitan.",
                    ]),
                    new(Criterio, "Personalización", "Personalizar permite configurar una regla o procedimiento. La propuesta del código no cuenta en A/B hasta que respondas. Los parámetros pueden afectar a toda la organización, no solo a tu usuario.", Vacio),
                    new(Navegacion, "Navegación", "Pulsa Probar en SIGES, interactúa con la función y vuelve para responder. Usa Anterior y Siguiente para avanzar.", Vacio),
                ],
                Formula = new("X = A / B",
                [
                    new("A", "funciones que se pueden personalizar."),
                    new("B", "funciones personalizables más las que sería útil personalizar. Las que no necesitan personalización quedan fuera del cálculo."),
                ]),
            },
        },
        new()
        {
            Id = "UOp-4-S", Orden = 4, Subcaracteristica = CodigoSubcaracteristica.Operability,
            Nombre = "Personalización de la interfaz de usuario", NombreIso = "User interface customizability",
            ReferenciaPrototipo = "Operability/M4_User_Interface_Customizability.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo M4 (counts() y pantalla de resultado; A: «Es personalizable», B: A + «debería serlo»)",
            VersionMetrica = "1",
            Pendientes = ["M-02: el prototipo mide por pantalla (unidad de evaluación); la ISO por elemento de interfaz. Se conserva la unidad del prototipo (A-05)."],
            Introduccion = new()
            {
                Encabezado = "Operabilidad · UOp-4-S", Titulo = "Personalización de la interfaz de usuario", TextoAccion = "Aceptar",
                Resumen = "Evalúa qué proporción de las pantallas que se beneficiarían de una personalización permite realizarla.",
                Fuente = "M4 · función showMetricIntro()",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe realizar la evaluación?",
                        "Un usuario avanzado que conozca el sistema y sus opciones de configuración.", Vacio),
                    new(Pasos, "Antes de comenzar", null,
                    [
                        "Revisa las capturas del inventario definido para los módulos y submódulos del alcance.",
                        "Indica si cada pantalla es personalizable, si debería serlo o si no requiere personalización.",
                        "Avanza con las flechas. Puedes volver y modificar tus respuestas antes de consultar el resultado.",
                    ]),
                ],
            },
        },
        new()
        {
            Id = "UOp-5-S", Orden = 5, Subcaracteristica = CodigoSubcaracteristica.Operability,
            Nombre = "Monitoreo de estados", NombreIso = "Monitoring capability",
            ReferenciaPrototipo = "Operability/M5_State_Monitoring.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo M5 (stats() y pantalla de resultado; A: funciones Sí; B: funciones registradas)",
            VersionMetrica = "1",
            Pendientes = ["T-03: el generador PDF propio del prototipo se portó a C# sin bibliotecas (mismo algoritmo y contenido)."],
            Introduccion = new()
            {
                Encabezado = "Operabilidad · UOp-5-S", Titulo = "Monitoreo de estados", TextoAccion = "Comenzar",
                Resumen = "Evalúa si las funciones que necesitan seguimiento permiten conocer su estado.",
                Fuente = "M5 · función intro()",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe evaluar?",
                        "Usuarios líderes, usuarios clave o usuarios con mayor conocimiento de las actividades y procesos del trabajo.", Vacio),
                    new(Pasos, "Pasos", null,
                    [
                        "Registrar las funciones y los estados o el avance que necesitan monitoreo.",
                        "Verificar cada función y marcar Sí o No.",
                        "Consultar el resultado y descargar la ficha.",
                    ]),
                    new(Navegacion, "Navegación",
                        "Anterior, Siguiente y el menú lateral permiten cambiar de paso. Los registros y respuestas se pueden editar.", Vacio),
                ],
            },
        },
        new()
        {
            Id = "UOp-6-S", Orden = 6, Subcaracteristica = CodigoSubcaracteristica.Operability,
            Nombre = "Capacidad de deshacer", NombreIso = "Undo capability",
            ReferenciaPrototipo = "Operability/M6_Undo_Capability.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo M6 (stats(): A tareas con deshacer o confirmación; B = A + tareas sin ninguna opción que deberían tenerla; B = 0 → No aplica)",
            VersionMetrica = "1",
            Introduccion = new()
            {
                Encabezado = "UOp-6-S · Operabilidad", Titulo = "Capacidad de deshacer", TextoAccion = "Comenzar evaluación",
                Fuente = "M6 · función intro()",
                NotaFinal = "Puede volver a la evaluación sin perder sus respuestas. Nueva evaluación borra las respuestas y conserva las tareas disponibles.",
                Secciones =
                [
                    new(Objetivo, "Objetivo",
                        "Identificar qué tareas permiten deshacer una acción o piden confirmación antes de ejecutarla.", Vacio),
                    new(QuienEvalua, "Quién debe evaluar",
                        "Un usuario que conozca las tareas del módulo y las consecuencias de realizarlas por error. Revise el sistema antes de responder.", Vacio),
                    new(Pasos, "Cómo realizar la evaluación", null,
                    [
                        "Revise las tareas disponibles. Pulse «Ver tarea» para consultar su captura y sus pasos.",
                        "Marque Sí o No: ¿permite deshacer?, ¿pide confirmación antes de ejecutar?",
                        "Si ambas respuestas son No, indique si la tarea debería tener alguna de esas opciones.",
                        "Continúe a Resultados para consultar el resultado y descargar la ficha.",
                    ]),
                ],
            },
        },
        new()
        {
            Id = "UOp-7-S", Orden = 7, Subcaracteristica = CodigoSubcaracteristica.Operability,
            Nombre = "Categorización comprensible", NombreIso = "Understandable categorization of information",
            ReferenciaPrototipo = "Operability/M7_Understandable_Categorization.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo M7 (A: estructuras familiares y convenientes; B: total de estructuras)",
            VersionMetrica = "1",
            Pendientes = ["El alcance ilustrativo del prototipo M7 usa el sistema «SIGES – Comercial» (distinto de «SIGES – Flota Vehicular»); pendiente el alcance real de la autora."],
            Introduccion = new()
            {
                Encabezado = "Operabilidad · UOp-7-S", Titulo = "Categorización comprensible", TextoAccion = "Comenzar",
                Resumen = "Evalúa si las secciones, subsecciones y pestañas te resultan familiares y convenientes para tus tareas.",
                Fuente = "M7 · función intro()",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe responder?",
                        "Un usuario que conozca las pantallas y realice las tareas evaluadas.", Vacio),
                    new(Pasos, "Antes de comenzar", null,
                    [
                        "Revisa las estructuras de las pantallas priorizadas.",
                        "Observa la captura y responde las dos preguntas con Sí o No.",
                        "Responde todas las estructuras para consultar el resultado.",
                    ]),
                    new(Navegacion, "Navegación",
                        "Usa Anterior y Siguiente para recorrer las estructuras. Los números permiten ir directamente a una. Puedes regresar desde el menú lateral y modificar tus respuestas.", Vacio),
                ],
                Formula = new("X = A / B",
                [
                    new("A", "ambas respuestas en Sí"),
                    new("B", "todas las estructuras"),
                ]),
            },
        },
        new()
        {
            Id = "UOp-8-S", Orden = 8, Subcaracteristica = CodigoSubcaracteristica.Operability,
            Nombre = "Consistencia de la apariencia", NombreIso = "Appearance consistency",
            ReferenciaPrototipo = "Operability/M8_Appearance_Consistency.html",
            Formula = "X = 1 − A/B", FuenteFormula = "Prototipo M8 (counts(): A pantallas agrupadas discordantes; B pantallas agrupadas); Especificación §12",
            VersionMetrica = "1",
            Pendientes =
            [
                "M-01: se mantiene provisionalmente en Operabilidad, sin duplicarla en Estética de la interfaz de usuario.",
                "M-06: datos de prueba con erratas e identificador de grupo duplicado; los grupos, marcas y notas residuales del prototipo no se cargan.",
            ],
            Introduccion = new()
            {
                Encabezado = "Operabilidad · UOp-8-S", Titulo = "Consistencia de la apariencia", TextoAccion = "Comenzar evaluación",
                Resumen = "Evalúa si las interfaces con elementos similares mantienen una apariencia consistente.",
                Fuente = "M8 · función intro()",
                Secciones =
                [
                    new(Objetivo, "Objetivo",
                        "Identificar las pantallas que presentan una apariencia discordante dentro de grupos con elementos similares.", Vacio),
                    new(QuienEvalua, "¿Quién evalúa?",
                        "Usuarios familiarizados con las tareas que se realizan en el sistema.", Vacio),
                    new(Pasos, "Pasos de evaluación", null,
                    [
                        "Agrupe las pantallas heredadas del alcance según los elementos que deberían parecerse.",
                        "Compare cada grupo y marque las pantallas discordantes.",
                        "Confirme todos los grupos y consulte el resultado.",
                    ]),
                    new(Navegacion, "Navegación",
                        "Use el menú lateral para volver a cada paso. Reordene y amplíe las capturas; las flechas del carrusel permiten recorrer el grupo. El avance se conserva y puede descargarse para continuar después.", Vacio),
                ],
                Formula = new("X = 1 − A/B",
                [
                    new("A", "interfaces con elementos similares y apariencia diferente."),
                    new("B", "interfaces con elementos similares."),
                ]),
            },
        },
        new()
        {
            Id = "UOp-9-S", Orden = 9, Subcaracteristica = CodigoSubcaracteristica.Operability,
            Nombre = "Soporte de dispositivos de entrada", NombreIso = "Input device support",
            ReferenciaPrototipo = "Operability/M9_Input device.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo M9 (stats(): A = funciones revisadas con ≥ 1 forma soportada y ninguna faltante; B = funciones del alcance)",
            VersionMetrica = "1",
            Pendientes =
            [
                "El prototipo se identifica como «Métrica 9»; el ID UOp-9-S proviene de la especificación y la ISO.",
                "M-03: la regla A excluye funciones con soporte parcial.",
            ],
            Introduccion = new()
            {
                Encabezado = "Operabilidad · Métrica 9", Titulo = "Soporte de dispositivos de entrada", Subtitulo = "Input device support",
                TextoAccion = "Comenzar",
                Fuente = "M9 · función intro()",
                Secciones =
                [
                    new(Objetivo, "Objetivo",
                        "Evaluar si cada función puede iniciarse con todas las formas de entrada apropiadas.", Vacio),
                    new(QuienEvalua, "Quién debe evaluar", "Un usuario que conozca las funciones del módulo.", Vacio),
                    new(Pasos, "1. Selecciona un módulo",
                        "Se mostrarán las funciones priorizadas en el alcance. Puedes agregar, editar o eliminar funciones.", Vacio),
                    new(Pasos, "2. Marca las formas de entrada",
                        "En “Actualmente soporta”, marca con qué puedes iniciar la función. En “No soporta, pero debería soportar”, marca las formas de entrada que faltan y que consideras necesarias. Deja sin marcar las que no correspondan.", Vacio),
                    new(Pasos, "3. Confirma cada revisión",
                        "Marca “Revisada” al completar cada fila. Repite la revisión en los demás módulos y pulsa “Continuar” para ver A, B y el resultado.", Vacio),
                ],
            },
        },

        // ───────────── Estética de la interfaz de usuario (Aesthetics) ─────────────
        new()
        {
            Id = "UIn-1-S", Orden = 1, Subcaracteristica = CodigoSubcaracteristica.Aesthetics,
            Nombre = "Estética de la interfaz", NombreIso = "Appearance aesthetics of user interfaces",
            ReferenciaPrototipo = "Aesthetics/A1_Estetica_CALISTA_Flota.html",
            Formula = "X = A / B", FuenteFormula = "Prototipo A1 CALISTA (tally(): A = pantallas con puntaje ≥ umbral del rigor, sin redondear; B = pantallas seleccionadas con puntaje válido)",
            VersionMetrica = "1",
            Pendientes =
            [
                "El prototipo no muestra un ID de métrica; se asigna UIn-1-S (única medida de ISO/IEC 25023:2016 para esta subcaracterística).",
                "P-I7-01: umbral por defecto del prototipo independiente (rigor B · 5); no normativo. La procedencia indica que falta acordar los umbrales de rigor.",
                "Puntajes CALISTA precalculados (inferencia local registrada en la procedencia); «Consultar resultados CALISTA» no ejecuta el modelo.",
            ],
            Introduccion = new()
            {
                Encabezado = "Estética de la interfaz · CALISTA", Titulo = "Estética de la interfaz", TextoAccion = "Comenzar",
                Resumen = "Consulta qué pantallas alcanzan el puntaje mínimo establecido.",
                Fuente = "Prototipo · diálogo «Indicaciones»",
                Secciones =
                [
                    new(QuienEvalua, "¿Quién debe responder?", "Una persona que conozca las pantallas de SIGES.", Vacio),
                    new(Pasos, "Antes de comenzar", null,
                    [
                        "Selecciona las pantallas.",
                        "Confirma las pantallas seleccionadas.",
                        "Consulta CALISTA y revisa el resultado.",
                    ]),
                    new(Navegacion, "Navegación", "Usa Anterior y Siguiente para recorrer las capturas. Pulsa una imagen para ampliarla.", Vacio),
                ],
                Formula = new("X = A / B",
                [
                    new("A", "pantallas que cumplen el puntaje mínimo."),
                    new("B", "pantallas evaluadas."),
                ]),
            },
        },
    ];

    private static MetricaDefinicion SinPrototipo(string id, int orden, CodigoSubcaracteristica sub, string nombreIso, string? nombre = null) => new()
    {
        Id = id,
        Orden = orden,
        Subcaracteristica = sub,
        Nombre = nombre ?? nombreIso,
        NombreIso = nombreIso,
        ReferenciaPrototipo = null,
        Formula = null,
        FuenteFormula = "ISO/IEC 25023:2016 (ID y nombre). Sin prototipo: fórmula y textos pendientes.",
        Introduccion = null,
        Pendientes = ["M-05: sin prototipo recibido; pendiente de prototipo o decisión metodológica."],
    };
}
