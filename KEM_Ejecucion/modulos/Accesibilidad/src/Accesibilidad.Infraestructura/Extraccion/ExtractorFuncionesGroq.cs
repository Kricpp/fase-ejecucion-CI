using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Dominio;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Accesibilidad.Infraestructura.Extraccion;

/// <summary>
/// Implementación del puerto IExtractorFuncionesDesdeDocumento con Groq (API compatible con OpenAI).
/// Modelo configurable (por defecto llama-3.3-70b-versatile), temperature 0.1 y response_format json_object
/// (opcional: ExtractorLlm:UsarResponseFormatJson).
/// Un solo reintento ante JSON inválido, 429, 503 o timeout (respeta Retry-After). Registra tamaño, modelo,
/// intentos y duración; nunca la clave ni el texto del documento.
/// </summary>
public sealed partial class ExtractorFuncionesGroq : IExtractorFuncionesDesdeDocumento
{
    public const string NombreProveedor = "Groq";

    /// <summary>
    /// Prompt de sistema: instrucciones, esquema (EsquemaEsperado) y reglas. El mensaje de usuario solo lleva el texto
    /// del documento.
    /// </summary>
    public const string PromptSistema = EncabezadoPrompt + "\n\n" + EsquemaEsperado + "\n\n" + ReglasPrompt;

    private const string EncabezadoPrompt = """
        Eres un analista de requisitos. Recibirás el texto de la especificación de un sistema de software (SRS o manual de usuario). Extrae únicamente lo que el documento describe explícitamente.

        Devuelve SOLO un objeto JSON válido, sin texto adicional ni bloques de código, con esta estructura:
        """;

    private const string ReglasPrompt = """
        Reglas:
        1. Funciones: incluye solo funciones que el sistema debe ofrecer al usuario. No inventes funciones ni las deduzcas de buenas prácticas. Nombra cada una con verbo + objeto, en 6 palabras como máximo, y describe en una frase qué hace.
        2. Une las funciones duplicadas o repetidas en el documento en una sola entrada.
        3. Usa ids correlativos: F01, F02, F03, etc.
        4. Idiomas: incluye solo los idiomas que el documento exige o menciona como soportados. Para "nombre" usa siempre el nombre completo del idioma en español (Español, Inglés, Portugués, Francés, etc.), nunca solo el código. Para "codigo" usa el código ISO 639-1 (es, en, pt, fr).
        5. Si el documento no menciona idiomas, devuelve "idiomas_requeridos": [] y agrega una nota.
        6. Si una parte del texto es ambigua, no la descartes: agrégala a "notas".
        7. Responde siempre en español.
        """;

    /// <summary>Se agrega al prompt de sistema cuando UsarResponseFormatJson = false (sin modo JSON del proveedor).</summary>
    public const string RefuerzoSoloJson =
        "Tu respuesta tiene que ser únicamente el JSON, sin backticks, sin ```json ni texto antes o después.";

    public const string EsquemaEsperado = """
        {
          "funciones": [
            { "id": "F01", "nombre": "Iniciar sesión", "descripcion": "Permite al usuario acceder con su correo y contraseña" }
          ],
          "idiomas_requeridos": [
            { "codigo": "es", "nombre": "Español" }
          ],
          "notas": ["Ambigüedades o información faltante detectada en el documento"]
        }
        """;

    private const int MaxFunciones = 500;
    private const int MaxNombre = 200;
    private const int MaxDescripcion = 2000;
    private static readonly TimeSpan EsperaPorDefecto = TimeSpan.FromSeconds(2);

    private readonly GroqHttpClient _cliente;
    private readonly OpcionesExtractorLlm _opciones;
    private readonly ILogger<ExtractorFuncionesGroq> _log;

    public ExtractorFuncionesGroq(GroqHttpClient cliente, IOptions<OpcionesExtractorLlm> opciones, ILogger<ExtractorFuncionesGroq> log)
    {
        _cliente = cliente;
        _opciones = opciones.Value;
        _log = log;
    }

    /// <summary>Espera entre intentos. Las pruebas la sustituyen para no dormir de verdad.</summary>
    internal Func<TimeSpan, CancellationToken, Task> Esperar { get; set; } = Task.Delay;

    /// <summary>El esquema y las reglas van en el prompt de sistema; aquí solo el texto del documento.</summary>
    public static string MensajeUsuario(string texto) =>
        "Texto extraído del documento:\n<<<\n" + texto + "\n>>>";

