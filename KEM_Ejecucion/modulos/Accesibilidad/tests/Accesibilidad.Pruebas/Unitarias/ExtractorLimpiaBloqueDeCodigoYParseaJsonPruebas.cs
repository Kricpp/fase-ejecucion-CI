using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Infraestructura.Extraccion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Accesibilidad.Pruebas.Unitarias;

/// <summary>
/// Modelos sin response_format (ExtractorLlm:UsarResponseFormatJson = false): el LLM puede envolver el JSON en un bloque
/// de código o agregar texto. Nunca se llama a Groq de verdad.
/// </summary>
public class ExtractorLimpiaBloqueDeCodigoYParseaJsonPruebas
{
    private sealed class ManejadorFalso : HttpMessageHandler
    {
        public readonly Queue<string> Contenidos = new();
        public readonly List<string> Cuerpos = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Cuerpos.Add(await request.Content!.ReadAsStringAsync(ct));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Envoltura(Contenidos.Dequeue()), Encoding.UTF8, "application/json"),
            };
        }
    }

    /// <summary>Respuesta de chat/completions con el texto del LLM en choices[0].message.content.</summary>
    private static string Envoltura(string contenidoLlm) => JsonSerializer.Serialize(new
    {
        choices = new[] { new { index = 0, message = new { role = "assistant", content = contenidoLlm } } },
    });

    private static (ExtractorFuncionesGroq, ManejadorFalso) Crear(bool usarResponseFormat)
    {
        var manejador = new ManejadorFalso();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [GroqHttpClient.ClaveConfiguracion] = "clave-de-prueba-sintetica" })
            .Build();
        var http = new HttpClient(manejador) { BaseAddress = new Uri(GroqHttpClient.UrlBase) };
        var opciones = Options.Create(new OpcionesExtractorLlm
        {
            ProveedorNombre = "Groq",
            Modelo = "openai/gpt-oss-20b",
            UsarResponseFormatJson = usarResponseFormat,
        });
        var extractor = new ExtractorFuncionesGroq(new GroqHttpClient(http, config), opciones, NullLogger<ExtractorFuncionesGroq>.Instance)
        {
            Esperar = (_, _) => Task.CompletedTask,
        };
        return (extractor, manejador);
    }

    [Fact]
    public void Bloque_json_con_cercas_se_limpia_y_se_parsea()
    {
        var ok = ExtractorFuncionesGroq.TryInterpretar(Envoltura("```json\n{\"funciones\":[]}\n```"), out var llm, out var motivo);

        Assert.True(ok, motivo);
        Assert.Empty(llm!.Funciones);
    }

    [Theory]
    [InlineData("```json\n{\"funciones\":[]}\n```", "{\"funciones\":[]}")]
    [InlineData("```\n{\"funciones\":[]}\n```", "{\"funciones\":[]}")]
    [InlineData("Aquí está el JSON:\n```json\n{\"funciones\":[]}\n```\nEspero que sirva.", "{\"funciones\":[]}")]
    [InlineData("Claro. {\"funciones\":[{\"nombre\":\"a\"}]} Fin.", "{\"funciones\":[{\"nombre\":\"a\"}]}")]
    [InlineData("  {\"funciones\":[]}  ", "{\"funciones\":[]}")]
    [InlineData("sin llaves", "sin llaves")]
    public void LimpiarJson_deja_solo_el_objeto(string contenido, string esperado) =>
        Assert.Equal(esperado, ExtractorFuncionesGroq.LimpiarJson(contenido));

    [Fact]
    public async Task Sin_response_format_no_lo_envia_refuerza_el_prompt_y_parsea_el_bloque_de_codigo()
    {
        var (extractor, manejador) = Crear(usarResponseFormat: false);
        manejador.Contenidos.Enqueue("```json\n{\"funciones\":[{\"id\":\"F01\",\"nombre\":\"Iniciar sesión\"}],\"notas\":\"\"}\n```");

        var r = await extractor.ExtraerAsync(Guid.NewGuid(), "Texto sintético.", "manual.docx", CancellationToken.None);

        Assert.Equal("Iniciar sesión", Assert.Single(r.Importacion.Funciones!)!.Nombre);
        var cuerpo = JsonNode.Parse(Assert.Single(manejador.Cuerpos))!.AsObject();
        Assert.False(cuerpo.ContainsKey("response_format"));
        Assert.Equal("openai/gpt-oss-20b", cuerpo["model"]!.GetValue<string>());
        var sistema = cuerpo["messages"]![0]!["content"]!.GetValue<string>();
        Assert.StartsWith(ExtractorFuncionesGroq.PromptSistema, sistema);
        Assert.EndsWith(ExtractorFuncionesGroq.RefuerzoSoloJson, sistema);
    }

    [Fact]
    public async Task Con_response_format_por_defecto_lo_envia_y_el_prompt_queda_igual()
    {
        var (extractor, manejador) = Crear(usarResponseFormat: true);
        manejador.Contenidos.Enqueue("{\"funciones\":[]}");

        await extractor.ExtraerAsync(Guid.NewGuid(), "Texto sintético.", "manual.docx", CancellationToken.None);

        var cuerpo = JsonNode.Parse(Assert.Single(manejador.Cuerpos))!.AsObject();
        Assert.Equal("json_object", cuerpo["response_format"]!["type"]!.GetValue<string>());
        Assert.Equal(ExtractorFuncionesGroq.PromptSistema, cuerpo["messages"]![0]!["content"]!.GetValue<string>());
        Assert.True(new OpcionesExtractorLlm().UsarResponseFormatJson);
    }

    [Fact]
    public async Task Texto_sin_JSON_tras_el_reintento_sigue_siendo_502()
    {
        var (extractor, manejador) = Crear(usarResponseFormat: false);
        manejador.Contenidos.Enqueue("No encontré funciones.");
        manejador.Contenidos.Enqueue("```json\nesto no es json\n```");

        await Assert.ThrowsAsync<RespuestaLlmInvalidaException>(() =>
            extractor.ExtraerAsync(Guid.NewGuid(), "Texto sintético.", "manual.docx", CancellationToken.None));
        Assert.Equal(2, manejador.Cuerpos.Count);
    }
}
