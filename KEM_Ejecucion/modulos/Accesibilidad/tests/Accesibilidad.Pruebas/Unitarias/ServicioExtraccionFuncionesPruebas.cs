using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Dominio;
using Accesibilidad.Infraestructura.Extraccion;
using Microsoft.Extensions.Logging.Abstractions;

namespace Accesibilidad.Pruebas.Unitarias;

/// <summary>Validación del archivo y traducción de fallos del extractor en ServicioExtraccionFunciones.</summary>
public class ServicioExtraccionFuncionesPruebas
{
    private static readonly Guid Existente = Guid.NewGuid();
    private static readonly byte[] Docx = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "manual_sintetico.docx"));
    private static readonly byte[] Pdf = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures", "srs_sintetico.pdf"));
    private const string MimeDocx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private sealed class RepositorioFalso : IRepositorioEvaluaciones
    {
        public Task<Evaluacion?> ObtenerAsync(Guid id, CancellationToken ct) =>
            Task.FromResult(id == Existente ? new Evaluacion { Id = id, Sistema = "Sistema sintético" } : null);
        public Task AgregarAsync(Evaluacion evaluacion, CancellationToken ct) => Task.CompletedTask;
        public Task GuardarCambiosAsync(CancellationToken ct) => throw new InvalidOperationException("La extracción no debe persistir nada.");
    }

    private sealed class ExtractorFalso(Exception? error = null) : IExtractorFuncionesDesdeDocumento
    {
        public string? TextoRecibido { get; private set; }

        public Task<ResultadoExtraccionFunciones> ExtraerAsync(Guid evaluacionId, string textoDocumento, string nombreArchivo, CancellationToken ct)
        {
            TextoRecibido = textoDocumento;
            if (error is not null) throw error;
            return Task.FromResult(new ResultadoExtraccionFunciones
            {
                Importacion = new ImportacionFuncionesSolicitud
                {
                    EvaluacionId = evaluacionId.ToString(),
                    Funciones = new() { new FuncionImportacionSolicitud { Id = "F01", Nombre = "Iniciar sesión", Estado = "Propuesta" } },
                    IdiomasRequeridos = new() { "es" },
                },
            });
        }
    }

    private static ServicioExtraccionFunciones Servicio(IExtractorFuncionesDesdeDocumento extractor) =>
        new(new RepositorioFalso(), new ILectorDocumento[] { new LectorDocumentoDocx(), new LectorDocumentoPdf() },
            extractor, NullLogger<ServicioExtraccionFunciones>.Instance);

    private static Task<Resultado<ResultadoExtraccionFunciones>> Extraer(
        ServicioExtraccionFunciones s, byte[] bytes, string nombre, string? mime = null, long? longitud = null, Guid? id = null) =>
        s.ExtraerAsync(id ?? Existente, new MemoryStream(bytes), nombre, longitud ?? bytes.Length, mime, default);

    private static void EsErrorDeArchivo<T>(Resultado<T> r, string fragmento)
    {
        Assert.Equal(TipoError.Validacion, r.Error);
        var mensajes = Assert.Contains("archivo", r.Errores);
        Assert.Contains(mensajes, m => m.Contains(fragmento, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Docx_valido_se_lee_y_se_entrega_al_extractor_sin_persistir()
    {
        var extractor = new ExtractorFalso();

        var r = await Extraer(Servicio(extractor), Docx, "manual_sintetico.docx", MimeDocx);

        Assert.True(r.Exito);
        Assert.Contains("Iniciar sesión | Ingreso con usuario y contraseña. | Lector registrado", extractor.TextoRecibido);
        Assert.Equal(Existente.ToString(), r.Valor!.Importacion.EvaluacionId);
    }

    [Fact]
    public async Task Pdf_valido_con_mime_generico_se_acepta()
    {
        var extractor = new ExtractorFalso();
        var r = await Extraer(Servicio(extractor), Pdf, "srs_sintetico.pdf", "application/octet-stream");
        Assert.True(r.Exito);
        Assert.Contains("RF-01", extractor.TextoRecibido);
    }

    [Theory]
    [InlineData("requisitos.txt", ".txt")]
    [InlineData("requisitos.doc", ".doc")]
    [InlineData("sin_extension", "no admitida")]
    public async Task Extension_no_admitida_es_400(string nombre, string fragmento) =>
        EsErrorDeArchivo(await Extraer(Servicio(new ExtractorFalso()), Docx, nombre), fragmento);

    [Fact]
    public async Task Archivo_de_mas_de_10_MB_es_400() =>
        EsErrorDeArchivo(await Extraer(Servicio(new ExtractorFalso()), Docx, "grande.docx", longitud: ServicioExtraccionFunciones.TamanoMaximoBytes + 1), "máximo es 10 MB");

    [Fact]
    public async Task Archivo_que_declara_menos_bytes_de_los_que_tiene_se_corta_en_10_MB()
    {
        var grande = new byte[ServicioExtraccionFunciones.TamanoMaximoBytes + 10];
        Docx.CopyTo(grande, 0);
        EsErrorDeArchivo(await Extraer(Servicio(new ExtractorFalso()), grande, "trampa.docx", longitud: 100), "supera el máximo");
    }

    [Fact]
    public async Task Tipo_mime_que_no_corresponde_es_400() =>
        EsErrorDeArchivo(await Extraer(Servicio(new ExtractorFalso()), Docx, "manual.docx", "image/png"), "image/png");

    [Fact]
    public async Task Firma_que_no_corresponde_a_la_extension_es_400() =>
        EsErrorDeArchivo(await Extraer(Servicio(new ExtractorFalso()), Docx, "disfrazado.pdf", "application/pdf"), "firma");

    [Fact]
    public async Task Archivo_ausente_o_vacio_es_400()
    {
        var s = Servicio(new ExtractorFalso());
        EsErrorDeArchivo(await s.ExtraerAsync(Existente, null, null, 0, null, default), "Adjunte");
        EsErrorDeArchivo(await Extraer(s, Array.Empty<byte>(), "vacio.docx"), "Adjunte");
    }

    [Fact]
    public async Task Archivo_danado_es_400()
    {
        var danado = "PK\u0003\u0004no es un docx"u8.ToArray();
        EsErrorDeArchivo(await Extraer(Servicio(new ExtractorFalso()), danado, "danado.docx"), "dañado");
    }

    [Fact]
    public async Task Evaluacion_inexistente_es_404_antes_de_leer_el_archivo()
    {
        var extractor = new ExtractorFalso();
        var r = await Extraer(Servicio(extractor), Docx, "manual.docx", id: Guid.NewGuid());
        Assert.Equal(TipoError.NoEncontrado, r.Error);
        Assert.Null(extractor.TextoRecibido);
    }

    public static TheoryData<Exception, TipoError> FallosDelExtractor => new()
    {
        { new ExtraccionNoDisponibleException("desactivado"), TipoError.NoImplementado },
        { new RespuestaLlmInvalidaException("json"), TipoError.ProveedorInvalido },
        { new ProveedorLlmNoDisponibleException("429"), TipoError.ProveedorNoDisponible },
        { new InvalidOperationException("fragmento del documento que no debe filtrarse"), TipoError.ProveedorInvalido },
    };

    [Theory]
    [MemberData(nameof(FallosDelExtractor))]
    public async Task Fallos_del_extractor_se_traducen_a_501_502_503(Exception error, TipoError esperado)
    {
        var r = await Extraer(Servicio(new ExtractorFalso(error)), Docx, "manual.docx", MimeDocx);

        Assert.Equal(esperado, r.Error);
        Assert.DoesNotContain("fragmento del documento", r.Detalle ?? "");
    }
}
