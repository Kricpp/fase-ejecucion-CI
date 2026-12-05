using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Dominio;
using Accesibilidad.Infraestructura.Extraccion;
using Accesibilidad.Infraestructura.Importacion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Accesibilidad.Pruebas.Unitarias;

/// <summary>ExtractorFuncionesGroq con un HttpMessageHandler falso: nunca se llama a Groq de verdad.</summary>
public class ExtractorFuncionesGroqPruebas
{
    private const string Clave = "clave-de-prueba-sintetica";
    private static readonly Guid IdEvaluacion = Guid.Parse("3fa85f64-5717-4562-b3fc-2c963f66afa6");

    private sealed class ManejadorFalso : HttpMessageHandler
    {
        public readonly Queue<Func<HttpResponseMessage>> Respuestas = new();
        public readonly List<(HttpRequestMessage Solicitud, string Cuerpo)> Recibidas = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Recibidas.Add((request, request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct)));
            return Respuestas.Dequeue()();
        }
    }

    private static (ExtractorFuncionesGroq Extractor, ManejadorFalso Manejador, List<TimeSpan> Esperas) Crear(
        int maxCaracteres = 60_000, string? clave = Clave, Action<OpcionesExtractorLlm>? ajustar = null)
    {
        var manejador = new ManejadorFalso();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [GroqHttpClient.ClaveConfiguracion] = clave })
            .Build();
        var http = new HttpClient(manejador) { BaseAddress = new Uri(GroqHttpClient.UrlBase) };
        var opciones = Options.Create(new OpcionesExtractorLlm
        {
            ProveedorNombre = "Groq",
            Modelo = "llama-3.3-70b-versatile",
            TimeoutSegundos = 30,
            MaxCaracteresDocumento = maxCaracteres,
        });
        ajustar?.Invoke(opciones.Value);
        var esperas = new List<TimeSpan>();
        var extractor = new ExtractorFuncionesGroq(new GroqHttpClient(http, config), opciones, NullLogger<ExtractorFuncionesGroq>.Instance)
        {
            Esperar = (t, _) => { esperas.Add(t); return Task.CompletedTask; },
        };
        return (extractor, manejador, esperas);
    }

    /// <summary>Respuesta 200 de chat/completions con el JSON del LLM en choices[0].message.content.</summary>
    private static HttpResponseMessage Ok(string contenidoLlm) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new
        {
            id = "chatcmpl-sintetico",
            choices = new[] { new { index = 0, message = new { role = "assistant", content = contenidoLlm } } },
        }), Encoding.UTF8, "application/json"),
    };

    private const string RespuestaValida = """
        {
          "funciones": [
            {"id": "F01", "nombre": "Iniciar sesión", "descripcion": "Ingreso con usuario y contraseña.", "actor": "Lector registrado"},
            {"id": "F01", "nombre": "Buscar libro", "descripcion": "Búsqueda por título.", "actor": ""},
            {"id": "F 03 / x", "nombre": "Reservar ejemplar", "descripcion": null, "actor": "Lector"},
            {"id": "F04", "descripcion": "sin nombre"}
          ],
          "idiomas_requeridos": ["es", "EN", "español"],
          "reglas_de_negocio": ["Máximo tres reservas por lector."],
          "notas": "Documento sintético."
        }
        """;

    [Fact]
    public async Task Envia_prompt_modelo_temperatura_y_formato_json_al_endpoint_de_Groq()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok(RespuestaValida));

        await extractor.ExtraerAsync(IdEvaluacion, "TEXTO SINTÉTICO DEL MANUAL", "manual.docx", default);

        var (solicitud, cuerpo) = Assert.Single(manejador.Recibidas);
        Assert.Equal(HttpMethod.Post, solicitud.Method);
        Assert.Equal("https://api.groq.com/openai/v1/chat/completions", solicitud.RequestUri!.ToString());
        Assert.Equal("Bearer", solicitud.Headers.Authorization!.Scheme);
        Assert.Equal(Clave, solicitud.Headers.Authorization.Parameter);

        var json = JsonNode.Parse(cuerpo)!;
        Assert.Equal("llama-3.3-70b-versatile", json["model"]!.GetValue<string>());
        Assert.Equal(0.1, json["temperature"]!.GetValue<double>());
        Assert.Equal("json_object", json["response_format"]!["type"]!.GetValue<string>());
        var mensajes = json["messages"]!.AsArray();
        Assert.Equal("system", mensajes[0]!["role"]!.GetValue<string>());
        Assert.Equal(ExtractorFuncionesGroq.PromptSistema, mensajes[0]!["content"]!.GetValue<string>());
        Assert.StartsWith("Eres un analista de requisitos.", ExtractorFuncionesGroq.PromptSistema);
        Assert.EndsWith("7. Responde siempre en español.", ExtractorFuncionesGroq.PromptSistema);
        Assert.Contains(ExtractorFuncionesGroq.EsquemaEsperado, ExtractorFuncionesGroq.PromptSistema);
        var usuario = mensajes[1]!["content"]!.GetValue<string>();
        Assert.Equal("user", mensajes[1]!["role"]!.GetValue<string>());
        Assert.DoesNotContain(ExtractorFuncionesGroq.EsquemaEsperado, usuario); // el esquema va una sola vez, en el sistema
        Assert.Contains("TEXTO SINTÉTICO DEL MANUAL", usuario);
        Assert.DoesNotContain("manual.docx", usuario); // el nombre del archivo no sale hacia el proveedor
    }

    [Fact]
    public async Task Parsea_y_mapea_al_contrato_de_importar_con_estado_Propuesta()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok(RespuestaValida));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "texto", "manual.docx", default);

        Assert.Equal(FuenteDatos.ExtraidoDeDocumento, r.Fuente);
        Assert.Equal(IdEvaluacion.ToString(), r.Importacion.EvaluacionId);
        var funciones = r.Importacion.Funciones!.Select(f => f!).ToList();
        Assert.Equal(new[] { "Iniciar sesión", "Buscar libro", "Reservar ejemplar" }, funciones.Select(f => f.Nombre));
        Assert.All(funciones, f => Assert.Equal("Propuesta", f.Estado));
        Assert.Equal(funciones.Count, funciones.Select(f => f.Id).Distinct().Count());
        Assert.Equal("F01", funciones[0].Id);
        Assert.Equal("F03x", funciones[2].Id); // caracteres no válidos eliminados
        // El "actor" que devuelve el LLM se ignora: no entra en la descripción ni en ningún otro campo.
        Assert.Equal("Ingreso con usuario y contraseña.", funciones[0].Descripcion);
        Assert.Null(funciones[2].Descripcion);
        Assert.Equal(new[] { "es", "en" }, r.Importacion.IdiomasRequeridos);
        Assert.Equal(new[] { "Máximo tres reservas por lector." }, r.ReglasDeNegocio);
        Assert.Equal("Documento sintético.", r.Notas);
        Assert.Contains(r.Advertencias, a => a.Contains("español"));
        Assert.Contains(r.Advertencias, a => a.Contains("sin nombre"));
        Assert.Contains(r.Advertencias, a => a.Contains("ids nuevos"));
        Assert.False(r.Truncado);

        // La propuesta es aceptada tal cual por el importador real de /importar.
        var lectura = new ImportadorFuncionesJson().Validar(r.Importacion);
        Assert.True(lectura.EsValido, string.Join("; ", lectura.Errores));
    }

    [Fact]
    public async Task Trunca_el_texto_a_MaxCaracteresDocumento_y_lo_avisa()
    {
        var (extractor, manejador, _) = Crear(maxCaracteres: 1000);
        manejador.Respuestas.Enqueue(() => Ok("""{"funciones": [], "notas": ""}"""));
        var texto = new string('a', 1000) + "FINAL_QUE_NO_DEBE_ENVIARSE";

        var r = await extractor.ExtraerAsync(IdEvaluacion, texto, "srs.pdf", default);

        var usuario = JsonNode.Parse(manejador.Recibidas[0].Cuerpo)!["messages"]![1]!["content"]!.GetValue<string>();
        Assert.Contains(new string('a', 1000), usuario);
        Assert.DoesNotContain("FINAL_QUE_NO_DEBE_ENVIARSE", usuario);
        Assert.True(r.Truncado);
        Assert.Equal(1000, r.CaracteresEnviados);
        Assert.Equal(texto.Length, r.CaracteresDocumento);
        Assert.Contains(r.Advertencias, a => a.Contains("primeros 1000"));
    }

    [Fact]
    public async Task Respuesta_429_se_reintenta_una_vez_respetando_Retry_After()
    {
        var (extractor, manejador, esperas) = Crear();
        manejador.Respuestas.Enqueue(() =>
        {
            var r = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(3));
            return r;
        });
        manejador.Respuestas.Enqueue(() => Ok(RespuestaValida));

        var resultado = await extractor.ExtraerAsync(IdEvaluacion, "texto", "a.docx", default);

        Assert.Equal(2, manejador.Recibidas.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(3) }, esperas);
        Assert.Equal(3, resultado.Importacion.Funciones!.Count);
    }

    [Fact]
    public async Task Respuesta_429_dos_veces_lanza_ProveedorNoDisponible()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        manejador.Respuestas.Enqueue(() => new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        await Assert.ThrowsAsync<ProveedorLlmNoDisponibleException>(() => extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default));
        Assert.Equal(2, manejador.Recibidas.Count);
    }

    [Fact]
    public async Task Json_invalido_se_reintenta_y_luego_funciona()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok("esto no es JSON"));
        manejador.Respuestas.Enqueue(() => Ok(RespuestaValida));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default);

        Assert.Equal(2, manejador.Recibidas.Count);
        Assert.Equal(3, r.Importacion.Funciones!.Count);
    }

    [Theory]
    [InlineData("esto no es JSON")]
    [InlineData("""{"otra_cosa": []}""")]
    [InlineData("""{"funciones": "no es arreglo"}""")]
    public async Task Json_invalido_dos_veces_lanza_RespuestaLlmInvalida(string contenido)
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok(contenido));
        manejador.Respuestas.Enqueue(() => Ok(contenido));

        await Assert.ThrowsAsync<RespuestaLlmInvalidaException>(() => extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default));
        Assert.Equal(2, manejador.Recibidas.Count);
    }

    [Fact]
    public async Task Json_en_bloque_de_codigo_markdown_tambien_se_acepta()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok("```json\n" + RespuestaValida + "\n```"));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default);

        Assert.Equal(3, r.Importacion.Funciones!.Count);
    }

    [Fact]
    public async Task Lista_de_funciones_vacia_no_es_error_y_conserva_las_notas()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok("""{"funciones": [], "idiomas_requeridos": [], "reglas_de_negocio": [], "notas": "El documento no describe funciones."}"""));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "t", "a.pdf", default);

        Assert.Empty(r.Importacion.Funciones!);
        Assert.Empty(r.Importacion.IdiomasRequeridos!);
        Assert.Equal("El documento no describe funciones.", r.Notas);
    }

    [Fact]
    public async Task Timeout_dos_veces_lanza_ProveedorNoDisponible()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => throw new TaskCanceledException("timeout", new TimeoutException()));
        manejador.Respuestas.Enqueue(() => throw new TaskCanceledException("timeout", new TimeoutException()));

        var ex = await Assert.ThrowsAsync<ProveedorLlmNoDisponibleException>(() => extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default));
        Assert.Contains("30 s", ex.Message);
        Assert.Equal(2, manejador.Recibidas.Count);
    }

    [Fact]
    public async Task Sin_clave_no_llama_al_proveedor_y_lanza_ProveedorNoDisponible()
    {
        var (extractor, manejador, _) = Crear(clave: null);

        var ex = await Assert.ThrowsAsync<ProveedorLlmNoDisponibleException>(() => extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default));
        Assert.Contains("GROQ_API_KEY", ex.Message);
        Assert.Empty(manejador.Recibidas);
    }

    [Fact]
    public async Task Clave_rechazada_401_no_se_reintenta_y_no_expone_la_clave()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var ex = await Assert.ThrowsAsync<RespuestaLlmInvalidaException>(() => extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default));
        Assert.Single(manejador.Recibidas);
        Assert.DoesNotContain(Clave, ex.Message);
    }

    // ---------- Modelos de razonamiento (openai/gpt-oss-*) ----------

    /// <summary>Respuesta 200 completa, con message.content, message.reasoning, finish_reason y usage controlables.</summary>
    private static HttpResponseMessage OkRazonamiento(string? contenido, string? razonamiento, string finish, int completion, int? reasoningTokens) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                id = "chatcmpl-sintetico",
                choices = new[]
                {
                    new { index = 0, finish_reason = finish, message = new { role = "assistant", content = contenido, reasoning = razonamiento } },
                },
                usage = new
                {
                    prompt_tokens = 900,
                    completion_tokens = completion,
                    total_tokens = 900 + completion,
                    completion_tokens_details = reasoningTokens is { } r ? new { reasoning_tokens = r } : null,
                },
            }), Encoding.UTF8, "application/json"),
        };

    private static JsonObject CuerpoEnviado(ManejadorFalso m) => JsonNode.Parse(m.Recibidas[0].Cuerpo)!.AsObject();

    [Theory]
    [InlineData("low")]
    [InlineData("medium")]
    [InlineData("high")]
    public async Task Envia_reasoning_effort_cuando_la_opcion_tiene_valor(string esfuerzo)
    {
        var (extractor, manejador, _) = Crear(ajustar: o => o.EsfuerzoRazonamiento = esfuerzo);
        manejador.Respuestas.Enqueue(() => Ok(RespuestaValida));

        await extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default);

        Assert.Equal(esfuerzo, CuerpoEnviado(manejador)["reasoning_effort"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task No_envia_reasoning_effort_cuando_la_opcion_es_nula_o_vacia(string? esfuerzo)
    {
        var (extractor, manejador, _) = Crear(ajustar: o => o.EsfuerzoRazonamiento = esfuerzo);
        manejador.Respuestas.Enqueue(() => Ok(RespuestaValida));

        await extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default);

        Assert.False(CuerpoEnviado(manejador).ContainsKey("reasoning_effort"));
    }

    [Fact]
    public async Task Envia_max_completion_tokens_con_el_valor_de_la_opcion()
    {
        var (extractor, manejador, _) = Crear(ajustar: o => o.MaxTokensRespuesta = 12_345);
        manejador.Respuestas.Enqueue(() => Ok(RespuestaValida));

        await extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default);

        var cuerpo = CuerpoEnviado(manejador);
        Assert.Equal(12_345, cuerpo["max_completion_tokens"]!.GetValue<int>());
        Assert.False(cuerpo.ContainsKey("max_tokens"));
    }

    [Fact]
    public void Valores_por_defecto_de_las_opciones_de_razonamiento()
    {
        var o = new OpcionesExtractorLlm();
        Assert.Equal("low", o.EsfuerzoRazonamiento);
        Assert.Equal(8000, o.MaxTokensRespuesta);
    }

    [Fact]
    public async Task Usa_reasoning_como_fallback_cuando_content_esta_vacio_y_reasoning_tiene_JSON()
    {
        var (extractor, manejador, _) = Crear();
        const string razonamiento = """
            Necesito devolver {funciones, idiomas}. Reviso el texto: hay inicio de sesión y búsqueda.
            Borrador: {"funciones":[{"id":"F01","nombre":"Borrador viejo"}]}
            Versión final:
            ```json
            {"funciones":[{"id":"F01","nombre":"Iniciar sesión","descripcion":"","actor":"Lector"},
                          {"id":"F02","nombre":"Buscar libro","descripcion":"","actor":""}],
             "idiomas_requeridos":["es"],"reglas_de_negocio":[],"notas":""}
            ```
            Listo, lo envío.
            """;
        manejador.Respuestas.Enqueue(() => OkRazonamiento("", razonamiento, "stop", 900, 850));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default);

        Assert.Single(manejador.Recibidas); // no hizo falta reintentar
        Assert.Equal(new[] { "Iniciar sesión", "Buscar libro" }, r.Importacion.Funciones!.Select(f => f!.Nombre));
        Assert.Equal(new[] { "es" }, r.Importacion.IdiomasRequeridos);
    }

    [Fact]
    public async Task Reasoning_con_llaves_sueltas_usa_el_ultimo_objeto_funciones()
    {
        var (extractor, manejador, _) = Crear();
        const string razonamiento =
            "El esquema pide {funciones}. Primer intento {\"funciones\":[{\"nombre\":\"Viejo\"}]} no, corrijo. " +
            "Final: {\"funciones\":[{\"id\":\"F01\",\"nombre\":\"Descargar reporte\"}]} y {nada más}.";
        manejador.Respuestas.Enqueue(() => OkRazonamiento(null, razonamiento, "stop", 500, 480));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default);

        Assert.Equal("Descargar reporte", Assert.Single(r.Importacion.Funciones!)!.Nombre);
    }

    [Fact]
    public async Task Detail_del_502_incluye_finish_reason_contadores_y_pista()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => OkRazonamiento("", "Pienso en las funciones del sistema...", "length", 8000, 7990));
        manejador.Respuestas.Enqueue(() => OkRazonamiento(null, "Sigo pensando sin terminar", "length", 8000, 8000));

        var ex = await Assert.ThrowsAsync<RespuestaLlmInvalidaException>(() => extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default));

        Assert.Equal(2, manejador.Recibidas.Count);
        Assert.Contains("finish_reason=length", ex.Message);
        Assert.Contains("completion_tokens=8000", ex.Message);
        Assert.Contains("reasoning_tokens=8000", ex.Message);
        Assert.Contains("aumenta MaxTokensRespuesta", ex.Message);
        Assert.Contains("baja EsfuerzoRazonamiento a low", ex.Message);
        Assert.DoesNotContain("Sigo pensando", ex.Message); // nunca el contenido del razonamiento
    }

    [Fact]
    public async Task Detail_del_502_sin_reasoning_tokens_no_inventa_el_contador()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => OkRazonamiento("", null, "stop", 0, null));
        manejador.Respuestas.Enqueue(() => OkRazonamiento("", null, "stop", 0, null));

        var ex = await Assert.ThrowsAsync<RespuestaLlmInvalidaException>(() => extractor.ExtraerAsync(IdEvaluacion, "t", "a.docx", default));

        Assert.Contains("el mensaje del LLM está vacío", ex.Message);
        Assert.Contains("finish_reason=stop", ex.Message);
        Assert.Contains("completion_tokens=0", ex.Message);
        Assert.DoesNotContain("reasoning_tokens", ex.Message.Replace("reasoning_tokens alto", ""));
    }

    // ---------- Sin página fuente ----------

    /// <summary>"página", "pagina", "pág", "pag." o "page" como palabra o prefijo (paginaFuente, pagina_fuente, pages).</summary>
    private static readonly System.Text.RegularExpressions.Regex ReferenciaPagina = new(
        @"p[aá]g(ina|\.|)|page|fuente_?p|pagina_?fuente",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task El_prompt_no_pide_al_LLM_referenciar_paginas(bool usarResponseFormatJson)
    {
        var (extractor, manejador, _) = Crear(ajustar: o => o.UsarResponseFormatJson = usarResponseFormatJson);
        manejador.Respuestas.Enqueue(() => Ok(RespuestaValida));

        await extractor.ExtraerAsync(IdEvaluacion, "TEXTO SINTÉTICO DEL MANUAL", "manual.docx", default);

        // Instrucciones = mensaje de sistema + mensaje de usuario sin el texto del documento.
        var mensajes = JsonNode.Parse(manejador.Recibidas.Single().Cuerpo)!["messages"]!.AsArray()
            .Select(m => m!["content"]!.GetValue<string>().Replace("TEXTO SINTÉTICO DEL MANUAL", "")).ToList();
        Assert.All(mensajes, m => Assert.DoesNotMatch(ReferenciaPagina, m));
        Assert.DoesNotMatch(ReferenciaPagina, ExtractorFuncionesGroq.PromptSistema);
        Assert.DoesNotMatch(ReferenciaPagina, ExtractorFuncionesGroq.RefuerzoSoloJson);
        Assert.DoesNotMatch(ReferenciaPagina, ExtractorFuncionesGroq.EsquemaEsperado);
        var campos = JsonNode.Parse(ExtractorFuncionesGroq.EsquemaEsperado)!["funciones"]![0]!.AsObject().Select(p => p.Key);
        Assert.Equal(["id", "nombre", "descripcion"], campos);
    }

    [Fact]
    public async Task Si_el_LLM_devuelve_pagina_fuente_el_parser_lo_ignora_sin_fallar()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok("""
            { "funciones": [
                {"id": "F01", "nombre": "Iniciar sesión", "descripcion": "Ingreso.", "pagina_fuente": "pág. 7", "paginaFuente": "7"},
                {"id": "F02", "nombre": "Buscar libro", "pagina_fuente": 12}
              ],
              "idiomas_requeridos": ["es"], "reglas_de_negocio": [], "notas": "" }
            """));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "texto", "manual.docx", default);

        var funciones = r.Importacion.Funciones!.Select(f => f!).ToList();
        Assert.Equal(["Iniciar sesión", "Buscar libro"], funciones.Select(f => f.Nombre));
        Assert.All(funciones, f => Assert.Null(f.PaginaFuente));
        Assert.DoesNotContain("7", JsonSerializer.Serialize(r.Importacion, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        }).Replace(IdEvaluacion.ToString(), ""));
        Assert.Empty(r.Advertencias);
    }

    // ---------- Esquema actual: idiomas como objetos y notas como lista ----------

    [Fact]
    public void El_prompt_de_sistema_trae_el_esquema_y_las_siete_reglas()
    {
        var prompt = ExtractorFuncionesGroq.PromptSistema;

        Assert.Contains("Extrae únicamente lo que el documento describe explícitamente.", prompt);
        Assert.Contains("Devuelve SOLO un objeto JSON válido, sin texto adicional ni bloques de código", prompt);
        for (var i = 1; i <= 7; i++) Assert.Contains($"\n{i}. ", prompt);
        Assert.Contains("Para \"codigo\" usa el código ISO 639-1 (es, en, pt, fr).", prompt);
        var esquema = JsonNode.Parse(ExtractorFuncionesGroq.EsquemaEsperado)!.AsObject();
        Assert.Equal(["funciones", "idiomas_requeridos", "notas"], esquema.Select(p => p.Key));
        Assert.Equal(["codigo", "nombre"], esquema["idiomas_requeridos"]![0]!.AsObject().Select(p => p.Key));
        Assert.IsType<JsonArray>(esquema["notas"]);
    }

    [Fact]
    public async Task Parsea_idiomas_como_objetos_y_notas_como_lista()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok("""
            {
              "funciones": [ {"id": "F01", "nombre": "Iniciar sesión", "descripcion": "Ingreso al sistema.", "actor": "Usuario"} ],
              "idiomas_requeridos": [ {"codigo": "es", "nombre": "Español"}, {"codigo": "EN", "nombre": "Inglés"}, {"nombre": "Portugués"} ],
              "notas": ["No se indica el idioma por defecto.", "El rol «Supervisor» no se describe."]
            }
            """));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "texto", "manual.docx", default);

        Assert.Equal(["es", "en"], r.Importacion.IdiomasRequeridos);
        Assert.Contains(r.Advertencias, a => a.Contains("Portugués")); // sin código: se descarta con aviso, no se inventa
        Assert.Equal("No se indica el idioma por defecto.\nEl rol «Supervisor» no se describe.", r.Notas);
        Assert.Empty(r.ReglasDeNegocio);
        Assert.Equal("Ingreso al sistema.", r.Importacion.Funciones!.Single()!.Descripcion);
    }

    [Fact]
    public async Task Sin_idiomas_devuelve_lista_vacia_y_conserva_la_nota()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok("""
            { "funciones": [], "idiomas_requeridos": [], "notas": ["El documento no menciona idiomas."] }
            """));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "texto", "manual.docx", default);

        Assert.Empty(r.Importacion.IdiomasRequeridos!);
        Assert.Equal("El documento no menciona idiomas.", r.Notas);
    }

    // ---------- Sin "actor" ----------

    [Fact]
    public void El_prompt_no_menciona_actor_y_conserva_las_reglas_de_nombre_ids_y_duplicados()
    {
        var prompt = ExtractorFuncionesGroq.PromptSistema;

        Assert.DoesNotContain("actor", prompt, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("6 palabras como máximo", prompt);
        Assert.Contains("No inventes funciones", prompt);
        Assert.Contains("Une las funciones duplicadas", prompt);
        Assert.Contains("ids correlativos: F01, F02, F03", prompt);
        Assert.Contains("\"descripcion\": \"Permite al usuario acceder con su correo y contraseña\"", prompt);
    }

    [Fact]
    public async Task Si_el_LLM_devuelve_actor_se_ignora_y_no_aparece_en_la_propuesta()
    {
        var (extractor, manejador, _) = Crear();
        manejador.Respuestas.Enqueue(() => Ok("""
            { "funciones": [ {"id": "F01", "nombre": "Iniciar sesión", "descripcion": "Permite acceder.", "actor": "Administrador sintético"},
                             {"id": "F02", "nombre": "Cerrar sesión", "actor": "Usuario"} ],
              "idiomas_requeridos": [], "notas": [] }
            """));

        var r = await extractor.ExtraerAsync(IdEvaluacion, "texto", "manual.docx", default);

        var json = JsonSerializer.Serialize(r, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("Administrador sintético", json);
        Assert.DoesNotContain("actor", json, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["Permite acceder.", null], r.Importacion.Funciones!.Select(f => f!.Descripcion));
    }
}
