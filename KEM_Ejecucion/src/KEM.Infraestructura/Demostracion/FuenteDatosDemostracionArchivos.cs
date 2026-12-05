using System.Text.Json;
using KEM.Aplicacion.Puertos;
using KEM.Dominio;
using KEM.Dominio.Metricas.RevisionFunciones;

namespace KEM.Infraestructura.Demostracion;

/// <summary>Configuración de los recursos de demostración (sección <c>Kem:DatosDemostracion</c>).</summary>
public sealed class OpcionesDatosDemostracion
{
    /// <summary>Carpeta con los recursos reemplazables (relativa al directorio de contenido de la API o absoluta).</summary>
    public string Ruta { get; set; } = "";
}

/// <summary>
/// Recursos de demostración en archivos JSON, fuera del código: <c>{Ruta}/inventarios/{MetricaId}.json</c>.
/// Se leen en cada solicitud, de modo que sustituir el archivo (p. ej. por el inventario que entregue la autora)
/// no requiere recompilar ni reiniciar. Formato y reemplazo: ver datos-demostracion/LEEME.md.
/// </summary>
public sealed class FuenteDatosDemostracionArchivos(OpcionesDatosDemostracion opciones) : IFuenteDatosDemostracion
{
    private const long TamanoMaximo = 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public async Task<InventarioFunciones?> ObtenerInventarioAsync(string metricaId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(opciones.Ruta) || metricaId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || metricaId.Contains(".."))
            return null;
        var archivo = Path.Combine(opciones.Ruta, "inventarios", metricaId + ".json");
        if (!File.Exists(archivo)) return null;
        if (new FileInfo(archivo).Length > TamanoMaximo)
            throw new ErrorDominio($"El inventario de demostración de {metricaId} supera 1 MB.");

        ArchivoInventario? datos;
        try
        {
            await using var flujo = File.OpenRead(archivo);
            datos = await JsonSerializer.DeserializeAsync<ArchivoInventario>(flujo, Json, ct);
        }
        catch (JsonException)
        {
            throw new ErrorDominio($"El inventario de demostración '{Path.GetFileName(archivo)}' no es un JSON válido.");
        }

        if (datos is null || !string.Equals(datos.Metrica, metricaId, StringComparison.Ordinal))
            throw new ErrorDominio($"El inventario de demostración '{Path.GetFileName(archivo)}' no corresponde a la métrica {metricaId}.");
        var funciones = (datos.Funciones ?? [])
            .Where(f => !string.IsNullOrWhiteSpace(f.Nombre))
            .Select(f => new FuncionExterna(f.Nombre!.Trim(), string.IsNullOrWhiteSpace(f.Referencia) ? null : f.Referencia.Trim()))
            .ToList();
        if (funciones.Count == 0 || funciones.Count > EvaluacionRevisionFunciones.MaximoFunciones)
            throw new ErrorDominio($"El inventario de demostración de {metricaId} debe tener entre 1 y {EvaluacionRevisionFunciones.MaximoFunciones} funciones.");

