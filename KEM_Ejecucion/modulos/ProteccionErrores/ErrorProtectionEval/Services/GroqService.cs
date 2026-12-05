using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace ErrorProtectionEval.Services;

public class GroqOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "openai/gpt-oss-120b";
    public string Endpoint { get; set; } = "https://api.groq.com/openai/v1/chat/completions";
    public double Temperature { get; set; } = 0.2;
    public int MaxTokens { get; set; } = 16000;
    /// <summary>Solo para modelos de razonamiento (gpt-oss, qwen3): "low" | "medium" | "high". Vacío = no se envía.</summary>
    public string? ReasoningEffort { get; set; }
    /// <summary>Máximo de caracteres del documento que se envían al modelo (control de tokens/límites de Groq).</summary>
    public int MaxInputChars { get; set; } = 30000;
    /// <summary>Tiempo máximo de espera de la respuesta de Groq.</summary>
    public int TimeoutSeconds { get; set; } = 180;
}

public record HtaItem(string TareaId, string Tarea, string PasoId, string Accion);
public record HeaItem(string Id, string PasoId, string Codigo, string Error, string Consecuencia, string Mecanismo);
public record CadenaItem(string Id, string? OrigenId, List<string> DerivadoIds, string? PuntoRecuperacion);
public record MatrizGenerada(List<HtaItem> Hta, List<HeaItem> Hea, List<CadenaItem> Cadenas, bool Truncado, int CaracteresEnviados)
{
    /// <summary>Correcciones aplicadas al validar las referencias cruzadas del JSON.</summary>
    public List<string> Advertencias { get; init; } = [];
}

/// <summary>Tipos de fallo del proveedor, para que el endpoint responda con el HTTP adecuado.</summary>
public enum GroqFallo { Configuracion, ApiKey, RateLimit, Modelo, Timeout, Conexion, Proveedor, Longitud, Formato }

public class GroqException(string message, GroqFallo tipo) : Exception(message)
{
    public GroqFallo Tipo { get; } = tipo;
}

/// <summary>Llama a la API de Groq (compatible con OpenAI) para generar HTA + HEA + cadenas (SHERPA).</summary>
public class GroqService(HttpClient http, IOptions<GroqOptions> options, ILogger<GroqService> log)
{
    private readonly GroqOptions _opt = options.Value;

    public static readonly HashSet<string> CodigosValidos =
        ["A1", "A2", "A3", "A4", "A5", "C1", "C2", "C3", "R1", "R2", "S1", "S2", "T1", "T2", "X1", "X2"];
    public static readonly HashSet<string> MecanismosValidos = ["skill", "rule", "knowledge"];

