using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.RevisionFunciones;

namespace KEM.Pruebas.Integracion;

/// <summary>
/// Fábrica para la corrección del incremento 3: inventarios SINTÉTICOS con los MISMOS nombres en ULe-1-G y UAp-1-G (para
/// que cualquier contaminación entre métricas sea visible) y documentación web configurada para ULe-1-G. La URL del
/// fixture es la indicada por la autora para SIGES; las pruebas nunca la consultan (KEM no descarga su contenido).
/// </summary>
public class FabricaApiKemSiges : FabricaApiKem
{
    public const string NombreRepositorio = "Repositorio de ayuda de SIGES – Flota Vehicular";
    public const string UrlRepositorio = "https://soporteflota.tsolperu.com/repositorio/";
    public static readonly string[] Funciones = ["[Sintético] Registrar unidad", "[Sintético] Consultar unidad", "[Sintético] Emitir reporte"];

    public string Carpeta { get; }

    public FabricaApiKemSiges()
    {
        Carpeta = Path.Combine(Path.GetTempPath(), $"kem-siges-int-{Guid.NewGuid():N}");
        Escribir(Carpeta);
    }

    /// <summary>Reabre la API sobre la base y los recursos de otra fábrica (CP-07).</summary>
    protected FabricaApiKemSiges(string cadena, string carpeta) : base(cadena) => Carpeta = carpeta;

    public static FabricaApiKemSiges Reabrir(FabricaApiKemSiges origen) => new Reapertura(origen.CadenaPruebas, origen.Carpeta);

    protected override string? RutaDatosDemostracion => Carpeta;

    private static void Escribir(string carpeta)
    {
        Directory.CreateDirectory(Path.Combine(carpeta, "inventarios"));
        Directory.CreateDirectory(Path.Combine(carpeta, "documentacion"));
        foreach (var metrica in new[] { "ULe-1-G", "UAp-1-G" })
            File.WriteAllText(Path.Combine(carpeta, "inventarios", metrica + ".json"), JsonSerializer.Serialize(new
            {
                metrica,
                etiqueta = "Fixture sintético (aislamiento)",
                sintetico = true,
                funciones = Funciones.Select((n, i) => new { nombre = n, referencia = $"RF-{i + 1:00}" })
            }));
        File.WriteAllText(Path.Combine(carpeta, "documentacion", "ULe-1-G.json"), JsonSerializer.Serialize(new
        {
            metrica = "ULe-1-G",
            modalidad = "EnlaceWeb",
            nombre = NombreRepositorio,
            url = UrlRepositorio
        }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && this is not Reapertura && Directory.Exists(Carpeta)) Directory.Delete(Carpeta, recursive: true);
    }

    private sealed class Reapertura(string cadena, string carpeta) : FabricaApiKemSiges(cadena, carpeta);
}

/// <summary>
/// Incidencia I-01 y corrección C1: aislamiento de ULe-1-G y UAp-1-G dentro de una misma ejecución (CP-01…CP-08) y
/// documentación de usuario por enlace web. CP-09 (regresión) es el resto de la batería.
/// </summary>
public sealed class AislamientoMetricasPruebas(FabricaApiKemSiges fabrica) : IClassFixture<FabricaApiKemSiges>
{
    private const string Ule = "ULe-1-G";
    private const string Uap = "UAp-1-G";
    private static readonly JsonSerializerOptions Json = OpcionesJsonKem.Crear();
    private static readonly byte[] SrsSintetico = Encoding.UTF8.GetBytes("# SRS SINTÉTICO\nRF-01 Registrar unidad.\n");
    private readonly HttpClient cliente = fabrica.CreateClient();
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    // ───────────── CP-01 … CP-05 ─────────────

