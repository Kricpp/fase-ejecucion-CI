namespace Accesibilidad.Aplicacion.Funciones;

/// <summary>
/// Sección "ExtractorLlm" de appsettings. La clave del proveedor NO va aquí: se lee de IConfiguration["GROQ_API_KEY"]
/// (dotnet user-secrets en Development o variable de entorno; diagnóstico en GET /api/diagnostico/extractor-llm).
/// </summary>
public sealed class OpcionesExtractorLlm
{
    public const string Seccion = "ExtractorLlm";
    public const string ProveedorGroq = "Groq";

    /// <summary>"Groq" activa el extractor LLM; cualquier otro valor ("Nulo", vacío) lo desactiva (501).</summary>
    public string ProveedorNombre { get; set; } = "Nulo";

    public string Modelo { get; set; } = "llama-3.3-70b-versatile";

    /// <summary>Timeout de cada llamada HTTP al proveedor.</summary>
    public int TimeoutSegundos { get; set; } = 30;

    /// <summary>Máximo de caracteres del documento que se envían al LLM; el resto se trunca (con aviso).</summary>
    public int MaxCaracteresDocumento { get; set; } = 60_000;

    /// <summary>
    /// true: envía response_format {"type":"json_object"} (modo JSON del proveedor). false: no lo envía (para modelos
    /// que lo rechazan, p. ej. openai/gpt-oss-20b en Groq) y refuerza el prompt para que responda solo con el JSON.
    /// </summary>
    public bool UsarResponseFormatJson { get; set; } = true;

    /// <summary>
    /// reasoning_effort de los modelos de razonamiento (p. ej. openai/gpt-oss-*): "low", "medium" o "high".
    /// null o vacío: no se envía (necesario para modelos sin razonamiento, que pueden rechazar el campo).
    /// </summary>
    public string? EsfuerzoRazonamiento { get; set; } = "low";

    public static readonly string[] EsfuerzosValidos = ["low", "medium", "high"];

    /// <summary>Tope de tokens de la respuesta (razonamiento + JSON). Se envía como max_completion_tokens.</summary>
    public int MaxTokensRespuesta { get; set; } = 8000;

    /// <summary>
    /// URL base de la API compatible con OpenAI. Por defecto, Groq. Cambiarla solo para pruebas locales (simulador)
    /// o un proxy corporativo; no forma parte de la configuración normal.
    /// </summary>
    public string UrlBase { get; set; } = "https://api.groq.com/openai/v1/";

    public bool UsaGroq => string.Equals(ProveedorNombre?.Trim(), ProveedorGroq, StringComparison.OrdinalIgnoreCase);
}
