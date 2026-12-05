using Accesibilidad.Aplicacion.Configuracion;

namespace Accesibilidad.Aplicacion.Comun;

/// <summary>
/// Valida RutaEvidencia. Se acepta:
///  * una URL absoluta http/https, o
///  * una ruta relativa al repositorio de evidencias, sin "..", sin unidad ni raíz, con extensión permitida.
/// No se verifica que el archivo exista: la carga de archivos no forma parte de esta etapa.
/// </summary>
public sealed class ValidadorEvidencia
{
    private readonly ConfiguracionEvidencia _config;

    public ValidadorEvidencia(ConfiguracionEvidencia config) => _config = config;

    public string? Validar(string ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta)) return "La evidencia no puede ser una cadena vacía; omítala si no la tiene.";
        if (ruta.Length > _config.LongitudMaxima) return $"La evidencia supera {_config.LongitudMaxima} caracteres.";

        if (Uri.TryCreate(ruta, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            return null;

        if (ruta.Contains("://")) return "Solo se aceptan URL http o https.";
        if (ruta.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || ruta.Contains(':') || ruta.Contains('*') || ruta.Contains('?'))
            return "La ruta de evidencia contiene caracteres no permitidos.";
        if (Path.IsPathRooted(ruta) || ruta.StartsWith('/') || ruta.StartsWith('\\'))
            return "La ruta de evidencia debe ser relativa.";
        var segmentos = ruta.Split('/', '\\');
        if (segmentos.Any(s => s == ".."))
            return "La ruta de evidencia no puede contener '..'.";
        if (segmentos.Any(string.IsNullOrWhiteSpace))
            return "La ruta de evidencia tiene segmentos vacíos.";

        var extension = Path.GetExtension(ruta).ToLowerInvariant();
        if (!_config.ExtensionesEfectivas.Contains(extension, StringComparer.OrdinalIgnoreCase))
            return $"Extensión '{extension}' no permitida. Permitidas: {string.Join(", ", _config.ExtensionesEfectivas)}.";

        return null;
    }
}
