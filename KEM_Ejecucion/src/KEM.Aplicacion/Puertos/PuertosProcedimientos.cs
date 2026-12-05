namespace KEM.Aplicacion.Puertos;

/// <summary>
/// Persistencia del estado de los procedimientos de medición (incrementos 4–6): una instantánea por (ejecución,
/// métrica) con versión de esquema. El adaptador decide el formato (PostgreSQL jsonb, D-31). Solo se escribe la fila
/// de la métrica indicada (aislamiento I-01).
/// </summary>
public interface IRepositorioEstadosMetrica
{
    Task<T?> ObtenerAsync<T>(Guid ejecucionId, string metricaId, CancellationToken ct) where T : class;
    Task GuardarAsync<T>(Guid ejecucionId, string metricaId, int versionEsquema, T estado, DateTimeOffset ahora, CancellationToken ct) where T : class;
}

/// <summary>Recurso de demostración deserializado con su archivo de procedencia y la huella de sus archivos.</summary>
/// <param name="Huella">SHA-256 del archivo y de las imágenes de la métrica: cambia si se reemplaza cualquiera.</param>
public sealed record RecursoDemostracion<T>(T Datos, string Fuente, string Huella) where T : class;

/// <summary>Contenido binario leído de un recurso (imagen de demostración o evidencia).</summary>
public sealed record ArchivoBinario(string Nombre, string TipoContenido, byte[] Contenido);

/// <summary>
/// Recursos de demostración de los procedimientos de medición, por métrica, en
/// <c>datos-demostracion/{MetricaId}/</c>: archivos JSON (alcance, detección simulada…) e <c>imagenes/</c>.
/// Reemplazables sin recompilar (se leen en cada solicitud).
/// </summary>
public interface IFuenteRecursosMetrica
{
    /// <summary>Lee <c>{MetricaId}/{archivo}</c>; null si no existe. Lanza ErrorDominio si el JSON no es válido.</summary>
    Task<RecursoDemostracion<T>?> ObtenerAsync<T>(string metricaId, string archivo, CancellationToken ct) where T : class;

    /// <summary>Imagen <c>{MetricaId}/imagenes/{nombre}</c> (PNG, JPEG, WEBP o SVG); null si no existe.</summary>
    Task<ArchivoBinario?> ObtenerImagenAsync(string metricaId, string nombre, CancellationToken ct);
}

/// <summary>
/// Detección de etiquetas de campos en una captura (ULe-2-S). El prototipo L_M2 usa OCR (Tesseract.js desde un CDN de
/// terceros); KEM no carga código de terceros ni envía capturas: la implementación actual es una SIMULACIÓN que devuelve
/// candidatos configurados en los datos de demostración. Se podrá sustituir por un OCR local autorizado.
/// </summary>
public interface IDetectorCamposCaptura
{
    bool EsSimulacion { get; }
    Task<IReadOnlyList<CampoDetectado>> DetectarAsync(string metricaId, string capturaId, CancellationToken ct);
}

/// <summary>Candidato detectado: nombre, sección opcional y ubicación opcional [x, y, ancho, alto] en %.</summary>
public sealed record CampoDetectado(string Nombre, string? Seccion, double[]? Ubicacion);
