using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Funciones;

/// <summary>
/// Vía automática del paso 2 (Ficha › "Pasos del flujo": "Extraer funciones, idiomas y reglas" con LLM).
/// Propone el contrato de /importar a partir del texto de un SRS o manual. NO persiste nada: el evaluador revisa,
/// edita y envía la propuesta a POST /evaluaciones/{id}/funciones/importar.
/// No es el pendiente P4 (Axe-Core, análisis automático de criterios).
/// </summary>
public interface IExtractorFuncionesDesdeDocumento
{
    /// <param name="textoDocumento">Texto plano ya leído del documento por un <see cref="ILectorDocumento"/>.</param>
    /// <exception cref="ExtraccionNoDisponibleException">Proveedor no configurado (501).</exception>
    /// <exception cref="RespuestaLlmInvalidaException">El LLM respondió algo inutilizable tras un reintento (502).</exception>
    /// <exception cref="ProveedorLlmNoDisponibleException">Timeout, 429 o 503 del LLM tras un reintento (503).</exception>
    Task<ResultadoExtraccionFunciones> ExtraerAsync(
        Guid evaluacionId,
        string textoDocumento,
        string nombreArchivo,
        CancellationToken ct);
}

/// <summary>Lee el texto plano de un tipo de documento (.docx, .pdf). Implementaciones en Infraestructura.</summary>
public interface ILectorDocumento
{
    /// <summary>Extensión que atiende, en minúsculas y con punto (".docx").</summary>
    string Extension { get; }

    /// <summary>Tipos MIME aceptados además de application/octet-stream.</summary>
    IReadOnlyCollection<string> TiposMime { get; }

    /// <summary>Primeros bytes obligatorios del archivo ("PK\x03\x04" en .docx, "%PDF-" en .pdf).</summary>
    IReadOnlyList<byte> Firma { get; }

    /// <exception cref="DocumentoIlegibleException">El archivo está dañado, cifrado o no es del tipo esperado.</exception>
    Task<string> LeerTextoAsync(Stream contenido, CancellationToken ct);
}

/// <summary>
/// Respuesta de POST /evaluaciones/{id}/funciones/extraer.
/// <see cref="Importacion"/> es exactamente el contrato de /importar (listo para editarse y enviarse); el resto es
/// información para el evaluador y no se envía a /importar (que rechaza campos no reconocidos).
/// </summary>
public sealed class ResultadoExtraccionFunciones
{
    public required ImportacionFuncionesSolicitud Importacion { get; init; }

    /// <summary>Siempre ExtraidoDeDocumento: la propuesta viene del extractor, no del evaluador.</summary>
    public FuenteDatos Fuente { get; init; } = FuenteDatos.ExtraidoDeDocumento;

    public IReadOnlyList<string> ReglasDeNegocio { get; init; } = Array.Empty<string>();

    /// <summary>Notas del LLM (p. ej. por qué la lista de funciones quedó vacía).</summary>
    public string Notas { get; init; } = "";

    /// <summary>Avisos del servidor: texto truncado, idiomas descartados, ids regenerados…</summary>
    public IReadOnlyList<string> Advertencias { get; init; } = Array.Empty<string>();

    public string Proveedor { get; init; } = "";
    public string Modelo { get; init; } = "";
    public string NombreArchivo { get; init; } = "";
    public int CaracteresDocumento { get; init; }
    public int CaracteresEnviados { get; init; }
    public bool Truncado { get; init; }
}