    public async Task<ResultadoExtraccionFunciones> ExtraerAsync(Guid evaluacionId, string textoDocumento, string nombreArchivo, CancellationToken ct)
    {
        var advertencias = new List<string>();
        var maximo = _opciones.MaxCaracteresDocumento;
        var truncado = textoDocumento.Length > maximo;
        var texto = truncado ? textoDocumento[..maximo] : textoDocumento;
        if (truncado)
            advertencias.Add($"El documento tiene {textoDocumento.Length} caracteres; se enviaron al LLM solo los primeros {maximo}. Revise que no falten funciones.");

        var cuerpo = CuerpoSolicitud(texto);

        string motivo = "";
        UsoLlm uso = UsoLlm.Desconocido;
        for (var intento = 1; intento <= 2; intento++)
        {
            var reloj = Stopwatch.StartNew();
            HttpResponseMessage respuesta;
            try
            {
                respuesta = await _cliente.EnviarChatAsync(cuerpo, ct);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                Registrar(intento, texto.Length, "timeout", reloj);
                motivo = $"El proveedor no respondió en {_opciones.TimeoutSegundos} s.";
                if (intento == 1) continue;
                throw new ProveedorLlmNoDisponibleException(motivo + " Se reintentó una vez.");
            }
            catch (HttpRequestException ex)
            {
                Registrar(intento, texto.Length, "error de red " + (ex.StatusCode?.ToString() ?? ""), reloj);
                motivo = "No se pudo conectar con el proveedor del LLM.";
                if (intento == 1) continue;
                throw new ProveedorLlmNoDisponibleException(motivo + " Se reintentó una vez.");
            }

            using (respuesta)
            {
                if (!respuesta.IsSuccessStatusCode)
                    Registrar(intento, texto.Length, ((int)respuesta.StatusCode).ToString(), reloj);

                if (respuesta.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
                {
                    motivo = respuesta.StatusCode == HttpStatusCode.TooManyRequests
                        ? "El proveedor limitó las solicitudes (429)."
                        : "El proveedor no está disponible (503).";
                    if (intento == 1)
                    {
                        await Esperar(TiempoDeEspera(respuesta), ct);
                        continue;
                    }
                    throw new ProveedorLlmNoDisponibleException(motivo + " Se reintentó una vez respetando Retry-After.");
                }

                if (respuesta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    throw new RespuestaLlmInvalidaException($"El proveedor rechazó la clave ({(int)respuesta.StatusCode}). Verifique GROQ_API_KEY.");

                if (!respuesta.IsSuccessStatusCode)
                    throw new RespuestaLlmInvalidaException($"El proveedor respondió {(int)respuesta.StatusCode} {respuesta.ReasonPhrase}.");

                var json = await respuesta.Content.ReadAsStringAsync(ct);
                var interpretado = TryInterpretar(json, out var llm, out motivo, out uso);
                Registrar(intento, texto.Length, ((int)respuesta.StatusCode).ToString(), reloj, uso);
                if (interpretado)
                    return Mapear(evaluacionId, llm!, nombreArchivo, textoDocumento.Length, texto.Length, truncado, advertencias);

                if (intento == 1) continue;
                throw new RespuestaLlmInvalidaException(
                    $"El LLM no devolvió el JSON esperado tras un reintento: {motivo} {uso.Describir()}. {PistaTokens}");
            }
        }

        throw new RespuestaLlmInvalidaException(motivo); // inalcanzable: el bucle siempre retorna o lanza
    }

    /// <summary>Cuerpo de chat/completions. response_format solo se envía si UsarResponseFormatJson = true.</summary>
    private Dictionary<string, object> CuerpoSolicitud(string texto)
    {
        var sistema = _opciones.UsarResponseFormatJson ? PromptSistema : PromptSistema + " " + RefuerzoSoloJson;
        var cuerpo = new Dictionary<string, object>
        {
            ["model"] = _opciones.Modelo,
            ["temperature"] = 0.1,
        };
        if (_opciones.UsarResponseFormatJson)
            cuerpo["response_format"] = new { type = "json_object" };
        if (!string.IsNullOrWhiteSpace(_opciones.EsfuerzoRazonamiento))
            cuerpo["reasoning_effort"] = _opciones.EsfuerzoRazonamiento.Trim();
        // Groq usa max_completion_tokens en todos sus modelos (max_tokens está obsoleto); no se envían ambos.
        cuerpo["max_completion_tokens"] = _opciones.MaxTokensRespuesta;
        cuerpo["messages"] = new object[]
        {
            new { role = "system", content = sistema },
            new { role = "user", content = MensajeUsuario(texto) },
        };
        return cuerpo;
    }

    public const string PistaTokens =
        "Si finish_reason=length, aumenta MaxTokensRespuesta; si es stop con reasoning_tokens alto, baja EsfuerzoRazonamiento a low.";

    /// <summary>Solo metadatos: nunca el contenido del mensaje, el razonamiento ni el texto del documento.</summary>
    private void Registrar(int intento, int caracteres, string estado, Stopwatch reloj, UsoLlm? uso = null) =>
        _log.LogInformation(
            "Groq: modelo {Modelo}, intento {Intento}, {Caracteres} caracteres enviados, estado {Estado}, {Ms} ms, " +
            "finish_reason {FinishReason}, completion_tokens {CompletionTokens}, reasoning_tokens {ReasoningTokens}",
            _opciones.Modelo, intento, caracteres, estado, reloj.ElapsedMilliseconds,
            uso?.FinishReason, uso?.CompletionTokens, uso?.ReasoningTokens);

    /// <summary>Retry-After (segundos o fecha); si falta, 2 s. Nunca más que el timeout configurado.</summary>
    private TimeSpan TiempoDeEspera(HttpResponseMessage respuesta)
    {
        var ra = respuesta.Headers.RetryAfter;
        var espera = ra?.Delta ?? (ra?.Date is { } fecha ? fecha - DateTimeOffset.UtcNow : EsperaPorDefecto);
        if (espera < TimeSpan.Zero) espera = TimeSpan.Zero;
        var tope = TimeSpan.FromSeconds(_opciones.TimeoutSegundos);
        return espera > tope ? tope : espera;
    }

    // ---------- Interpretación de la respuesta ----------

    /// <summary>Función tal como la devuelve el LLM. Otros campos (p. ej. "actor" o "pagina_fuente") se ignoran.</summary>
    internal sealed record FuncionLlm(string? Id, string Nombre, string? Descripcion);

    internal sealed record RespuestaLlm(List<FuncionLlm> Funciones, List<string> Idiomas, List<string> Reglas, string Notas, int FuncionesSinNombre);

    /// <summary>Metadatos de la respuesta (choices[0].finish_reason y usage). Nunca incluye contenido.</summary>
    internal sealed record UsoLlm(string? FinishReason, int? CompletionTokens, int? ReasoningTokens)
    {
        public static readonly UsoLlm Desconocido = new(null, null, null);

        public string Describir() =>
            $"(finish_reason={FinishReason ?? "no informado"}, completion_tokens={CompletionTokens?.ToString() ?? "no informado"}" +
            (ReasoningTokens is { } r ? $", reasoning_tokens={r})" : ")");
    }

    internal static bool TryInterpretar(string cuerpoHttp, out RespuestaLlm? llm, out string motivo) =>
        TryInterpretar(cuerpoHttp, out llm, out motivo, out _);

    /// <summary>
    /// Interpreta choices[0].message.content. Si viene vacío (modelos de razonamiento que gastaron los tokens antes de
    /// escribirlo), busca el JSON en choices[0].message.reasoning.
    /// </summary>
    internal static bool TryInterpretar(string cuerpoHttp, out RespuestaLlm? llm, out string motivo, out UsoLlm uso)
    {
        llm = null;
        uso = UsoLlm.Desconocido;
        try
        {
            using var envoltura = JsonDocument.Parse(cuerpoHttp);
            uso = LeerUso(envoltura.RootElement);
            if (!envoltura.RootElement.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
            {
                motivo = "la respuesta no trae «choices».";
                return false;
            }
            var mensaje = choices[0].TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.Object ? m : default;
            var contenido = mensaje.ValueKind == JsonValueKind.Object ? Texto(mensaje, "content") : null;
            if (!string.IsNullOrWhiteSpace(contenido))
            {
                using var doc = JsonDocument.Parse(LimpiarJson(contenido));
                return InterpretarObjeto(doc.RootElement, out llm, out motivo);
            }

            var razonamiento = mensaje.ValueKind == JsonValueKind.Object ? Texto(mensaje, "reasoning") : null;
            if (!string.IsNullOrWhiteSpace(razonamiento) && TryJsonDesdeRazonamiento(razonamiento, out llm))
            {
                motivo = "";
                return true;
            }

            motivo = string.IsNullOrWhiteSpace(razonamiento)
                ? "el mensaje del LLM está vacío."
                : "el mensaje del LLM está vacío y su razonamiento no contiene un JSON válido.";
            return false;
        }
        catch (JsonException)
        {
            motivo = "el contenido no es JSON válido.";
            return false;
        }
    }

    private static bool InterpretarObjeto(JsonElement raiz, out RespuestaLlm? llm, out string motivo)
    {
        llm = null;
        if (raiz.ValueKind != JsonValueKind.Object || !raiz.TryGetProperty("funciones", out var funciones) || funciones.ValueKind != JsonValueKind.Array)
        {
            motivo = "el JSON no tiene el arreglo «funciones».";
            return false;
        }

        var lista = new List<FuncionLlm>();
        var sinNombre = 0;
        foreach (var f in funciones.EnumerateArray())
        {
            var nombre = f.ValueKind == JsonValueKind.Object ? Texto(f, "nombre") : null;
            if (string.IsNullOrWhiteSpace(nombre)) { sinNombre++; continue; }
            lista.Add(new FuncionLlm(Texto(f, "id"), nombre.Trim(), Texto(f, "descripcion")));
        }

        llm = new RespuestaLlm(lista, Idiomas(raiz), Cadenas(raiz, "reglas_de_negocio"), Notas(raiz), sinNombre);
        motivo = "";
        return true;
    }

    /// <summary>
    /// El razonamiento es prosa que puede contener llaves sueltas. Se prueba primero la misma limpieza que con content
    /// y, si falla, cada objeto que empiece con «{"funciones"», desde el último (el borrador final) hacia atrás,
    /// leyendo un solo valor JSON e ignorando el texto que lo siga.
    /// </summary>
    private static bool TryJsonDesdeRazonamiento(string razonamiento, out RespuestaLlm? llm)
    {
        llm = null;
        var candidatos = new List<string> { LimpiarJson(razonamiento) };
        candidatos.AddRange(InicioObjetoFunciones().Matches(razonamiento).Reverse().Select(x => razonamiento[x.Index..]));

        foreach (var candidato in candidatos)
        {
            try
            {
                var lector = new Utf8JsonReader(System.Text.Encoding.UTF8.GetBytes(candidato));
                using var doc = JsonDocument.ParseValue(ref lector);
                if (InterpretarObjeto(doc.RootElement, out llm, out _))
                    return true;
            }
            catch (JsonException)
            {
                // probar el siguiente candidato
            }
        }
        return false;
    }

    private static UsoLlm LeerUso(JsonElement raiz)
    {
        string? finish = null;
        if (raiz.TryGetProperty("choices", out var ch) && ch.ValueKind == JsonValueKind.Array && ch.GetArrayLength() > 0
            && ch[0].ValueKind == JsonValueKind.Object)
            finish = Texto(ch[0], "finish_reason");

        int? completion = null, reasoning = null;
        if (raiz.TryGetProperty("usage", out var u) && u.ValueKind == JsonValueKind.Object)
        {
            completion = Entero(u, "completion_tokens");
            reasoning = u.TryGetProperty("completion_tokens_details", out var d) && d.ValueKind == JsonValueKind.Object
                ? Entero(d, "reasoning_tokens")
                : null;
            reasoning ??= Entero(u, "reasoning_tokens");
        }
        return new UsoLlm(finish, completion, reasoning);
    }

    private static int? Entero(JsonElement e, string campo) =>
        e.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;

    [GeneratedRegex("""\{\s*"funciones"\s*:""")]
    private static partial Regex InicioObjetoFunciones();

    /// <summary>
    /// Deja solo el objeto JSON: quita un bloque ```json … ``` (aunque tenga texto antes o después) y todo lo que
    /// quede fuera de la primera «{» y la última «}». Si no hay llaves, devuelve el texto tal cual y el parseo falla
    /// (502 tras el reintento, como siempre).
    /// </summary>
    internal static string LimpiarJson(string contenido)
    {
        var t = contenido.Trim();
        var cerca = t.IndexOf("```", StringComparison.Ordinal);
        if (cerca >= 0)
        {
            var inicio = t.IndexOf('\n', cerca);
            var fin = inicio >= 0 ? t.IndexOf("```", inicio, StringComparison.Ordinal) : -1;
            if (inicio >= 0)
                t = fin >= 0 ? t[(inicio + 1)..fin] : t[(inicio + 1)..];
        }

        var abre = t.IndexOf('{');
        var cierra = t.LastIndexOf('}');
        return abre >= 0 && cierra > abre ? t[abre..(cierra + 1)] : t.Trim();
    }

    private static string? Texto(JsonElement e, string campo) =>
        e.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>
    /// "idiomas_requeridos" como objetos { "codigo": "es", "nombre": "Español" } (esquema actual) o como cadenas "es"
    /// (esquema anterior). Sin "codigo" se usa el "nombre", y el mapeo lo descarta con una advertencia si no es un código.
    /// </summary>
    private static List<string> Idiomas(JsonElement raiz) =>
        raiz.TryGetProperty("idiomas_requeridos", out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray()
                .Select(x => x.ValueKind switch
                {
                    JsonValueKind.String => x.GetString(),
                    JsonValueKind.Object => Texto(x, "codigo") is { Length: > 0 } c && c.Trim().Length > 0 ? c : Texto(x, "nombre"),
                    _ => null,
                })
                .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()).ToList()
            : new List<string>();

    /// <summary>"notas" como arreglo de cadenas (esquema actual, una por línea) o como una sola cadena (anterior).</summary>
    private static string Notas(JsonElement raiz) =>
        raiz.TryGetProperty("notas", out var v) && v.ValueKind == JsonValueKind.Array
            ? string.Join("\n", Cadenas(raiz, "notas"))
            : Texto(raiz, "notas")?.Trim() ?? "";

    private static List<string> Cadenas(JsonElement e, string campo) =>
        e.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim()).Where(x => x.Length > 0).ToList()
            : new List<string>();

    // ---------- Mapeo al contrato de /importar ----------

    /// <summary>
    /// Convierte la respuesta del LLM al contrato ImportacionFuncionesSolicitud de modo que /importar la acepte:
    /// ids saneados y únicos, longitudes dentro de los límites, estado Propuesta, idiomas con código válido.
    /// </summary>
    internal ResultadoExtraccionFunciones Mapear(Guid evaluacionId, RespuestaLlm llm, string nombreArchivo,
        int caracteresDocumento, int caracteresEnviados, bool truncado, List<string> advertencias)
    {
        if (llm.FuncionesSinNombre > 0)
            advertencias.Add($"Se omitieron {llm.FuncionesSinNombre} funciones sin nombre en la respuesta del LLM.");

        var funciones = new List<FuncionImportacionSolicitud?>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var regenerados = 0;
        foreach (var f in llm.Funciones.Take(MaxFunciones))
        {
            var id = IdNoValido().Replace(f.Id?.Trim() ?? "", "");
            if (id.Length > 50) id = id[..50];
            if (id.Length == 0 || !ids.Add(id))
            {
                regenerados++;
                var n = funciones.Count + 1;
                do { id = $"F-{n++:00}"; } while (!ids.Add(id));
            }

            var descripcion = f.Descripcion?.Trim() ?? "";

            funciones.Add(new FuncionImportacionSolicitud
            {
                Id = id,
                Nombre = Recortar(f.Nombre, MaxNombre),
                Descripcion = descripcion.Length == 0 ? null : Recortar(descripcion, MaxDescripcion),
                Estado = nameof(EstadoFuncion.Propuesta),
            });
        }
        if (llm.Funciones.Count > MaxFunciones)
            advertencias.Add($"El LLM propuso {llm.Funciones.Count} funciones; se conservaron las primeras {MaxFunciones}.");
        if (regenerados > 0)
            advertencias.Add($"Se generaron {regenerados} ids nuevos (venían vacíos, repetidos o con caracteres no válidos).");

        var idiomas = new List<string?>();
        foreach (var codigo in llm.Idiomas)
        {
            var normalizado = Formatos.NormalizarIdioma(codigo);
            if (!Formatos.CodigoIdioma().IsMatch(normalizado))
                advertencias.Add($"Se descartó el idioma «{codigo}»: no es un código válido (ej.: es, en, pt-BR).");
            else if (!idiomas.Contains(normalizado))
                idiomas.Add(normalizado);
        }

        return new ResultadoExtraccionFunciones
        {
            Importacion = new ImportacionFuncionesSolicitud
            {
                EvaluacionId = evaluacionId.ToString(),
                Funciones = funciones,
                IdiomasRequeridos = idiomas,
            },
            Fuente = FuenteDatos.ExtraidoDeDocumento,
            ReglasDeNegocio = llm.Reglas,
            Notas = llm.Notas,
            Advertencias = advertencias,
            Proveedor = NombreProveedor,
            Modelo = _opciones.Modelo,
            NombreArchivo = nombreArchivo,
            CaracteresDocumento = caracteresDocumento,
            CaracteresEnviados = caracteresEnviados,
            Truncado = truncado,
        };
    }

    private static string Recortar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..(maximo - 1)] + "…";

    [GeneratedRegex(@"[^A-Za-z0-9._-]")]
    private static partial Regex IdNoValido();
}
