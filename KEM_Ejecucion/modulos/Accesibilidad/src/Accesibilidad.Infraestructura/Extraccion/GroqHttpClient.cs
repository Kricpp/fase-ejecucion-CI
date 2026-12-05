using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Accesibilidad.Aplicacion.Funciones;
using Microsoft.Extensions.Configuration;

namespace Accesibilidad.Infraestructura.Extraccion;

/// <summary>
/// Cliente tipado (IHttpClientFactory) de la API de Groq compatible con OpenAI.
/// La clave se lee en cada llamada de IConfiguration["GROQ_API_KEY"]; nunca se escribe en logs ni en mensajes.
/// </summary>
public sealed class GroqHttpClient
{
    /// <summary>URL por defecto (ExtractorLlm:UrlBase puede cambiarla solo para pruebas locales o un proxy).</summary>
    public const string UrlBase = "https://api.groq.com/openai/v1/";
    public const string ClaveConfiguracion = "GROQ_API_KEY";

    private readonly HttpClient _http;
    private readonly IConfiguration _configuracion;

    public GroqHttpClient(HttpClient http, IConfiguration configuracion)
    {
        _http = http;
        _configuracion = configuracion;
    }

    /// <summary>POST chat/completions. El llamador es dueño de la respuesta (debe liberarla).</summary>
    public Task<HttpResponseMessage> EnviarChatAsync(object cuerpo, CancellationToken ct)
    {
        var clave = _configuracion[ClaveConfiguracion];
        if (string.IsNullOrWhiteSpace(clave))
            throw new ProveedorLlmNoDisponibleException(
                $"Falta la clave del proveedor: configure {ClaveConfiguracion} con dotnet user-secrets o como variable de entorno y reinicie la API (ver src/Accesibilidad.Infraestructura/Extraccion/README.md).");

        // Cuerpo serializado con Content-Length explícito (JsonContent usaría transferencia chunked,
        // que algunos proxies y endpoints compatibles rechazan).
        var solicitud = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(cuerpo), Encoding.UTF8, "application/json"),
        };
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", clave);
        solicitud.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return _http.SendAsync(solicitud, ct);
    }
}
