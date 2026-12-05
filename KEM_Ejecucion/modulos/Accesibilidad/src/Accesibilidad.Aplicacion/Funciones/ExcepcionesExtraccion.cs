namespace Accesibilidad.Aplicacion.Funciones;

// Fallos que la infraestructura comunica al servicio. Los mensajes NO deben incluir el texto del documento
// ni la clave del proveedor: el servicio los muestra al evaluador en el ProblemDetails.

/// <summary>El proveedor de extracción está desactivado (ExtractorLlm:ProveedorNombre ≠ "Groq"). → 501</summary>
public sealed class ExtraccionNoDisponibleException(string mensaje) : Exception(mensaje);

/// <summary>El LLM respondió algo que no se puede usar (JSON inválido, esquema distinto, error 4xx/5xx). → 502</summary>
public sealed class RespuestaLlmInvalidaException(string mensaje) : Exception(mensaje);

/// <summary>Timeout, 429 o 503 del proveedor tras un reintento, o proveedor sin clave configurada. → 503</summary>
public sealed class ProveedorLlmNoDisponibleException(string mensaje) : Exception(mensaje);

/// <summary>El archivo no se puede leer (dañado, cifrado o con otro formato). → 400</summary>
public sealed class DocumentoIlegibleException(string mensaje, Exception? causa = null) : Exception(mensaje, causa);
