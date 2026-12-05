using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Web.Servicios;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>
/// Cliente tipado de la Web para la vía automática del paso 2 (mismo patrón que ClienteWebPruebas):
/// extraer → editar → importar, y errores del extractor como ProblemDetails. Nunca llama a un LLM real.
/// </summary>
public class ClienteWebExtraccionPruebas : IClassFixture<FabricaApi>
{
    private const string MimeDocx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private static readonly byte[] Docx = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "manual_sintetico.docx"));
    private readonly FabricaApi _fabrica;

    public ClienteWebExtraccionPruebas(FabricaApi fabrica) => _fabrica = fabrica;

    private sealed class ExtractorConocido : IExtractorFuncionesDesdeDocumento
    {
        public Task<ResultadoExtraccionFunciones> ExtraerAsync(Guid evaluacionId, string textoDocumento, string nombreArchivo, CancellationToken ct) =>
            Task.FromResult(new ResultadoExtraccionFunciones
            {
                Importacion = new ImportacionFuncionesSolicitud
                {
                    EvaluacionId = evaluacionId.ToString(),
                    Funciones = new()
                    {
                        new FuncionImportacionSolicitud { Id = "F01", Nombre = "Iniciar sesión", Estado = "Propuesta" },
                        new FuncionImportacionSolicitud { Id = "F02", Nombre = "Buscar libro", Estado = "Propuesta" },
                    },
                    IdiomasRequeridos = new() { "es", "en" },
                },
                Notas = "Sintético.",
                Advertencias = new[] { "Aviso sintético." },
                Proveedor = "Falso",
                Modelo = "modelo-de-prueba",
                NombreArchivo = nombreArchivo,
                CaracteresDocumento = textoDocumento.Length,
                CaracteresEnviados = textoDocumento.Length,
            });
    }

    [Fact]
    public async Task Extraer_editar_e_importar_con_el_cliente_tipado()
    {
        using var fabrica = _fabrica.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IExtractorFuncionesDesdeDocumento>();
            s.AddSingleton<IExtractorFuncionesDesdeDocumento, ExtractorConocido>();
        }));
        var api = new AccesibilidadClient(fabrica.CreateClient());
        var id = (await api.CrearEvaluacionAsync(new CrearEvaluacionSolicitud
        {
            Sistema = "Sistema sintético", NivelObjetivo = "Medio", PerfilesEvaluados = new() { "Visual" },
        })).Valor!.Id;

        var extraccion = await api.ExtraerFuncionesAsync(id, Docx, "manual_sintetico.docx", MimeDocx);

        Assert.True(extraccion.Exito, extraccion.Problema?.Title);
        var propuesta = extraccion.Valor!;
        Assert.Equal("ExtraidoDeDocumento", propuesta.Fuente);
        Assert.Equal("manual_sintetico.docx", propuesta.NombreArchivo);
        Assert.Equal(new[] { "Aviso sintético." }, propuesta.Advertencias);
        Assert.True(propuesta.CaracteresDocumento > 0);
        Assert.Equal(new[] { "F01", "F02" }, propuesta.Importacion.Funciones.Select(f => f.Id));

        // El evaluador edita: quita F02 y renombra F01; luego importa con el /importar existente.
        propuesta.Importacion.Funciones.RemoveAt(1);
        propuesta.Importacion.Funciones[0].Nombre = "Iniciar sesión (editada)";
        var importacion = await api.ImportarFuncionesAsync(id, propuesta.Importacion);

        Assert.True(importacion.Exito, importacion.Problema?.Title);
        Assert.Equal(1, importacion.Valor!.FuncionesCreadas);
        Assert.Equal(2, importacion.Valor.IdiomasRegistrados);
        var ev = (await api.ObtenerEvaluacionAsync(id)).Valor!;
        var f = Assert.Single(ev.Funciones);
        Assert.Equal(("F01", "Iniciar sesión (editada)", "Propuesta"), (f.Id, f.Nombre, f.Estado));
    }

    [Fact]
    public async Task Proveedor_desactivado_llega_como_ProblemDetails_501_legible()
    {
        using var fabrica = _fabrica.WithWebHostBuilder(b => b.UseSetting("ExtractorLlm:ProveedorNombre", "Nulo"));
        var api = new AccesibilidadClient(fabrica.CreateClient());
        var id = (await api.CrearEvaluacionAsync(new CrearEvaluacionSolicitud
        {
            Sistema = "Sistema sintético", NivelObjetivo = "Medio", PerfilesEvaluados = new() { "Visual" },
        })).Valor!.Id;

        var r = await api.ExtraerFuncionesAsync(id, Docx, "manual_sintetico.docx", MimeDocx);

        Assert.False(r.Exito);
        Assert.Equal(501, r.CodigoEstado);
        Assert.Equal(501, r.Problema!.Status);
        Assert.False(string.IsNullOrWhiteSpace(r.Problema.Title));
    }

    [Fact]
    public async Task Archivo_invalido_llega_con_el_error_del_campo_archivo()
    {
        var api = new AccesibilidadClient(_fabrica.CreateClient());
        var id = (await api.CrearEvaluacionAsync(new CrearEvaluacionSolicitud
        {
            Sistema = "Sistema sintético", NivelObjetivo = "Medio", PerfilesEvaluados = new() { "Visual" },
        })).Valor!.Id;

        var r = await api.ExtraerFuncionesAsync(id, "texto plano sintético"u8.ToArray(), "requisitos.txt", "text/plain");

        Assert.Equal(400, r.CodigoEstado);
        Assert.Contains("archivo", r.Problema!.Errors!.Keys);
    }
}