        var etiqueta = string.IsNullOrWhiteSpace(datos.Etiqueta)
            ? (datos.Sintetico ? "Inventario sintético de demostración" : "Inventario de demostración")
            : datos.Etiqueta.Trim();
        return new InventarioFunciones(metricaId, funciones, etiqueta, datos.Sintetico, Path.GetFileName(archivo));
    }

    /// <summary>
    /// <c>{Ruta}/documentacion/{MetricaId}.json</c> con <c>modalidad</c> «EnlaceWeb», <c>nombre</c> y <c>url</c>. Se lee en
    /// cada solicitud (reemplazable sin recompilar); la URL se valida con las reglas del dominio (solo http/https).
    /// </summary>
    public async Task<DocumentacionConfigurada?> ObtenerDocumentacionAsync(string metricaId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(opciones.Ruta) || metricaId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || metricaId.Contains(".."))
            return null;
        var archivo = Path.Combine(opciones.Ruta, "documentacion", metricaId + ".json");
        if (!File.Exists(archivo)) return null;
        if (new FileInfo(archivo).Length > TamanoMaximo)
            throw new ErrorDominio($"La documentación configurada de {metricaId} supera 1 MB.");

        ArchivoDocumentacion? datos;
        try
        {
            await using var flujo = File.OpenRead(archivo);
            datos = await JsonSerializer.DeserializeAsync<ArchivoDocumentacion>(flujo, Json, ct);
        }
        catch (JsonException)
        {
            throw new ErrorDominio($"La documentación configurada '{Path.GetFileName(archivo)}' no es un JSON válido.");
        }
        if (datos is null || !string.Equals(datos.Metrica, metricaId, StringComparison.Ordinal))
            throw new ErrorDominio($"La documentación configurada '{Path.GetFileName(archivo)}' no corresponde a la métrica {metricaId}.");
        if (!string.Equals(datos.Modalidad, nameof(ModalidadDocumentacion.EnlaceWeb), StringComparison.Ordinal))
            return null; // solo se configura el enlace web; los archivos los adjunta el evaluador
        EnlaceDocumentacion enlace;
        try { enlace = EnlaceDocumentacion.Crear(datos.Nombre, datos.Url); }
        catch (ErrorDominio ex) { throw new ErrorDominio($"La documentación configurada '{Path.GetFileName(archivo)}' no es válida: {ex.Message}"); }
        return new DocumentacionConfigurada(metricaId, enlace, Path.GetFileName(archivo));
    }

    /// <summary><c>{Ruta}/srs/{MetricaId}.json</c> con <c>archivo</c> (nombre de un archivo de la misma carpeta) y <c>etiqueta</c>.</summary>
    public async Task<SrsReferencia?> ObtenerSrsReferenciaAsync(string metricaId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(opciones.Ruta) || metricaId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || metricaId.Contains(".."))
            return null;
        var carpeta = Path.Combine(opciones.Ruta, "srs");
        var configuracion = Path.Combine(carpeta, metricaId + ".json");
        if (!File.Exists(configuracion) || new FileInfo(configuracion).Length > TamanoMaximo) return null;
        ArchivoSrs? datos;
        try
        {
            await using var flujo = File.OpenRead(configuracion);
            datos = await JsonSerializer.DeserializeAsync<ArchivoSrs>(flujo, Json, ct);
        }
        catch (JsonException)
        {
            throw new ErrorDominio($"La configuración del SRS de referencia '{metricaId}.json' no es un JSON válido.");
        }
        var nombre = datos?.Archivo?.Trim() ?? "";
        if (!string.Equals(datos?.Metrica, metricaId, StringComparison.Ordinal) || nombre.Length == 0
            || nombre.IndexOfAny(['/', '\\', ':']) >= 0 || nombre.Contains(".."))
            throw new ErrorDominio($"La configuración del SRS de referencia de {metricaId} no es válida.");
        var archivo = Path.Combine(carpeta, nombre);
        if (!File.Exists(archivo) || new FileInfo(archivo).Length > TamanoMaximoSrs) return null;
        return new SrsReferencia(nombre, await File.ReadAllBytesAsync(archivo, ct),
            string.IsNullOrWhiteSpace(datos!.Etiqueta) ? "SRS de referencia" : datos.Etiqueta.Trim());
    }

    private const long TamanoMaximoSrs = 20 * 1024 * 1024;

    private sealed record ArchivoSrs(string? Metrica, string? Archivo, string? Etiqueta);

    private sealed record ArchivoDocumentacion(string? Metrica, string? Modalidad, string? Nombre, string? Url);

    private sealed record ArchivoInventario(string? Metrica, string? Etiqueta, bool Sintetico, List<ArchivoFuncion>? Funciones);

    private sealed record ArchivoFuncion(string? Nombre, string? Referencia);
}

/// <summary>
/// SIMULACIÓN de la extracción de funciones desde el SRS (decisión de la autora, incremento 3): no analiza el
/// documento; devuelve el inventario de demostración configurado para la métrica. Se sustituirá por el extractor
/// definitivo registrando otra implementación de <see cref="IExtractorFuncionesSrs"/>. No envía datos a terceros.
/// </summary>
public sealed class ExtractorFuncionesSrsSimulado(IFuenteDatosDemostracion fuente) : IExtractorFuncionesSrs
{
    public bool EsSimulacion => true;

    public async Task<InventarioFunciones> ExtraerAsync(string metricaId, DocumentoLeido srs, CancellationToken ct) =>
        await fuente.ObtenerInventarioAsync(metricaId, ct)
        ?? throw new ErrorDominio(
            "No hay un inventario de demostración configurado para simular la extracción del SRS. " +
            "Agrega el archivo de inventario en la carpeta de datos de demostración.");
}