    [Fact]
    public async Task CP01_CP02_CP04_CP05_respuestas_observaciones_resultados_y_progreso_independientes()
    {
        var id = await CrearEjecucionAsync();
        var (ule, uap) = await PrepararAmbasAsync(id);

        // Mismos nombres de función en ambas métricas, pero identificadores distintos.
        Assert.Equal(ule.Funciones.Select(f => f.Nombre), uap.Funciones.Select(f => f.Nombre));
        Assert.Empty(ule.Funciones.Select(f => f.Id).Intersect(uap.Funciones.Select(f => f.Id)));

        // CP-01 / CP-02: respuestas y observaciones opuestas, intercaladas entre métricas.
        foreach (var (fu, fa) in ule.Funciones.Zip(uap.Funciones))
        {
            await RevisarAsync(id, Ule, fu.Id, RevisionFuncion.Documentada, "Obs ULe");
            await RevisarAsync(id, Uap, fa.Id, RevisionFuncion.NoDocumentada, "Obs UAp");
        }
        ule = await ObtenerAsync(id, Ule);
        uap = await ObtenerAsync(id, Uap);
        Assert.All(ule.Funciones, f => Assert.Equal((RevisionFuncion.Documentada, "Obs ULe"), (f.Revision, f.Observacion)));
        Assert.All(uap.Funciones, f => Assert.Equal((RevisionFuncion.NoDocumentada, "Obs UAp"), (f.Revision, f.Observacion)));

        // Las funciones de una métrica no existen en la otra (no se puede responder cruzado).
        var cruzada = await EnviarCrudoAsync(HttpMethod.Put, R(id, Uap, $"/funciones/{ule.Funciones[0].Id}/revision"),
            new RevisionFuncionSolicitud(RevisionFuncion.Documentada, null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, cruzada.StatusCode);
        Assert.Equal(RevisionFuncion.Documentada, (await ObtenerAsync(id, Ule)).Funciones[0].Revision);

        // CP-04: A, B y X propios.
        Assert.Equal((3, 3, 1m), (ule.Resultado!.A, ule.Resultado.B, ule.Resultado.X));
        Assert.Equal((0, 3, 0m), (uap.Resultado!.A, uap.Resultado.B, uap.Resultado.X));

        // CP-05: progreso propio en el panel; un cambio en UAp no altera ULe.
        Assert.Equal((EstadoMetricaEjecucion.Evaluada, EstadoMetricaEjecucion.Evaluada), await EstadosPanelAsync(id));
        await EnviarAsync(HttpMethod.Put, R(id, Uap, $"/funciones/{uap.Funciones[0].Id}/revision"), new RevisionFuncionSolicitud(RevisionFuncion.Documentada, null));
        uap = await ObtenerAsync(id, Uap);
        Assert.Equal((1, 3), (uap.Resultado!.A, uap.Resultado.B));
        var uleTras = await ObtenerAsync(id, Ule);
        Assert.Equal((3, 3, EstadoMetricaEjecucion.Evaluada), (uleTras.Resultado!.A, uleTras.Resultado.B, uleTras.Estado));
        Assert.All(uleTras.Funciones, f => Assert.Equal(RevisionFuncion.Documentada, f.Revision));
    }

    // ───────────── CP-03 y CP-08 ─────────────

    [Fact]
    public async Task CP03_CP08_documentacion_web_en_ULe_sin_archivo_y_SRS_en_UAp()
    {
        var id = await CrearEjecucionAsync();

        // CP-08: ULe-1-G propone el repositorio configurado; no cuenta como dato (sigue Pendiente).
        var ule = await ObtenerAsync(id, Ule);
        Assert.Equal(ModalidadDocumentacion.EnlaceWeb, ule.Modalidad);
        Assert.Equal(new EnlaceDocumentacionDto(FabricaApiKemSiges.NombreRepositorio, FabricaApiKemSiges.UrlRepositorio), ule.Enlace);
        Assert.Equal(ule.Enlace, ule.EnlaceConfigurado);
        Assert.True(ule.Reglas.PermiteEnlaceWeb);
        Assert.Null(ule.Documento);
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, ule.Estado);

        // UAp-1-G conserva su procedimiento con SRS: sin enlace, sin modalidad web.
        var uap = await ObtenerAsync(id, Uap);
        Assert.Equal((ModalidadDocumentacion.ArchivoAdjunto, false), (uap.Modalidad, uap.Reglas.PermiteEnlaceWeb));
        Assert.Null(uap.Enlace);
        Assert.Null(uap.EnlaceConfigurado);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await EnviarCrudoAsync(HttpMethod.Put, R(id, Uap, "/documentacion/enlace"),
            new EnlaceDocumentacionSolicitud("x", "https://ejemplo.invalid/"))).StatusCode);

