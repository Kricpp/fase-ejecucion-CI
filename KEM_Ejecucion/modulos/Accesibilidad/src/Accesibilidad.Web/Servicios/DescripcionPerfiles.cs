namespace Accesibilidad.Web.Servicios;

/// <summary>Texto de ayuda de una tarjeta de perfil en "Crear evaluación".</summary>
public sealed record DescripcionPerfil(string Perfil, string QueEs, string Barreras, string CuandoElegirlo);

/// <summary>
/// Textos de las tarjetas de perfil (solo presentación). El número de criterios no está aquí: lo calcula la API desde
/// el catálogo (GET /catalogo/criterios-por-perfil).
/// </summary>
public static class DescripcionPerfiles
{
    public const string Introduccion =
        "Esta evaluación mide la usabilidad desde la accesibilidad: para cada perfil se revisa qué funciones puede usar " +
        "una persona con esa discapacidad. Elige los perfiles que representen a los usuarios de tu sistema. Si no lo " +
        "sabes, selecciona los cuatro.";

    /// <summary>En el orden de las tarjetas.</summary>
    public static readonly IReadOnlyList<DescripcionPerfil> Todas =
    [
        new("Visual",
            "Personas ciegas o con baja visión que usan lector de pantalla, ampliación o alto contraste.",
            "Textos alternativos, contraste, estructura y nombres accesibles de los controles.",
            "Si el sistema muestra información principalmente visual, gráficos, imágenes o tablas."),
        new("Fisica",
            "Personas que no usan ratón o que operan el sistema con teclado, pulsadores o dispositivos adaptados.",
            "Operación completa con teclado, foco visible, tamaño de los objetivos de clic y tiempos de respuesta.",
            "Si el sistema tiene formularios, menús complejos o acciones con gestos o arrastre."),
        new("AuditivaHabla",
            "Personas sordas o con pérdida auditiva, y personas que no pueden usar audio o voz.",
            "Subtítulos, transcripciones, alternativas en texto a los audios y avisos que dependen solo del sonido.",
            "Si el sistema tiene video, audio, llamadas o notificaciones sonoras."),
        new("Cognitiva",
            "Personas con dislexia, TDAH, discapacidad intelectual o dificultades de memoria y atención.",
            "Instrucciones claras, navegación consistente, mensajes de error comprensibles y procesos sin límites de tiempo injustificados.",
            "Si el sistema tiene procesos largos, formularios extensos o lenguaje técnico."),
    ];
}
