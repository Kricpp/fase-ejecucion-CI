using KEM.Dominio.Catalogo;

namespace KEM.Dominio.Integracion;

/// <summary>
/// Dónde se ejecuta cada medida de «Capacidad de interacción» recibida de la fase previa (incremento 9).
/// El núcleo KEM ejecuta las cuatro subcaracterísticas de su catálogo; Accesibilidad y Protección contra errores
/// se ejecutan en sus módulos integrados (KEM_Ejecucion/modulos).
/// </summary>
public enum DestinoMedida
{
    Kem,
    ModuloAccesibilidad,
    ModuloProteccionErrores,
    /// <summary>ID con formato ISO/IEC 25023 de Usabilidad desconocido para KEM y los módulos: se informa y se ignora.</summary>
    Desconocido
}

/// <summary>
/// Clasificación de las medidas por el prefijo de su ID ISO/IEC 25023:2016 (UAp, ULe, UOp, UIn, UEp, UAc).
/// Es el mismo identificador que usan la fase previa (Framework) y KEM, así no se duplica un contrato propio.
/// </summary>
public static class ClasificadorMedidas
{
    public static readonly IReadOnlyList<string> MetricasAccesibilidad = ["UAc-1-G", "UAc-2-S"];
    public static readonly IReadOnlyList<string> MetricasProteccionErrores = ["UEp-1-G", "UEp-2-S", "UEp-3-S"];

    /// <summary>Prefijo de subcaracterística ISO (p. ej. «UAp») de un ID de medida; null si el formato no es válido.</summary>
    public static string? Prefijo(string? metricaId)
    {
        if (string.IsNullOrWhiteSpace(metricaId)) return null;
        var id = metricaId.Trim();
        var guion = id.IndexOf('-');
        return guion == 3 ? id[..3] : null;
    }

    /// <summary>Código KEM de la subcaracterística para los prefijos del núcleo; null para los módulos y desconocidos.</summary>
    public static CodigoSubcaracteristica? SubcaracteristicaKem(string prefijo) => prefijo switch
    {
        "UAp" => CodigoSubcaracteristica.AppropriatenessRecognizability,
        "ULe" => CodigoSubcaracteristica.Learnability,
        "UOp" => CodigoSubcaracteristica.Operability,
        "UIn" => CodigoSubcaracteristica.Aesthetics,
        _ => null
    };

    public static string NombreSubcaracteristica(string prefijo) => prefijo switch
    {
        "UAp" => "Reconocimiento de la adecuación",
        "ULe" => "Capacidad de aprendizaje",
        "UOp" => "Operabilidad",
        "UEp" => "Protección contra errores de usuario",
        "UIn" => "Estética de la interfaz de usuario",
        "UAc" => "Accesibilidad",
        _ => prefijo
    };

    /// <param name="existeEnCatalogoKem">Si el ID existe en el catálogo del núcleo KEM.</param>
    public static DestinoMedida Destino(string metricaId, bool existeEnCatalogoKem)
    {
        if (existeEnCatalogoKem) return DestinoMedida.Kem;
        if (MetricasAccesibilidad.Contains(metricaId, StringComparer.Ordinal)) return DestinoMedida.ModuloAccesibilidad;
        if (MetricasProteccionErrores.Contains(metricaId, StringComparer.Ordinal)) return DestinoMedida.ModuloProteccionErrores;
        return DestinoMedida.Desconocido;
    }
}

/// <summary>
/// Vínculo entre una evaluación de la fase previa (sistema de origen + su ID) y la ejecución KEM que la ejecuta,
/// con las evaluaciones creadas en los módulos integrados. Una evaluación externa tiene una sola ejecución.
/// </summary>
public sealed class VinculoIntegracion
{
    public const int LongitudMaximaSistema = 60;
    public const int LongitudMaximaIdExterno = 100;
    public const int LongitudMaximaUrlRetorno = 500;

    private readonly List<string> _metricasSolicitadas;

    public string SistemaOrigen { get; }
    public string EvaluacionExternaId { get; }
    public Guid EjecucionId { get; }
    /// <summary>Medidas pedidas por la fase previa (todas, incluidas las de módulos), en el orden recibido.</summary>
    public IReadOnlyList<string> MetricasSolicitadas => _metricasSolicitadas;
    /// <summary>ID de la evaluación en el módulo Accesibilidad (Guid como texto); null si no se pidió o aún no se creó.</summary>
    public string? EvaluacionAccesibilidadId { get; private set; }
    /// <summary>ID de la evaluación en el módulo Protección contra errores; null si no se pidió o aún no se creó.</summary>
    public string? EvaluacionProteccionErroresId { get; private set; }
    /// <summary>Dirección de la fase previa a la que vuelve el evaluador desde KEM (absoluta, http/https); null si no se envió.</summary>
    public string? UrlRetorno { get; private set; }
    public DateTimeOffset CreadoEn { get; }
    public DateTimeOffset ActualizadoEn { get; private set; }