    public const string PromptDefault = """
Eres un analista de errores humanos especializado en la taxonomía SHERPA (Embrey 1986). Tu tarea es aplicar el proceso completo de Human Error Analysis (HEA) a la documentación de un sistema de software que recibirás.

TAXONOMÍA SHERPA — Modos de error externo:

ACCIÓN (A):
- A1: Operación en objeto equivocado (ej: clic en botón incorrecto)
- A2: Operación ejecutada incorrectamente (ej: dato ingresado con formato erróneo)
- A3: Operación fuera de secuencia (ej: guardar antes de completar campos obligatorios)
- A4: Operación a destiempo — muy pronto o muy tarde (ej: enviar formulario antes de que cargue)
- A5: Operación omitida (ej: no confirmar una acción requerida)

COMPROBACIÓN (C):
- C1: Comprobación omitida (ej: no revisar datos antes de enviar)
- C2: Comprobación incompleta (ej: verificar solo algunos campos)
- C3: Comprobación en momento incorrecto (ej: validar después de enviar)

RECUPERACIÓN (R):
- R1: Información no obtenida (ej: no leer mensaje de error)
- R2: Información obtenida incorrectamente (ej: malinterpretar un mensaje del sistema)

SELECCIÓN (S):
- S1: Selección omitida (ej: no elegir una opción requerida en un dropdown)
- S2: Selección incorrecta (ej: elegir la opción equivocada)

TRANSFERENCIA (T):
- T1: Información no comunicada (ej: no ingresar un dato requerido)
- T2: Información comunicada incorrectamente (ej: copiar mal un código)

EXTRAORDINARIO (X):
- X1: Paso no ejecutado (ej: saltar una pantalla del wizard)
- X2: Paso ejecutado fuera de la tarea (ej: explorar menús no relacionados)

CLASIFICACIÓN SRK del mecanismo psicológico (Rasmussen 1983):
- skill: error en acciones automáticas/rutinarias (deslices, lapsus)
- rule: error al aplicar una regla conocida al caso equivocado
- knowledge: error al resolver un problema nuevo sin regla clara

PROCESO QUE DEBES SEGUIR:

PASO 1 — HTA (Hierarchical Task Analysis):
Descompón las funciones del sistema documentado en tareas principales. Cada tarea se divide en pasos secuenciales que el usuario ejecuta. Usa IDs: T1, T2... para tareas; T1-P1, T1-P2... para pasos.

PASO 2 — HEA (Human Error Analysis):
Para CADA paso de la HTA, identifica los errores humanos posibles. Para cada error:
- Asigna un ID único: E001, E002, E003...
- Clasifícalo con un código SHERPA (A1-A5, C1-C3, R1-R2, S1-S2, T1-T2, X1-X2)
- Describe el error específico para ESE paso y ESE sistema
- Describe la consecuencia concreta del error
- Clasifica el mecanismo psicológico (skill/rule/knowledge)

PASO 3 — Cadenas de error:
Para cada error, determina:
- Si es un error primario (origenId = null) o derivado de otro error
- Qué errores se derivan si éste no se detecta (derivadoIds)
- En qué paso se puede detectar/recuperar (puntoRecuperacion)
- Si una cadena ya tiene 3+ eslabones, corta ahí (regla de corte)
- No duplicar: un error derivado se registra una sola vez

REGLAS IMPORTANTES:
- Genera entre 10 y 30 errores como mínimo, según la complejidad del sistema
- Cada tarea debe tener al menos 2-3 errores
- Usa TODOS los tipos de código SHERPA que apliquen, no solo A1 y A5
- Las consecuencias deben ser específicas al sistema, no genéricas
- Al menos 30% de errores deben formar parte de cadenas
- Los mecanismos deben estar balanceados (no todo "skill")

FORMATO DE SALIDA — JSON estricto, sin texto adicional:

{
  "hta": [
    {
      "tareaId": "T1",
      "tarea": "Nombre descriptivo de la tarea",
      "pasoId": "T1-P1",
      "accion": "Descripción específica de lo que hace el usuario en este paso"
    }
  ],
  "hea": [
    {
      "id": "E001",
      "pasoId": "T1-P1",
      "codigo": "A2",
      "error": "Descripción del error específico",
      "consecuencia": "Qué pasa concretamente si ocurre este error",
      "mecanismo": "skill"
    }
  ],
  "cadenas": [
    {
      "id": "E001",
      "origenId": null,
      "derivadoIds": ["E003"],
      "puntoRecuperacion": "T1-P4"
    }
  ]
}

VALIDACIONES del JSON:
- Todo "pasoId" en hea debe existir en hta
- Todo "id" en cadenas debe existir en hea
- Todo "origenId" (si no es null) debe existir en hea
- Todo ID en "derivadoIds" debe existir en hea
- Todo "puntoRecuperacion" debe ser un pasoId que existe en hta
- Los códigos SHERPA solo pueden ser: A1,A2,A3,A4,A5,C1,C2,C3,R1,R2,S1,S2,T1,T2,X1,X2
- Los mecanismos solo pueden ser: skill, rule, knowledge
""";

