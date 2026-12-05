using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using KEM.Aplicacion.Puertos;
using KEM.Dominio;

namespace KEM.Infraestructura.Demostracion;

/// <summary>
/// Recursos de los procedimientos de medición en <c>{Ruta}/{MetricaId}/</c> (ver datos-demostracion/LEEME.md):
/// JSON de alcance y configuración, e imágenes en <c>imagenes/</c>. Se leen en cada solicitud: reemplazar los archivos
/// no requiere recompilar. La huella combina el JSON y todas las imágenes de la métrica.
/// </summary>
public sealed class FuenteRecursosMetricaArchivos(OpcionesDatosDemostracion opciones) : IFuenteRecursosMetrica
{
    private const long TamanoMaximoJson = 2 * 1024 * 1024;
    private const long TamanoMaximoImagen = 12 * 1024 * 1024;
    private static readonly Regex NombreJson = new(@"^[a-z0-9][a-z0-9-]{0,60}\.json$", RegexOptions.CultureInvariant);
    private static readonly Regex NombreImagen = new(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,119}\.(png|jpe?g|webp|svg)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex IdMetrica = new(@"^[A-Za-z]{3}-\d{1,2}-[GS]$", RegexOptions.CultureInvariant);

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<RecursoDemostracion<T>?> ObtenerAsync<T>(string metricaId, string archivo, CancellationToken ct) where T : class
    {
        var carpeta = Carpeta(metricaId);
        if (carpeta is null || !NombreJson.IsMatch(archivo)) return null;
        var ruta = Path.Combine(carpeta, archivo);
        if (!File.Exists(ruta)) return null;
        if (new FileInfo(ruta).Length > TamanoMaximoJson)
            throw new ErrorDominio($"El recurso de demostración '{metricaId}/{archivo}' supera 2 MB.");
        var bytes = await File.ReadAllBytesAsync(ruta, ct);
        T? datos;
        try { datos = JsonSerializer.Deserialize<T>(bytes, Json); }
        catch (JsonException ex)
        {
            throw new ErrorDominio($"El recurso de demostración '{metricaId}/{archivo}' no es un JSON válido (línea {ex.LineNumber + 1}).");
        }
        if (datos is null) throw new ErrorDominio($"El recurso de demostración '{metricaId}/{archivo}' está vacío.");
        return new RecursoDemostracion<T>(datos, $"{metricaId}/{archivo}", await HuellaAsync(carpeta, bytes, ct));
    }

    public async Task<ArchivoBinario?> ObtenerImagenAsync(string metricaId, string nombre, CancellationToken ct)
    {
        var carpeta = Carpeta(metricaId);
        if (carpeta is null || !NombreImagen.IsMatch(nombre) || nombre.Contains("..")) return null;
        var ruta = Path.Combine(carpeta, "imagenes", nombre);
        if (!File.Exists(ruta) || new FileInfo(ruta).Length > TamanoMaximoImagen) return null;
        var ext = Path.GetExtension(nombre).ToLowerInvariant();
        var tipo = ext switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "image/svg+xml"
        };
        return new ArchivoBinario(nombre, tipo, await File.ReadAllBytesAsync(ruta, ct));
    }

    private string? Carpeta(string metricaId) =>
        string.IsNullOrWhiteSpace(opciones.Ruta) || !IdMetrica.IsMatch(metricaId) ? null : Path.Combine(opciones.Ruta, metricaId);

    private static async Task<string> HuellaAsync(string carpeta, byte[] json, CancellationToken ct)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(json);
        var imagenes = Path.Combine(carpeta, "imagenes");
        if (Directory.Exists(imagenes))
        {
            foreach (var f in Directory.GetFiles(imagenes).OrderBy(Path.GetFileName, StringComparer.Ordinal))
            {
                if (!NombreImagen.IsMatch(Path.GetFileName(f))) continue;
                sha.AppendData(Encoding.UTF8.GetBytes(Path.GetFileName(f)));
                sha.AppendData(await File.ReadAllBytesAsync(f, ct));
            }
        }
        return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
    }
}

/// <summary>
/// SIMULACIÓN de la detección de etiquetas (OCR) de ULe-2-S: devuelve los candidatos configurados en
/// <c>{MetricaId}/deteccion-simulada.json</c> para la captura indicada. No analiza la imagen ni carga OCR de terceros.
/// </summary>
public sealed class DetectorCamposSimulado(IFuenteRecursosMetrica recursos) : IDetectorCamposCaptura
{
    public bool EsSimulacion => true;

    public async Task<IReadOnlyList<CampoDetectado>> DetectarAsync(string metricaId, string capturaId, CancellationToken ct)
    {
        var r = await recursos.ObtenerAsync<ArchivoDeteccion>(metricaId, "deteccion-simulada.json", ct);
        if (r?.Datos.Capturas is null || !r.Datos.Capturas.TryGetValue(capturaId, out var campos)) return [];
        return campos.Where(c => !string.IsNullOrWhiteSpace(c.Nombre))
            .Select(c => new CampoDetectado(c.Nombre!.Trim(), c.Seccion?.Trim(), c.Ubicacion))
            .ToList();
    }

    private sealed record ArchivoDeteccion(string? Metrica, Dictionary<string, List<CampoArchivo>>? Capturas);

    private sealed record CampoArchivo(string? Nombre, string? Seccion, double[]? Ubicacion);
}
