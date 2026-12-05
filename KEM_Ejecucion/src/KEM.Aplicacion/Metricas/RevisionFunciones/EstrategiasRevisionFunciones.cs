using System.Globalization;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Puertos;
using KEM.Dominio.Metricas.RevisionFunciones;

namespace KEM.Aplicacion.Metricas.RevisionFunciones;

/// <summary>Textos de la ficha descargable, copiados de downloadReport() de cada prototipo (ver docs/TRAZABILIDAD.md).</summary>
public sealed record TextosFicha(
    string TituloDocumento,
    string Encabezado,
    string Titulo,
    string? NotaFuente,
    string EtiquetaDocumento,
    string ResumenConFunciones, // {0} = A, {1} = B, {2} = porcentaje
    string SinFunciones,
    string ColumnaFuncion,
    string ColumnaRevision,
    string EtiquetaDocumentada,
    string EtiquetaNoDocumentada,
    string NombreArchivo);

/// <summary>
/// Estrategia de una métrica implementada con el procedimiento de revisión de funciones. Registrarla marca la métrica
/// como «Implementada» (D-07). «No aplicable» se admite solo por la regla documentada del prototipo: B = 0.
/// </summary>
public sealed class EstrategiaRevisionFunciones(
    string metricaId,
    string version,
    ReglasRevisionFunciones reglas,
    RolDocumento rolDocumento,
    ModoInventarioDemostracion modoInventario,
    string justificacionNoAplica,
    TextosFicha ficha) : IEstrategiaMetrica
{
    public string MetricaId { get; } = metricaId;
    public string Version { get; } = version;
    public bool PermiteNoAplicable => true;
    public ReglasRevisionFunciones Reglas { get; } = reglas;
    public RolDocumento RolDocumento { get; } = rolDocumento;
    public ModoInventarioDemostracion ModoInventario { get; } = modoInventario;
    public string JustificacionNoAplica { get; } = justificacionNoAplica;
    public TextosFicha Ficha { get; } = ficha;
}

public static class EstrategiasRevisionFunciones
{
    public const string VersionInicial = "1";

    /// <summary>ULe-1-G · Completitud de la orientación al usuario (L_M1). X = A/B según ISO/IEC 25023:2016.</summary>
    public static EstrategiaRevisionFunciones CompletitudOrientacionUsuario { get; } = new(
        "ULe-1-G", VersionInicial,
        ReglasRevisionFunciones.CompletitudOrientacionUsuario,
        RolDocumento.DocumentacionUsuario,
        ModoInventarioDemostracion.ExtraccionSimuladaDesdeSrs,
        // L_M1 renderResult(): «No hay funciones implementadas para evaluar.» con resultado «No aplica».
        "No hay funciones implementadas para evaluar (B = 0).",
        new TextosFicha(
            "Ficha de completitud de la documentación",
            "KEM · Capacidad de aprendizaje · ULe-1-G",
            "Ficha de completitud de la documentación de usuario",
            null,
            "Documentación de usuario",
            "{0} de {1} funciones documentadas con suficiente detalle · {2}",
            "No hay funciones implementadas para evaluar.",
            "Función",
            "Estado de la documentación",
            "Se encuentra documentada",
            "No se encuentra documentada, pero debería estarlo",
            "KEM_Ficha_Completitud_Documentacion.html"));

    /// <summary>
    /// UAp-1-G · Completitud de la descripción (AR_M1). Adaptación metodológica aprobada (A-01): unidad de evaluación
    /// «funciones» en lugar de «escenarios de uso» y SRS como fuente documental exclusiva. X = A/B.
    /// </summary>
    public static EstrategiaRevisionFunciones CompletitudDescripcion { get; } = new(
        "UAp-1-G", VersionInicial,
        ReglasRevisionFunciones.CompletitudDescripcion,
        RolDocumento.Srs,
        ModoInventarioDemostracion.Precarga,
        // AR_M1 renderResult(): «… El resultado no aplica.»
        "No hay funciones existentes para evaluar (B = 0). El resultado no aplica.",
        new TextosFicha(
            "Ficha de completitud de la descripción",
            "KEM · Reconocimiento de la adecuación · UAp-1-G",
            "Ficha de completitud de la descripción",
            "Fuente documental exclusiva: SRS. X = A/B. A: funciones descritas en el SRS; B: funciones existentes evaluadas.",
            "SRS · Especificación de requisitos de software",
            "{0} de {1} funciones descritas en el SRS · {2}",
            "No hay funciones existentes para evaluar. El resultado no aplica.",
            "Función",
            "Descripción en el SRS",
            "Está descrita en el SRS",
            "No está descrita en el SRS, pero debería estarlo",
            "KEM_Ficha_Completitud_Descripcion.html"));

    public static IReadOnlyList<EstrategiaRevisionFunciones> Todas { get; } = [CompletitudOrientacionUsuario, CompletitudDescripcion];
}

/// <summary>Formato de resultados como en los prototipos: Intl.NumberFormat('es-PE', percent, máx. 2 decimales).</summary>
public static class FormatoResultado
{
    private static readonly CultureInfo Peru = CultureInfo.GetCultureInfo("es-PE");

    public static string Porcentaje(decimal? x) =>
        x is { } v ? Math.Round(v * 100, 2, MidpointRounding.AwayFromZero).ToString("#,##0.##", Peru) + " %" : "No aplica";
}
