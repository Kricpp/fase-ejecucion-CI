using KEM.Dominio.Metricas.RevisionFunciones;

namespace KEM.Aplicacion.Puertos;

/// <summary>Papel de un documento cargado como evidencia de una métrica.</summary>
public enum RolDocumento
{
    /// <summary>ULe-1-G · manual de usuario, guía de uso o ayuda del sistema.</summary>
    DocumentacionUsuario,
    /// <summary>UAp-1-G · SRS (fuente documental exclusiva de la métrica).</summary>
    Srs,
    /// <summary>ULe-1-G · SRS adjuntado para obtener el inventario inicial de funciones (extracción simulada).</summary>
    SrsExtraccion,
    /// <summary>Incrementos 4–6 · captura de pantalla cargada por el evaluador para formar el alcance (reemplazable).</summary>
    CapturaEvaluacion,
    /// <summary>Incrementos 4–6 · captura usada como evidencia de una respuesta (p. ej. llenado automático en ULe-2-S).</summary>
    EvidenciaVerificacion
}

/// <summary>Metadatos de una evidencia documental almacenada (el contenido se lee aparte).</summary>
public sealed record EvidenciaDocumental(
    Guid Id,
    Guid EjecucionId,
    string MetricaId,
    RolDocumento Rol,
    string Nombre,
    string Extension,
    long Tamano,
    string Sha256,
    DateTimeOffset CargadaEn);

/// <summary>Almacenamiento de evidencias (documentos cargados por los evaluadores). Adaptador actual: PostgreSQL.</summary>
public interface IAlmacenEvidencias
{
    Task<EvidenciaDocumental> GuardarAsync(Guid id, Guid ejecucionId, string metricaId, RolDocumento rol,
        string nombre, string extension, byte[] contenido, DateTimeOffset ahora, CancellationToken ct);
    Task<EvidenciaDocumental?> ObtenerAsync(Guid id, CancellationToken ct);
    Task<byte[]?> LeerContenidoAsync(Guid id, CancellationToken ct);
    Task EliminarAsync(Guid id, CancellationToken ct);
}

/// <summary>Texto legible de un documento, por página (PDF) o sección (DOCX/TXT/MD).</summary>
public sealed record DocumentoLeido(IReadOnlyList<string> Paginas)
{
    public bool TieneTexto => Paginas.Any(p => !string.IsNullOrWhiteSpace(p));
}

/// <summary>El archivo no se pudo leer con el formato indicado por su extensión.</summary>
public sealed class DocumentoIlegible(string motivo) : Exception(motivo);

/// <summary>Lectura del texto de PDF, DOCX, TXT y Markdown (validación y preparación de la extracción futura).</summary>
public interface ILectorDocumentos
{
    /// <exception cref="DocumentoIlegible">Formato no válido o contenido corrupto.</exception>
    DocumentoLeido Leer(string extension, byte[] contenido);
}

/// <summary>Función del inventario proveniente de una fuente externa (extracción o datos de demostración).</summary>
public sealed record FuncionExterna(string Nombre, string? Referencia);

/// <summary>Inventario de funciones con su procedencia (para el aviso visible y la trazabilidad).</summary>
public sealed record InventarioFunciones(
    string MetricaId,
    IReadOnlyList<FuncionExterna> Funciones,
    string Etiqueta,
    bool Sintetico,
    string Fuente);

/// <summary>
/// Recursos de demostración reemplazables (inventarios de funciones; más adelante documentos e imágenes), separados
/// de la lógica de las métricas. Adaptador actual: archivos JSON en una carpeta configurable.
/// </summary>
public interface IFuenteDatosDemostracion
{
    Task<InventarioFunciones?> ObtenerInventarioAsync(string metricaId, CancellationToken ct);

    /// <summary>
    /// Documentación de usuario configurada para la métrica como repositorio web (ULe-1-G; p. ej. el repositorio de
    /// ayuda de SIGES – Flota Vehicular). Nula si no hay configuración. La URL no se descarga ni se envía a terceros.
    /// </summary>
    Task<DocumentacionConfigurada?> ObtenerDocumentacionAsync(string metricaId, CancellationToken ct);

    /// <summary>SRS de referencia configurado para la métrica (descargable; evita la carga obligatoria). Nulo si no hay.</summary>
    Task<SrsReferencia?> ObtenerSrsReferenciaAsync(string metricaId, CancellationToken ct);
}

/// <summary>Documento SRS de referencia reemplazable, con su procedencia declarada.</summary>
public sealed record SrsReferencia(string Nombre, byte[] Contenido, string Etiqueta);

/// <summary>Documentación web configurada (reemplazable sin recompilar) y su archivo de procedencia.</summary>
public sealed record DocumentacionConfigurada(string MetricaId, EnlaceDocumentacion Enlace, string Fuente);

/// <summary>
/// Extracción del inventario inicial de funciones desde un SRS (ULe-1-G). La implementación actual es una
/// SIMULACIÓN que devuelve el inventario de demostración configurado; se sustituirá por el extractor definitivo
/// sin cambiar los casos de uso. Ninguna implementación debe enviar el SRS a terceros sin autorización.
/// </summary>
public interface IExtractorFuncionesSrs
{
    bool EsSimulacion { get; }
    Task<InventarioFunciones> ExtraerAsync(string metricaId, DocumentoLeido srs, CancellationToken ct);
}

/// <summary>Persistencia del procedimiento compartido de revisión de funciones (ULe-1-G, UAp-1-G).</summary>
public interface IRepositorioEvaluacionesFunciones
{
    Task<EvaluacionRevisionFunciones?> ObtenerAsync(Guid ejecucionId, string metricaId, ReglasRevisionFunciones reglas, CancellationToken ct);
    Task GuardarAsync(EvaluacionRevisionFunciones evaluacion, CancellationToken ct);
}