    public async Task<MatrizGenerada> GenerarMatrizAsync(string textoDocumento, string? prompt, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_opt.ApiKey))
            throw new GroqException("No hay API key de Groq configurada (Groq:ApiKey en appsettings.json).", GroqFallo.Configuracion);

        var systemPrompt = string.IsNullOrWhiteSpace(prompt) ? PromptDefault : prompt.Trim();
        // El modo json_object de Groq exige que el prompt mencione "JSON".
        if (!systemPrompt.Contains("json", StringComparison.OrdinalIgnoreCase))
            systemPrompt += "\n\nResponde exclusivamente en formato JSON con las claves \"hta\", \"hea\" y \"cadenas\".";

        var truncado = textoDocumento.Length > _opt.MaxInputChars;
        var texto = truncado ? textoDocumento[.._opt.MaxInputChars] : textoDocumento;

        var body = new Dictionary<string, object>
        {
            ["model"] = _opt.Model,
            ["temperature"] = _opt.Temperature,
            ["max_tokens"] = _opt.MaxTokens,
            ["messages"] = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = texto }
            },
            ["response_format"] = new { type = "json_object" }
        };
        if (!string.IsNullOrWhiteSpace(_opt.ReasoningEffort))
            body["reasoning_effort"] = _opt.ReasoningEffort;

        using var req = new HttpRequestMessage(HttpMethod.Post, _opt.Endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _opt.ApiKey);

        // Timeout propio (mín. 120 s) enlazado con la cancelación de la petición del navegador.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(120, _opt.TimeoutSeconds)));

        HttpResponseMessage resp;
        string raw;
        try
        {
            resp = await http.SendAsync(req, cts.Token);
            raw = await resp.Content.ReadAsStringAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new GroqException($"La generación tardó más de {Math.Max(120, _opt.TimeoutSeconds)} s. Intente con un documento más corto.", GroqFallo.Timeout);
        }
        catch (HttpRequestException ex)
        {
            throw new GroqException($"No se pudo conectar con Groq: {ex.Message}", GroqFallo.Conexion);
        }

        if (!resp.IsSuccessStatusCode)
        {
            var detalle = ExtraerMensajeError(raw);
            log.LogWarning("Groq respondió {Status}: {Body}", (int)resp.StatusCode, raw);
            throw resp.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                    new GroqException($"El proveedor rechazó la clave ({(int)resp.StatusCode}). Verifique Groq:ApiKey.", GroqFallo.ApiKey),
                HttpStatusCode.TooManyRequests =>
                    new GroqException($"Límite de solicitudes de Groq alcanzado. Espere unos segundos e intente de nuevo. ({detalle})", GroqFallo.RateLimit),
                HttpStatusCode.RequestEntityTooLarge =>
                    new GroqException($"La solicitud excede el límite de tokens de Groq. Reduzca el documento o Groq:MaxTokens. ({detalle})", GroqFallo.RateLimit),
                HttpStatusCode.NotFound =>
                    new GroqException($"El modelo '{_opt.Model}' no existe en Groq o no está disponible para esta clave. Verifique Groq:Model.", GroqFallo.Modelo),
                HttpStatusCode.BadRequest when detalle.Contains("json", StringComparison.OrdinalIgnoreCase) =>
                    new GroqException($"El modelo no logró producir un JSON válido. Intente de nuevo o simplifique el prompt. ({detalle})", GroqFallo.Formato),
                _ => new GroqException($"Error del proveedor LLM: HTTP {(int)resp.StatusCode}. {detalle}", GroqFallo.Proveedor)
            };
        }

        string content;
        string? finishReason;
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var choice = doc.RootElement.GetProperty("choices")[0];
            content = choice.GetProperty("message").GetProperty("content").GetString() ?? "";
            finishReason = choice.TryGetProperty("finish_reason", out var fr) ? fr.GetString() : null;
            if (doc.RootElement.TryGetProperty("usage", out var u))
                log.LogInformation("Groq usage: {Usage}", u.GetRawText());
        }
        catch (Exception ex)
        {
            throw new GroqException($"Respuesta de Groq con formato inesperado: {ex.Message}", GroqFallo.Formato);
        }

        if (finishReason == "length")
            throw new GroqException("La respuesta del modelo se cortó por longitud. Use un documento más corto o aumente Groq:MaxTokens.", GroqFallo.Longitud);

        var matriz = ValidarYNormalizar(ParsearMatriz(content));
        return matriz with { Truncado = truncado, CaracteresEnviados = texto.Length };
    }

    // ---------- Limpieza y parseo tolerante del JSON devuelto por el LLM ----------

    /// <summary>Quita bloques ```json … ```, texto de razonamiento previo y cualquier cosa fuera del objeto JSON.</summary>
    public static string LimpiarContenido(string content)
    {
        var s = content.Trim();
        if (s.StartsWith("```"))
        {
            var nl = s.IndexOf('\n');
            s = nl >= 0 ? s[(nl + 1)..] : s[3..];
            if (s.TrimEnd().EndsWith("```")) s = s.TrimEnd()[..^3];
        }
        // Razonamiento tipo <think>…</think> o texto antes/después: quedarse con el objeto JSON.
        var cierreThink = s.LastIndexOf("</think>", StringComparison.OrdinalIgnoreCase);
        if (cierreThink >= 0) s = s[(cierreThink + 8)..];
        var ini = s.IndexOf('{');
        var fin = s.LastIndexOf('}');
        if (ini < 0 || fin <= ini) throw new GroqException("El modelo no devolvió un objeto JSON.", GroqFallo.Formato);
        return s[ini..(fin + 1)];
    }

    public static MatrizGenerada ParsearMatriz(string content)
    {
        var json = LimpiarContenido(content);

        JsonDocument doc;
        try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }); }
        catch (JsonException ex) { throw new GroqException($"El JSON del modelo no es válido: {ex.Message}", GroqFallo.Formato); }

        using (doc)
        {
            var root = doc.RootElement;
            // Algunos modelos envuelven la respuesta: { "matriz": { "hta": … } }
            if (!TryProp(root, out _, "hta", "hea"))
                foreach (var p in root.EnumerateObject())
                    if (p.Value.ValueKind == JsonValueKind.Object && TryProp(p.Value, out _, "hta", "hea")) { root = p.Value; break; }

            var hta = new List<HtaItem>();
            var hea = new List<HeaItem>();
            var cadenas = new List<CadenaItem>();

            foreach (var it in Arr(root, "hta"))
                hta.Add(new HtaItem(Str(it, "tareaId", "tarea_id") ?? "", Str(it, "tarea") ?? "",
                                    Str(it, "pasoId", "paso_id", "paso") ?? "", Str(it, "accion", "acción", "descripcion") ?? ""));

            var n = 0;
            foreach (var it in Arr(root, "hea"))
            {
                n++;
                var id = Str(it, "id", "errorId") ?? $"E{n:000}";
                hea.Add(new HeaItem(id.Trim(), (Str(it, "pasoId", "paso_id", "paso") ?? "").Trim(),
                    (Str(it, "codigo", "código", "codigoSherpa") ?? "").ToUpperInvariant().Trim(),
                    Str(it, "error", "descripcion", "descripción") ?? "",
                    Str(it, "consecuencia") ?? "",
                    NormalizarMecanismo(Str(it, "mecanismo"))));
            }

            foreach (var it in Arr(root, "cadenas"))
            {
                var id = Str(it, "id", "errorId");
                if (string.IsNullOrWhiteSpace(id)) continue;
                cadenas.Add(new CadenaItem(id.Trim(), NullIfEmpty(Str(it, "origenId", "origen")),
                    StrList(it, "derivadoIds", "derivados", "derivadoId"),
                    NullIfEmpty(Str(it, "puntoRecuperacion", "punto_recuperacion"))));
            }

            if (hta.Count == 0 && hea.Count == 0)
                throw new GroqException("El modelo devolvió una matriz vacía. Revise el documento o el prompt.", GroqFallo.Formato);

            return new MatrizGenerada(hta, hea, cadenas, false, 0);
        }
    }

    // ---------- Validación de referencias cruzadas ----------

    /// <summary>
    /// Aplica las VALIDACIONES del prompt: elimina referencias rotas, normaliza códigos/mecanismos,
    /// completa el origen de los derivados y reporta cada corrección como advertencia.
    /// </summary>
    public static MatrizGenerada ValidarYNormalizar(MatrizGenerada m)
    {
        var adv = new List<string>();

        // HTA: pasos con ID, sin duplicados
        var hta = new List<HtaItem>();
        var pasoIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var h in m.Hta)
        {
            if (string.IsNullOrWhiteSpace(h.PasoId)) { adv.Add($"Se descartó un paso HTA sin pasoId (“{Recortar(h.Accion)}”)."); continue; }
            if (!pasoIds.Add(h.PasoId)) { adv.Add($"Paso {h.PasoId} duplicado en la HTA; se conservó el primero."); continue; }
            hta.Add(h with { PasoId = h.PasoId.Trim(), TareaId = h.TareaId.Trim() });
        }

        // HEA: IDs únicos, códigos y mecanismos válidos, pasoId existente
        var hea = new List<HeaItem>();
        var errorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sinPaso = new List<string>();
        foreach (var e in m.Hea)
        {
            var id = e.Id;
            if (!errorIds.Add(id))
            {
                var k = 2;
                while (!errorIds.Add($"{e.Id}-{k}")) k++;
                id = $"{e.Id}-{k}";
                adv.Add($"ID de error duplicado {e.Id}; se renombró a {id}.");
            }
            if (!CodigosValidos.Contains(e.Codigo)) adv.Add($"{id}: código SHERPA “{e.Codigo}” no válido; revíselo en la matriz.");
            if (!MecanismosValidos.Contains(e.Mecanismo)) adv.Add($"{id}: mecanismo “{e.Mecanismo}” no válido (skill/rule/knowledge); revíselo.");
            if (!pasoIds.Contains(e.PasoId)) sinPaso.Add($"{id}→{e.PasoId}");
            hea.Add(e with { Id = id });
        }
        if (sinPaso.Count > 0)
            adv.Add($"{sinPaso.Count} error(es) apuntan a un paso que no existe en la HTA: {string.Join(", ", sinPaso.Take(8))}{(sinPaso.Count > 8 ? "…" : "")}.");

        // Cadenas: solo IDs existentes; origen/derivados/puntos de recuperación válidos
        var cadenas = new Dictionary<string, CadenaItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in m.Cadenas)
        {
            if (!errorIds.Contains(c.Id)) { adv.Add($"Cadena descartada: el error {c.Id} no existe en la HEA."); continue; }
            if (cadenas.ContainsKey(c.Id)) { adv.Add($"Cadena duplicada para {c.Id}; se conservó la primera."); continue; }

            var origen = c.OrigenId;
            if (origen is not null && (!errorIds.Contains(origen) || origen.Equals(c.Id, StringComparison.OrdinalIgnoreCase)))
            { adv.Add($"{c.Id}: origen “{origen}” no existe en la HEA; se dejó como error primario."); origen = null; }

            var derivados = new List<string>();
            foreach (var d in c.DerivadoIds)
            {
                if (d.Equals(c.Id, StringComparison.OrdinalIgnoreCase)) continue;
                if (errorIds.Contains(d)) derivados.Add(d);
                else adv.Add($"{c.Id}: derivado “{d}” no existe en la HEA; se eliminó del enlace.");
            }

            var punto = c.PuntoRecuperacion;
            if (punto is not null && !pasoIds.Contains(punto))
            { adv.Add($"{c.Id}: punto de recuperación “{punto}” no existe en la HTA; se dejó vacío."); punto = null; }

            cadenas[c.Id] = new CadenaItem(c.Id, origen, derivados, punto);
        }

        // Consistencia bidireccional: si A deriva en B y B no tiene origen, B.origen = A
        foreach (var c in cadenas.Values.ToList())
            foreach (var d in c.DerivadoIds)
            {
                if (cadenas.TryGetValue(d, out var hija))
                {
                    if (hija.OrigenId is null) cadenas[d] = hija with { OrigenId = c.Id };
                }
                else cadenas[d] = new CadenaItem(d, c.Id, [], null);
            }

        return new MatrizGenerada(hta, hea, cadenas.Values.ToList(), m.Truncado, m.CaracteresEnviados) { Advertencias = adv };
    }

    private static string Recortar(string s) => s.Length > 40 ? s[..40] + "…" : s;

    private static string NormalizarMecanismo(string? m)
    {
        var v = (m ?? "").Trim().ToLowerInvariant();
        if (v.StartsWith("skill") || v.Contains("habilidad")) return "skill";
        if (v.StartsWith("rule") || v.Contains("regla")) return "rule";
        if (v.StartsWith("knowledge") || v.Contains("conocimiento")) return "knowledge";
        return v;
    }

    private static string? NullIfEmpty(string? s)
        => string.IsNullOrWhiteSpace(s) || s.Equals("null", StringComparison.OrdinalIgnoreCase) || s == "-" ? null : s.Trim();

    private static IEnumerable<JsonElement> Arr(JsonElement obj, string name)
        => TryProp(obj, out var v, name) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList()
            : [];

    private static bool TryProp(JsonElement obj, out JsonElement value, params string[] names)
    {
        if (obj.ValueKind == JsonValueKind.Object)
            foreach (var p in obj.EnumerateObject())
                if (names.Any(n => string.Equals(n, p.Name, StringComparison.OrdinalIgnoreCase)))
                { value = p.Value; return true; }
        value = default;
        return false;
    }

    private static string? Str(JsonElement obj, params string[] names)
    {
        if (!TryProp(obj, out var v, names)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => v.GetRawText(),
            JsonValueKind.Array => string.Join(", ", v.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText())),
            _ => null
        };
    }

    private static List<string> StrList(JsonElement obj, params string[] names)
    {
        if (!TryProp(obj, out var v, names)) return [];
        IEnumerable<string?> items = v.ValueKind switch
        {
            JsonValueKind.Array => v.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText()),
            JsonValueKind.String => (v.GetString() ?? "").Split(',', ';'),
            _ => []
        };
        return items.Select(NullIfEmpty).Where(x => x is not null).Select(x => x!).Distinct().ToList();
    }

    private static string ExtraerMensajeError(string raw)
    {
        try
        {
            using var d = JsonDocument.Parse(raw);
            if (d.RootElement.TryGetProperty("error", out var e) && e.TryGetProperty("message", out var m))
                return m.GetString() ?? raw;
        }
        catch { /* no JSON */ }
        return raw.Length > 300 ? raw[..300] : raw;
    }
}
