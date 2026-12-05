using System.Text.Json;
using System.Text.Json.Serialization;
using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Puertos;

/// <summary>Catálogo de los 86 criterios WCAG 2.2, cargado al iniciar.</summary>
public interface ICatalogoCriterios
{
    IReadOnlyList<Criterio> Todos { get; }

    Criterio? Buscar(string id);
}

/// <summary>Persistencia de evaluaciones. La implementación con EF Core está en Infraestructura.</summary>
public interface IRepositorioEvaluaciones
{
    /// <summary>Obtiene la evaluación con funciones, idiomas y respuestas, lista para modificarse.</summary>
    Task<Evaluacion?> ObtenerAsync(Guid id, CancellationToken ct);

    Task AgregarAsync(Evaluacion evaluacion, CancellationToken ct);

    Task GuardarCambiosAsync(CancellationToken ct);
}

/// <summary>
/// Cifrado de las credenciales del ambiente de prueba. La implementación (Data Protection) está en Infraestructura.
/// Desproteger solo se usa donde se consume la contraseña (futura integración con Axe-Core) y en el diagnóstico.
/// </summary>
public interface IProtectorCredenciales
{
    string Proteger(string textoEnClaro);

    /// <exception cref="System.Security.Cryptography.CryptographicException">Si el texto no se puede descifrar.</exception>
    string Desproteger(string textoCifrado);
}

/// <summary>
/// Origen de las funciones e idiomas de una evaluación (Ficha › "Pasos del flujo", paso 2).
/// En esta etapa no hay LLM: la implementación lee el contrato JSON de la sección 7.
/// </summary>
public interface IFuentesFunciones
{
    /// <summary>Lee el contrato desde texto JSON (p. ej., un archivo generado por el LLM de la otra etapa).</summary>
    ResultadoLecturaFunciones Leer(string contenido);

    /// <summary>Valida el contrato ya deserializado (cuerpo de POST /evaluaciones/{id}/funciones/importar).</summary>
    ResultadoLecturaFunciones Validar(ImportacionFuncionesSolicitud solicitud);
}

/// <summary>
/// Contrato JSON de funciones (sección 7 del encargo), tal como llega del exterior.
/// Todo es anulable y los valores de dominio son texto, para que la validación devuelva errores claros con su
/// ruta JSON en lugar de un fallo genérico de deserialización. Los campos no reconocidos se capturan y se rechazan.
/// </summary>
public sealed class ImportacionFuncionesSolicitud
{
    /// <summary>GUID de la evaluación; debe coincidir con el {id} de la ruta.</summary>
    [JsonPropertyName("evaluacionId")]
    public string? EvaluacionId { get; set; }

    [JsonPropertyName("funciones")]
    public List<FuncionImportacionSolicitud?>? Funciones { get; set; }

    /// <summary>Códigos de idioma, p. ej. ["es", "en"]. Obligatorio; puede ser vacío.</summary>
    [JsonPropertyName("idiomasRequeridos")]
    public List<string?>? IdiomasRequeridos { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? CamposNoReconocidos { get; set; }
}

public sealed class FuncionImportacionSolicitud
{
    /// <summary>Id dentro de la evaluación, p. ej. "F-01".</summary>
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("nombre")]
    public string? Nombre { get; set; }

    [JsonPropertyName("descripcion")]
    public string? Descripcion { get; set; }

    [JsonPropertyName("paginaFuente")]
    public string? PaginaFuente { get; set; }

    /// <summary>Propuesta (por defecto), Confirmada, Editada, Agregada o Descartada.</summary>
    [JsonPropertyName("estado")]
    public string? Estado { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? CamposNoReconocidos { get; set; }
}

public sealed record FuncionImportada(
    string Id,
    string Nombre,
    string Descripcion,
    string PaginaFuente,
    EstadoFuncion Estado);

public sealed record ContratoFunciones(
    Guid EvaluacionId,
    IReadOnlyList<FuncionImportada> Funciones,
    IReadOnlyList<string> IdiomasRequeridos);

public sealed record ResultadoLecturaFunciones(ContratoFunciones? Contrato, IReadOnlyList<string> Errores)
{
    public bool EsValido => Contrato is not null && Errores.Count == 0;

    public static ResultadoLecturaFunciones Valido(ContratoFunciones c) => new(c, Array.Empty<string>());

    public static ResultadoLecturaFunciones Invalido(IReadOnlyList<string> errores) => new(null, errores);
}

/// <summary>
/// Análisis automático del DOM (Ficha › "Pasos del flujo", paso 5). La integración con Axe-Core y el
/// mapeo de reglas a criterios (P4) quedan para la siguiente etapa.
/// </summary>
public interface IAnalizadorAutomatico
{
    Task<IReadOnlyList<HallazgoAutomatico>> AnalizarAsync(string url, CancellationToken ct);
}

public sealed record HallazgoAutomatico(string CriterioId, ValorRespuesta Valor, string Regla, string Detalle);