    public VinculoIntegracion(string sistemaOrigen, string evaluacionExternaId, Guid ejecucionId,
        IEnumerable<string> metricasSolicitadas, DateTimeOffset creadoEn,
        string? evaluacionAccesibilidadId = null, string? evaluacionProteccionErroresId = null, DateTimeOffset? actualizadoEn = null,
        string? urlRetorno = null)
    {
        SistemaOrigen = NormalizarSistema(sistemaOrigen);
        EvaluacionExternaId = NormalizarIdExterno(evaluacionExternaId);
        if (ejecucionId == Guid.Empty) throw new ErrorDominio("El identificador de la ejecución no es válido.");
        EjecucionId = ejecucionId;
        _metricasSolicitadas = (metricasSolicitadas ?? []).ToList();
        EvaluacionAccesibilidadId = evaluacionAccesibilidadId;
        EvaluacionProteccionErroresId = evaluacionProteccionErroresId;
        UrlRetorno = NormalizarUrlRetorno(urlRetorno);
        CreadoEn = creadoEn;
        ActualizadoEn = actualizadoEn ?? creadoEn;
    }

    public static string NormalizarSistema(string? sistema)
    {
        var s = sistema?.Trim();
        if (string.IsNullOrWhiteSpace(s)) throw new ErrorDominio("Indica el sistema de origen (p. ej. «Framework»).");
        if (s.Length > LongitudMaximaSistema) throw new ErrorDominio($"El sistema de origen no puede superar {LongitudMaximaSistema} caracteres.");
        return s;
    }

    public static string NormalizarIdExterno(string? id)
    {
        var s = id?.Trim();
        if (string.IsNullOrWhiteSpace(s)) throw new ErrorDominio("Indica el identificador de la evaluación en el sistema de origen.");
        if (s.Length > LongitudMaximaIdExterno) throw new ErrorDominio($"El identificador externo no puede superar {LongitudMaximaIdExterno} caracteres.");
        return s;
    }

    /// <summary>Valida la URL de retorno: absoluta, http o https, sin credenciales y de longitud acotada. Null/vacía = sin retorno.</summary>
    public static string? NormalizarUrlRetorno(string? url)
    {
        var s = url?.Trim();
        if (string.IsNullOrEmpty(s)) return null;
        if (s.Length > LongitudMaximaUrlRetorno)
            throw new ErrorDominio($"La URL de retorno no puede superar {LongitudMaximaUrlRetorno} caracteres.");
        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo))
            throw new ErrorDominio("La URL de retorno debe ser una dirección absoluta http o https, sin usuario ni contraseña.");
        return uri.AbsoluteUri;
    }

    /// <summary>Como <see cref="NormalizarUrlRetorno"/>, pero devuelve null si la URL no es válida (valores de configuración).</summary>
    public static string? NormalizarUrlRetornoSegura(string? url)
    {
        try { return NormalizarUrlRetorno(url); }
        catch (ErrorDominio) { return null; }
    }

    /// <summary>Solo se reemplaza si el pedido trae una URL; un pedido sin URL conserva la anterior.</summary>
    public void RegistrarUrlRetorno(string? url, DateTimeOffset ahora)
    {
        var normalizada = NormalizarUrlRetorno(url);
        if (normalizada is null || normalizada == UrlRetorno) return;
        UrlRetorno = normalizada;
        ActualizadoEn = ahora;
    }

    public void ActualizarMetricas(IEnumerable<string> metricas, DateTimeOffset ahora)
    {
        _metricasSolicitadas.Clear();
        _metricasSolicitadas.AddRange(metricas);
        ActualizadoEn = ahora;
    }

    public void RegistrarEvaluacionAccesibilidad(string id, DateTimeOffset ahora)
    {
        EvaluacionAccesibilidadId = id;
        ActualizadoEn = ahora;
    }

    public void RegistrarEvaluacionProteccionErrores(string id, DateTimeOffset ahora)
    {
        EvaluacionProteccionErroresId = id;
        ActualizadoEn = ahora;
    }

    public bool SolicitaAccesibilidad => _metricasSolicitadas.Any(m => ClasificadorMedidas.MetricasAccesibilidad.Contains(m, StringComparer.Ordinal));
    public bool SolicitaProteccionErrores => _metricasSolicitadas.Any(m => ClasificadorMedidas.MetricasProteccionErrores.Contains(m, StringComparer.Ordinal));
}
