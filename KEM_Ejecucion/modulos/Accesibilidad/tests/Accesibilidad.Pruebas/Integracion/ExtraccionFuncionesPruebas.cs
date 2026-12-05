using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Aplicacion.Puertos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>POST /evaluaciones/{id}/funciones/extraer (vía automática del paso 2). Nunca llama a un LLM real.</summary>
public class ExtraccionFuncionesPruebas : IClassFixture<FabricaApi>
{
    private const string MimeDocx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private readonly FabricaApi _fabrica;

    public ExtraccionFuncionesPruebas(FabricaApi fabrica) => _fabrica = fabrica;

    /// <summary>Extractor conocido: registra el texto recibido y devuelve dos funciones sintéticas.</summary>
    private sealed class ExtractorConocido : IExtractorFuncionesDesdeDocumento
    {
        public string? TextoRecibido { get; private set; }

        public Task<ResultadoExtraccionFunciones> ExtraerAsync(Guid evaluacionId, string textoDocumento, string nombreArchivo, CancellationToken ct)
        {
            TextoRecibido = textoDocumento;
            return Task.FromResult(new ResultadoExtraccionFunciones
            {
                Importacion = new ImportacionFuncionesSolicitud
                {
                    EvaluacionId = evaluacionId.ToString(),
                    Funciones = new()
                    {
                        new FuncionImportacionSolicitud { Id = "F01", Nombre = "Iniciar sesión", Descripcion = "Actor: Lector registrado.", Estado = "Propuesta" },
                        new FuncionImportacionSolicitud { Id = "F02", Nombre = "Buscar libro", Estado = "Propuesta" },
                    },
                    IdiomasRequeridos = new() { "es", "en" },
                },
                ReglasDeNegocio = new[] { "Máximo tres reservas por lector." },
                Notas = "Extracción sintética de prueba.",
                Proveedor = "Falso",
                Modelo = "modelo-de-prueba",
                NombreArchivo = nombreArchivo,
            });
        }
    }

