using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Configuracion;

/// <summary>
/// Parámetros del cálculo leídos desde appsettings (sección "Metricas").
/// Ninguno de ellos es un peso: D9 prohíbe pesos en las fórmulas.
/// </summary>
public sealed class ConfiguracionMetricas
{
    public const string Seccion = "Metricas";

    /// <summary>Alcances de clasificación implementados. P2: "Global" está por confirmar y no se implementa.</summary>
    public const string AlcancePorPerfil = "PorPerfil";

    /// <summary>
    /// D7: en la clasificación, un par NoAplica cuenta como cumplido. Si se pone en false, un NoAplica
    /// impide que el nivel se considere cumplido (opción conservadora; no usada por la ficha).
    /// No afecta a X21: allí NoAplica nunca entra en C_L(f,d) (D5).
    /// </summary>
    public bool NoAplicaCuentaComoCumpleEnClasificacion { get; set; } = true;

    /// <summary>
    /// P1: meta de X21_d por perfil. Hoy no existe (null). Si se define, el reporte indica si cada
    /// perfil la alcanza; no altera ninguna fórmula ni el rango.
    /// </summary>
    public Dictionary<PerfilDiscapacidad, double>? UmbralAprobadoPorPerfil { get; set; }

    /// <summary>P2: alcance de la clasificación. Solo "PorPerfil" está implementado.</summary>
    public string AlcanceClasificacion { get; set; } = AlcancePorPerfil;

    /// <summary>Decimales con que se redondean las proporciones en el reporte (el cálculo interno no redondea).</summary>
    public int DecimalesReporte { get; set; } = 4;

    /// <summary>Pendientes del modelo (P2–P5) que el equipo ya cerró. P1 se cierra solo al definir el umbral.</summary>
    public List<string> PendientesCerrados { get; set; } = new();
}

/// <summary>Reglas para validar RutaEvidencia (sección "Evidencia" de appsettings).</summary>
public sealed class ConfiguracionEvidencia
{
    public const string Seccion = "Evidencia";

    public int LongitudMaxima { get; set; } = 500;

    /// <summary>
    /// Extensiones aceptadas. Vacía = se usan las predeterminadas (el enlazador de configuración agrega
    /// elementos a una lista ya inicializada, por eso la lista arranca vacía).
    /// </summary>
    public List<string> ExtensionesPermitidas { get; set; } = new();

    public static readonly IReadOnlyList<string> ExtensionesPredeterminadas =
        new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".pdf", ".txt", ".mp4", ".webm" };

    public IReadOnlyList<string> ExtensionesEfectivas =>
        ExtensionesPermitidas.Count > 0 ? ExtensionesPermitidas : ExtensionesPredeterminadas;
}