        // Flujo ULe completo con la URL y sin archivo.
        (ule, uap) = await PrepararAmbasAsync(id);
        foreach (var f in ule.Funciones) ule = await RevisarAsync(id, Ule, f.Id, RevisionFuncion.Documentada, null);
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, ule.Estado);
        Assert.Null(ule.Documento);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(R(id, Ule, "/documento/contenido"), Ct)).StatusCode);

        // CP-03: el SRS es solo de UAp; el enlace es solo de ULe.
        Assert.Equal("SRS_UAp.md", uap.Documento!.Nombre);
        Assert.Null(uap.Enlace);
        var srs = await cliente.GetAsync(R(id, Uap, "/documento/contenido"), Ct);
        Assert.Equal(SrsSintetico, await srs.Content.ReadAsByteArrayAsync(Ct));

        // La ficha de ULe registra la documentación web (como texto).
        var html = WebUtility.HtmlDecode(await (await cliente.GetAsync(R(id, Ule, "/ficha"), Ct)).Content.ReadAsStringAsync(Ct));
        Assert.Contains($"{FabricaApiKemSiges.NombreRepositorio} · {FabricaApiKemSiges.UrlRepositorio}", html);
        Assert.DoesNotContain("href=\"" + FabricaApiKemSiges.UrlRepositorio, html);
    }

    [Fact]
    public async Task CP08_validacion_de_URL_y_cambio_de_modalidad_sin_perder_respuestas()
    {
        var id = await CrearEjecucionAsync();
        var (ule, _) = await PrepararAmbasAsync(id);
        ule = await RevisarAsync(id, Ule, ule.Funciones[0].Id, RevisionFuncion.Documentada, "conservar");

        foreach (var url in new[] { "javascript:alert(1)", "ftp://servidor/manual", "notaurl", "https://", "https://usuario:clave@host/", "" })
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await EnviarCrudoAsync(HttpMethod.Put, R(id, Ule, "/documentacion/enlace"),
                new EnlaceDocumentacionSolicitud("Manual", url))).StatusCode);

        // Enlace propio (otro producto) reemplaza al configurado.
        ule = await EnviarAsync(HttpMethod.Put, R(id, Ule, "/documentacion/enlace"), new EnlaceDocumentacionSolicitud("Ayuda de otro producto", "https://ayuda.ejemplo.test/manual"));
        Assert.Equal("https://ayuda.ejemplo.test/manual", ule.Enlace!.Url);

        // A archivo adjunto y vuelta: respuestas, observaciones, progreso y enlace se conservan.
        ule = await EnviarAsync(HttpMethod.Put, R(id, Ule, "/documentacion/modalidad"), new ModalidadDocumentacionSolicitud(ModalidadDocumentacion.ArchivoAdjunto));
        Assert.Equal(ModalidadDocumentacion.ArchivoAdjunto, ule.Modalidad);
        ule = await SubirAsync(id, Ule, "/documento", Encoding.UTF8.GetBytes("# Manual SINTÉTICO"), "Manual.md");
        Assert.Equal("Manual.md", ule.Documento!.Nombre);
        ule = await EnviarAsync(HttpMethod.Put, R(id, Ule, "/documentacion/modalidad"), new ModalidadDocumentacionSolicitud(ModalidadDocumentacion.EnlaceWeb));
        Assert.Equal(("https://ayuda.ejemplo.test/manual", "Manual.md"), (ule.Enlace!.Url, ule.Documento!.Nombre));
        Assert.Equal((RevisionFuncion.Documentada, "conservar"), (ule.Funciones[0].Revision, ule.Funciones[0].Observacion));
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, ule.Estado);
    }

    // ───────────── CP-06 ─────────────

    [Theory]
    [InlineData(Ule, Uap)]
    [InlineData(Uap, Ule)]
    public async Task CP06_reiniciar_una_metrica_no_afecta_a_la_otra(string reiniciada, string intacta)
    {
        var id = await CrearEjecucionAsync();
        await PrepararAmbasAsync(id);
        foreach (var m in new[] { Ule, Uap })
            foreach (var f in (await ObtenerAsync(id, m)).Funciones)
                await RevisarAsync(id, m, f.Id, RevisionFuncion.Documentada, $"Obs {m}");
        var antes = await ObtenerAsync(id, intacta);

        var r = await EnviarAsync<object?>(HttpMethod.Post, R(id, reiniciada, "/reinicio"), null);
        Assert.Empty(r.Funciones);
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, r.Estado);

        var despues = await ObtenerAsync(id, intacta);
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, despues.Estado);
        Assert.Equal(antes.Funciones, despues.Funciones);
        Assert.Equal(antes.Resultado, despues.Resultado);
        Assert.Equal(antes.Documento, despues.Documento);
        Assert.Equal(antes.Enlace, despues.Enlace);
        var panel = await EstadosPanelAsync(id);
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, reiniciada == Ule ? panel.Ule : panel.Uap);
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, reiniciada == Ule ? panel.Uap : panel.Ule);
    }

    // ───────────── CP-07 ─────────────

    [Fact]
    public async Task CP07_persistencia_tras_reabrir_la_aplicacion()
    {
        var id = await CrearEjecucionAsync();
        var (ule, uap) = await PrepararAmbasAsync(id);
        await RevisarAsync(id, Ule, ule.Funciones[0].Id, RevisionFuncion.Documentada, "Obs ULe");
        await RevisarAsync(id, Uap, uap.Funciones[0].Id, RevisionFuncion.NoDocumentada, "Obs UAp");
        ule = await ObtenerAsync(id, Ule);
        uap = await ObtenerAsync(id, Uap);

        // Nueva instancia de la API (nuevo contenedor de servicios y contexto EF) sobre la misma base.
        await using var reabierta = FabricaApiKemSiges.Reabrir(fabrica);
        var otro = reabierta.CreateClient();
        var ule2 = (await otro.GetFromJsonAsync<EvaluacionRevisionFuncionesDto>(R(id, Ule, ""), Json, Ct))!;
        var uap2 = (await otro.GetFromJsonAsync<EvaluacionRevisionFuncionesDto>(R(id, Uap, ""), Json, Ct))!;
        Assert.Equal(ule.Funciones, ule2.Funciones);
        Assert.Equal(uap.Funciones, uap2.Funciones);
        Assert.Equal((ule.Paso, ule.Enlace, ule.Modalidad, ule.Estado), (ule2.Paso, ule2.Enlace, ule2.Modalidad, ule2.Estado));
        Assert.Equal((uap.Paso, uap.Documento, uap.DocumentoConfirmado, uap.Estado), (uap2.Paso, uap2.Documento, uap2.DocumentoConfirmado, uap2.Estado));
        Assert.Equal("Obs ULe", ule2.Funciones[0].Observacion);
        Assert.Equal("Obs UAp", uap2.Funciones[0].Observacion);
    }

    // ───────────── Concurrencia (causa raíz de I-01) ─────────────

    [Fact]
    public async Task Operaciones_concurrentes_en_ambas_metricas_no_pisan_el_progreso_ni_fallan()
    {
        for (var ronda = 0; ronda < 5; ronda++)
        {
            var id = await CrearEjecucionAsync();
            var (ule, uap) = await PrepararAmbasAsync(id);
            // ULe se completa y UAp queda a medias, todo en paralelo y entrelazado.
            var tareas = ule.Funciones.Select(f => EnviarCrudoAsync(HttpMethod.Put, R(id, Ule, $"/funciones/{f.Id}/revision"), new RevisionFuncionSolicitud(RevisionFuncion.Documentada, "c")))
                .Concat(uap.Funciones.Take(2).Select(f => EnviarCrudoAsync(HttpMethod.Put, R(id, Uap, $"/funciones/{f.Id}/revision"), new RevisionFuncionSolicitud(RevisionFuncion.NoDocumentada, "c"))))
                .ToList();
            var respuestas = await Task.WhenAll(tareas);
            Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

            ule = await ObtenerAsync(id, Ule);
            uap = await ObtenerAsync(id, Uap);
            Assert.Equal(3, ule.Revisadas);
            Assert.Equal(2, uap.Revisadas);
            // El panel coincide con el contenido real de cada evaluación.
            Assert.Equal((EstadoMetricaEjecucion.Evaluada, EstadoMetricaEjecucion.EnProgreso), await EstadosPanelAsync(id));
        }
    }

    [Fact]
    public async Task Primeras_escrituras_concurrentes_de_la_misma_metrica_no_duplican_la_evaluacion()
    {
        var id = await CrearEjecucionAsync();
        var respuestas = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => EnviarCrudoAsync(HttpMethod.Post,
            R(id, i % 2 == 0 ? Ule : Uap, "/indicaciones-vistas"), (object?)null)));
        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.True((await ObtenerAsync(id, Ule)).IndicacionesVistas);
        Assert.True((await ObtenerAsync(id, Uap)).IndicacionesVistas);
    }

    // ───────────── utilidades ─────────────

    /// <summary>ULe: extracción simulada (enlace configurado, sin archivo). UAp: SRS confirmado + precarga. Todo verificado «Sí».</summary>
    private async Task<(EvaluacionRevisionFuncionesDto Ule, EvaluacionRevisionFuncionesDto Uap)> PrepararAmbasAsync(Guid id)
    {
        var ule = await SubirAsync(id, Ule, "/extraccion-srs", SrsSintetico, "SRS_extraccion.md");
        await SubirAsync(id, Uap, "/documento", SrsSintetico, "SRS_UAp.md");
        await EnviarAsync(HttpMethod.Put, R(id, Uap, "/documento/confirmacion"), new ConfirmacionDocumentoSolicitud(true));
        var uap = await EnviarAsync<object?>(HttpMethod.Post, R(id, Uap, "/inventario/demostracion"), null);
        foreach (var (fu, fa) in ule.Funciones.Zip(uap.Funciones))
        {
            ule = await EnviarAsync(HttpMethod.Put, R(id, Ule, $"/funciones/{fu.Id}/verificacion"), new VerificacionFuncionSolicitud(true));
            uap = await EnviarAsync(HttpMethod.Put, R(id, Uap, $"/funciones/{fa.Id}/verificacion"), new VerificacionFuncionSolicitud(true));
        }
        return (ule, uap);
    }

    private async Task<(EstadoMetricaEjecucion Ule, EstadoMetricaEjecucion Uap)> EstadosPanelAsync(Guid id)
    {
        var panel = (await cliente.GetFromJsonAsync<PanelEjecucionDto>($"/api/v1/ejecuciones/{id}/panel", Json, Ct))!;
        var metricas = panel.Subcaracteristicas.SelectMany(s => s.Metricas).ToList();
        return (metricas.Single(m => m.Id == Ule).Estado, metricas.Single(m => m.Id == Uap).Estado);
    }

    private static string R(Guid id, string metrica, string sufijo) =>
        $"/api/v1/ejecuciones/{id}/metricas/{metrica}/revision-funciones{sufijo}";

    private async Task<Guid> CrearEjecucionAsync()
    {
        var r = await cliente.PostAsJsonAsync("/api/v1/ejecuciones", new CrearEjecucionSolicitud("Producto sintético (aislamiento)", null, null), Json, Ct);
        var e = (await r.Content.ReadFromJsonAsync<EjecucionDto>(Json, Ct))!;
        (await cliente.PutAsJsonAsync($"/api/v1/ejecuciones/{e.Id}/seleccion",
            new GuardarSeleccionSolicitud([CodigoSubcaracteristica.AppropriatenessRecognizability, CodigoSubcaracteristica.Learnability], [Uap, Ule]),
            Json, Ct)).EnsureSuccessStatusCode();
        return e.Id;
    }

    private async Task<EvaluacionRevisionFuncionesDto> ObtenerAsync(Guid id, string metrica) =>
        (await cliente.GetFromJsonAsync<EvaluacionRevisionFuncionesDto>(R(id, metrica, ""), Json, Ct))!;

    private async Task<HttpResponseMessage> EnviarCrudoAsync<T>(HttpMethod metodo, string ruta, T cuerpo)
    {
        using var m = new HttpRequestMessage(metodo, ruta);
        if (cuerpo is not null) m.Content = JsonContent.Create(cuerpo, options: Json);
        return await cliente.SendAsync(m, Ct);
    }

    private async Task<EvaluacionRevisionFuncionesDto> EnviarAsync<T>(HttpMethod metodo, string ruta, T cuerpo)
    {
        var r = await EnviarCrudoAsync(metodo, ruta, cuerpo);
        if (!r.IsSuccessStatusCode) Assert.Fail($"{metodo} {ruta} → {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync(Ct)}");
        return (await r.Content.ReadFromJsonAsync<EvaluacionRevisionFuncionesDto>(Json, Ct))!;
    }

    private Task<EvaluacionRevisionFuncionesDto> RevisarAsync(Guid id, string metrica, Guid funcion, RevisionFuncion? revision, string? observacion) =>
        EnviarAsync(HttpMethod.Put, R(id, metrica, $"/funciones/{funcion}/revision"), new RevisionFuncionSolicitud(revision, observacion));

    private async Task<EvaluacionRevisionFuncionesDto> SubirAsync(Guid id, string metrica, string sufijo, byte[] contenido, string nombre)
    {
        using var form = new MultipartFormDataContent();
        var parte = new ByteArrayContent(contenido);
        parte.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(parte, "archivo", nombre);
        var r = await cliente.PostAsync(R(id, metrica, sufijo), form, Ct);
        if (!r.IsSuccessStatusCode) Assert.Fail($"POST {sufijo} → {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync(Ct)}");
        return (await r.Content.ReadFromJsonAsync<EvaluacionRevisionFuncionesDto>(Json, Ct))!;
    }
}