    private static MultipartFormDataContent Formulario(string fixture, string nombre, string mime)
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", fixture));
        var archivo = new ByteArrayContent(bytes);
        archivo.Headers.ContentType = new MediaTypeHeaderValue(mime);
        return new MultipartFormDataContent { { archivo, "archivo", nombre } };
    }

    private static MultipartFormDataContent FormularioTexto(string contenido, string nombre, string mime)
    {
        var archivo = new StringContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue(mime);
        return new MultipartFormDataContent { { archivo, "archivo", nombre } };
    }

    // ---------- P22 ----------

    [Fact]
    public async Task P22_Extraer_funciones_desde_docx_devuelve_200_con_contrato_importacion()
    {
        var falso = new ExtractorConocido();
        using var fabrica = _fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IExtractorFuncionesDesdeDocumento>();
            s.AddSingleton<IExtractorFuncionesDesdeDocumento>(falso);
        }));
        var c = fabrica.CreateClient();
        var id = await c.CrearEvaluacionAsync("A", "Visual");

        var r = await c.PostAsync($"/evaluaciones/{id}/funciones/extraer", Formulario("manual_sintetico.docx", "manual_sintetico.docx", MimeDocx));

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var cuerpo = await r.LeerObjetoAsync();
        var importacion = cuerpo["importacion"]!.AsObject();
        Assert.Equal(new[] { "evaluacionId", "funciones", "idiomasRequeridos" }, importacion.Select(p => p.Key));
        Assert.Equal(id.ToString(), importacion["evaluacionId"]!.GetValue<string>());
        Assert.Equal(new[] { "F01", "F02" }, importacion["funciones"]!.AsArray().Select(f => f!["id"]!.GetValue<string>()));
        Assert.Equal("ExtraidoDeDocumento", cuerpo["fuente"]!.GetValue<string>());
        Assert.Equal("Extracción sintética de prueba.", cuerpo["notas"]!.GetValue<string>());
        Assert.Equal("Máximo tres reservas por lector.", cuerpo["reglasDeNegocio"]![0]!.GetValue<string>());

        // El lector .docx real alimentó al extractor (incluida la tabla).
        Assert.Contains("Iniciar sesión | Ingreso con usuario y contraseña. | Lector registrado", falso.TextoRecibido);

        // /extraer no crea funciones…
        var antes = await c.GetFromJsonAsync<JsonObject>($"/evaluaciones/{id}");
        Assert.Empty(antes!["funciones"]!.AsArray());

        // …y la propuesta (editable) se envía al /importar existente sin cambios de contrato.
        var importar = await c.PostAsJsonAsync($"/evaluaciones/{id}/funciones/importar", importacion);
        Assert.Equal(HttpStatusCode.OK, importar.StatusCode);
        var despues = await c.GetFromJsonAsync<JsonObject>($"/evaluaciones/{id}");
        Assert.All(despues!["funciones"]!.AsArray(), f => Assert.Equal("Propuesta", f!["estado"]!.GetValue<string>()));
        Assert.Equal(2, despues["funciones"]!.AsArray().Count);
    }

    // ---------- P23 ----------

    [Fact]
    public async Task P23_Extraer_archivo_invalido_responde_400_con_ProblemDetails()
    {
        var c = _fabrica.CreateClient();
        var id = await c.CrearEvaluacionAsync("A", "Visual");

        var txt = await c.PostAsync($"/evaluaciones/{id}/funciones/extraer", FormularioTexto("Requisitos sintéticos", "requisitos.txt", "text/plain"));
        Assert.Equal(HttpStatusCode.BadRequest, txt.StatusCode);
        Assert.Equal("application/problem+json", txt.Content.Headers.ContentType!.MediaType);
        Assert.Contains(".txt", (await txt.LeerObjetoAsync())["errors"]!["archivo"]![0]!.GetValue<string>());

        var disfrazado = await c.PostAsync($"/evaluaciones/{id}/funciones/extraer", FormularioTexto("no soy un pdf", "falso.pdf", "application/pdf"));
        Assert.Equal(HttpStatusCode.BadRequest, disfrazado.StatusCode);
        Assert.Contains("firma", (await disfrazado.LeerObjetoAsync())["errors"]!["archivo"]![0]!.GetValue<string>());

        var sinArchivo = await c.PostAsync($"/evaluaciones/{id}/funciones/extraer", new MultipartFormDataContent { { new StringContent("x"), "otro" } });
        Assert.Equal(HttpStatusCode.BadRequest, sinArchivo.StatusCode);
    }

    [Fact]
    public async Task Extraer_en_evaluacion_inexistente_responde_404()
    {
        var c = _fabrica.CreateClient();
        var r = await c.PostAsync($"/evaluaciones/{Guid.NewGuid()}/funciones/extraer", Formulario("manual_sintetico.docx", "m.docx", MimeDocx));
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType!.MediaType);
    }

    // ---------- P24 ----------

    [Fact]
    public async Task P24_Extraer_con_proveedor_Nulo_responde_501()
    {
        using var fabrica = _fabrica.WithWebHostBuilder(b => b.UseSetting("ExtractorLlm:ProveedorNombre", "Nulo"));
        var c = fabrica.CreateClient();
        var id = await c.CrearEvaluacionAsync("A", "Visual");

        var r = await c.PostAsync($"/evaluaciones/{id}/funciones/extraer", Formulario("srs_sintetico.pdf", "srs_sintetico.pdf", "application/pdf"));

        Assert.Equal(HttpStatusCode.NotImplemented, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType!.MediaType);
        var pd = await r.LeerObjetoAsync();
        Assert.Equal(501, pd["status"]!.GetValue<int>());
        Assert.Contains("desactivado", pd["detail"]!.GetValue<string>());
    }

    // ---------- Swagger ----------

    [Fact]
    public async Task Swagger_documenta_multipart_archivo_y_ejemplo_de_respuesta()
    {
        using var dev = _fabrica.WithWebHostBuilder(b => b.UseEnvironment("Development"));
        var doc = await dev.CreateClient().GetFromJsonAsync<JsonObject>("/swagger/v1/swagger.json");

        var post = doc!["paths"]!["/evaluaciones/{id}/funciones/extraer"]!["post"]!;
        var esquema = post["requestBody"]!["content"]!["multipart/form-data"]!["schema"]!;
        var archivo = esquema["properties"]!["archivo"]!;
        Assert.Equal("binary", archivo["format"]!.GetValue<string>());
        Assert.Contains("10 MB", archivo["description"]!.GetValue<string>());

        var ok = post["responses"]!["200"]!["content"]!["application/json"]!;
        Assert.Equal("ExtraidoDeDocumento", ok["example"]!["fuente"]!.GetValue<string>());
        Assert.NotNull(ok["example"]!["importacion"]!["funciones"]);
        foreach (var codigo in new[] { "400", "404", "501", "502", "503" })
            Assert.NotNull(post["responses"]![codigo]);
    }
}
