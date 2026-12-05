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
/// Fábrica con recursos de demostración propios (fixtures SINTÉTICOS en una carpeta temporal, reemplazables en caliente).
/// </summary>
public sealed class FabricaApiKemDemostracion : FabricaApiKem
{
    public string Carpeta { get; } = Path.Combine(Path.GetTempPath(), $"kem-demo-int-{Guid.NewGuid():N}");

    public FabricaApiKemDemostracion()
    {
        EscribirInventario("ULe-1-G", "Extracción simulada · fixture sintético", ["[Sintético] Registrar unidad", "[Sintético] Consultar unidad", "[Sintético] Emitir reporte"]);
        EscribirInventario("UAp-1-G", "Precarga · fixture sintético", ["[Sintético] Alta de unidad", "[Sintético] Baja de unidad"]);
    }

    protected override string? RutaDatosDemostracion => Carpeta;

    public void EscribirInventario(string metrica, string etiqueta, string[] nombres)
    {
        Directory.CreateDirectory(Path.Combine(Carpeta, "inventarios"));
        File.WriteAllText(Path.Combine(Carpeta, "inventarios", metrica + ".json"), JsonSerializer.Serialize(new
        {
            metrica,
            etiqueta,
            sintetico = true,
            funciones = nombres.Select((n, i) => new { nombre = n, referencia = $"RF-{i + 1:00}" })
        }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(Carpeta)) Directory.Delete(Carpeta, recursive: true);
    }
}

public sealed class RevisionFuncionesApiPruebas(FabricaApiKemDemostracion fabrica) : IClassFixture<FabricaApiKemDemostracion>
{
    private static readonly JsonSerializerOptions Json = OpcionesJsonKem.Crear();
    private readonly HttpClient cliente = fabrica.CreateClient();
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly byte[] SrsSintetico = Encoding.UTF8.GetBytes("# SRS SINTÉTICO\nRF-01 Registrar unidad: el usuario registra una unidad.\n");
    private static readonly byte[] ManualSintetico = Encoding.UTF8.GetBytes("# Manual SINTÉTICO\nCómo registrar una unidad.\n");

    // ───────────── ULe-1-G ─────────────

    [Fact]
    public async Task Ule_flujo_completo_con_extraccion_simulada_documento_revision_resultado_y_ficha()
    {
        var id = await CrearEjecucionAsync();
        var e = await ObtenerAsync(id, "ULe-1-G");
        Assert.Equal((0, false, true), (e.Paso, e.IndicacionesVistas, e.InventarioDemostracion.Disponible));
        Assert.Equal(ModoInventarioDemostracion.ExtraccionSimuladaDesdeSrs, e.InventarioDemostracion.Modo);
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, e.Estado);

        // Extracción SIMULADA: adjuntar un SRS carga el inventario configurado.
        e = await SubirAsync(id, "ULe-1-G", "/extraccion-srs", SrsSintetico, "SRS_SINTETICO.md");
        Assert.Equal(3, e.Funciones.Count);
        Assert.All(e.Funciones, f => Assert.Equal(OrigenFuncion.ExtraccionSimulada, f.Origen));
        Assert.Equal("Extracción simulada · fixture sintético", e.EtiquetaDemostracion);
        Assert.Equal("SRS_SINTETICO.md", e.SrsExtraccion!.Nombre);
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, e.Estado);

        // Importación manual adicional (sin duplicados).
        e = await EnviarAsync(HttpMethod.Post, R(id, "ULe-1-G", "/inventario"), new ImportarInventarioSolicitud("- [sintético] registrar UNIDAD\n1. Función manual"));
        Assert.Equal(4, e.Funciones.Count);

        // Documento de usuario.
        e = await SubirAsync(id, "ULe-1-G", "/documento", ManualSintetico, "Manual.md");
        Assert.Equal(".md", e.Documento!.Extension);
        var contenido = await cliente.GetAsync(R(id, "ULe-1-G", "/documento/contenido"), Ct);
        Assert.Equal(ManualSintetico, await contenido.Content.ReadAsByteArrayAsync(Ct));
        var srs = await cliente.GetAsync(R(id, "ULe-1-G", "/documento/contenido?srsExtraccion=true"), Ct);
        Assert.Equal(SrsSintetico, await srs.Content.ReadAsByteArrayAsync(Ct));

        // Verificación: 3 implementadas, 1 no.
        foreach (var (f, i) in e.Funciones.Select((f, i) => (f, i)))
            e = await EnviarAsync(HttpMethod.Put, R(id, "ULe-1-G", $"/funciones/{f.Id}/verificacion"), new VerificacionFuncionSolicitud(i < 3));
        Assert.Equal([true, true, true, false], e.PasosPermitidos);

        // Ficha antes de terminar: rechazada.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await cliente.GetAsync(R(id, "ULe-1-G", "/ficha"), Ct)).StatusCode);

        // Revisión: 2 documentadas, 1 no; observación por separado.
        var impl = e.Funciones.Where(f => f.Implementada == true).ToList();
        e = await RevisarAsync(id, "ULe-1-G", impl[0].Id, RevisionFuncion.Documentada, null);
        e = await RevisarAsync(id, "ULe-1-G", impl[1].Id, null, "Solo se menciona el nombre.");
        e = await RevisarAsync(id, "ULe-1-G", impl[1].Id, RevisionFuncion.NoDocumentada, null);
        Assert.Equal("Solo se menciona el nombre.", e.Funciones.Single(f => f.Id == impl[1].Id).Observacion);
        Assert.Null(e.Resultado);
        e = await RevisarAsync(id, "ULe-1-G", impl[2].Id, RevisionFuncion.Documentada, null);

        Assert.NotNull(e.Resultado);
        Assert.Equal((2, 3, true), (e.Resultado.A, e.Resultado.B, e.Resultado.Aplica));
        Assert.Equal(2m / 3m, e.Resultado.X);
        Assert.Equal("66.67 %", e.Resultado.Porcentaje.Replace(' ', ' '));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, e.Estado);

        var ficha = await cliente.GetAsync(R(id, "ULe-1-G", "/ficha"), Ct);
        ficha.EnsureSuccessStatusCode();
        Assert.Equal("KEM_Ficha_Completitud_Documentacion.html", ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var html = System.Net.WebUtility.HtmlDecode(await ficha.Content.ReadAsStringAsync(Ct));
        Assert.Contains("A = 2 · B = 3", html);
        Assert.Contains("Extracción simulada · fixture sintético", html);

        // El panel refleja la métrica evaluada.
        var panel = await cliente.GetFromJsonAsync<PanelEjecucionDto>($"/api/v1/ejecuciones/{id}/panel", Json, Ct);
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, panel!.Subcaracteristicas.SelectMany(s => s.Metricas).Single(m => m.Id == "ULe-1-G").Estado);
    }

    [Fact]
    public async Task Ule_A_cero_da_cero_por_ciento()
    {
        var id = await CrearEjecucionAsync();
        var e = await EnviarAsync(HttpMethod.Post, R(id, "ULe-1-G", "/inventario"), new ImportarInventarioSolicitud("F1\nF2"));
        foreach (var f in e.Funciones) e = await EnviarAsync(HttpMethod.Put, R(id, "ULe-1-G", $"/funciones/{f.Id}/verificacion"), new VerificacionFuncionSolicitud(true));
        foreach (var f in e.Funciones) e = await RevisarAsync(id, "ULe-1-G", f.Id, RevisionFuncion.NoDocumentada, null);

        Assert.Equal((0, 2, 0m), (e.Resultado!.A, e.Resultado.B, e.Resultado.X));
        Assert.Equal("0 %", e.Resultado.Porcentaje.Replace(' ', ' '));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, e.Estado);
    }

    [Fact]
    public async Task Ule_B_cero_queda_no_aplicable_y_no_cuenta_como_cero()
    {
        var id = await CrearEjecucionAsync();
        var e = await EnviarAsync(HttpMethod.Post, R(id, "ULe-1-G", "/inventario"), new ImportarInventarioSolicitud("F1"));
        e = await EnviarAsync(HttpMethod.Put, R(id, "ULe-1-G", $"/funciones/{e.Funciones[0].Id}/verificacion"), new VerificacionFuncionSolicitud(false));

        Assert.Equal((0, 0, false, null), (e.Resultado!.A, e.Resultado.B, e.Resultado.Aplica, e.Resultado.X));
        Assert.Equal("No aplica", e.Resultado.Porcentaje);
        Assert.Equal(EstadoMetricaEjecucion.NoAplicable, e.Estado);
    }

    [Fact]
    public async Task Ule_persistencia_y_recuperacion_del_progreso_y_navegacion_interna()
    {
        var id = await CrearEjecucionAsync();
        var e = await EnviarAsync(HttpMethod.Post, R(id, "ULe-1-G", "/inventario"), new ImportarInventarioSolicitud("F1\nF2\nF3"));
        foreach (var f in e.Funciones) e = await EnviarAsync(HttpMethod.Put, R(id, "ULe-1-G", $"/funciones/{f.Id}/verificacion"), new VerificacionFuncionSolicitud(true));
        e = await RevisarAsync(id, "ULe-1-G", e.Funciones[0].Id, RevisionFuncion.Documentada, "obs");
        e = await EnviarAsync(HttpMethod.Put, R(id, "ULe-1-G", "/navegacion"), new NavegacionInternaSolicitud(2, 1));
        await cliente.PostAsync(R(id, "ULe-1-G", "/indicaciones-vistas"), null, Ct);

        // Otro cliente (nueva sesión): recupera exactamente el avance.
        using var otro = fabrica.CreateClient();
        var r = (await otro.GetFromJsonAsync<EvaluacionRevisionFuncionesDto>(R(id, "ULe-1-G", ""), Json, Ct))!;
        Assert.Equal((2, 1, true, 3, 1), (r.Paso, r.IndiceRevision, r.IndicacionesVistas, r.Verificadas, r.Revisadas));
        Assert.Equal("obs", r.Funciones[0].Observacion);
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, r.Estado);

        // Navegar al resultado sin terminar: cae en la última etapa permitida.
        r = await EnviarAsync(HttpMethod.Put, R(id, "ULe-1-G", "/navegacion"), new NavegacionInternaSolicitud(3, null));
        Assert.Equal(2, r.Paso);
    }

    [Fact]
    public async Task Ule_reinicio_borra_documentos_y_vuelve_a_pendiente()
    {
        var id = await CrearEjecucionAsync();
        await SubirAsync(id, "ULe-1-G", "/extraccion-srs", SrsSintetico, "SRS.md");
        await SubirAsync(id, "ULe-1-G", "/documento", ManualSintetico, "Manual.md");

        var e = await EnviarAsync(HttpMethod.Post, R(id, "ULe-1-G", "/reinicio"), (object?)null);

        Assert.Empty(e.Funciones);
        Assert.Null(e.Documento);
        Assert.Null(e.SrsExtraccion);
        Assert.Null(e.EtiquetaDemostracion);
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, e.Estado);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(R(id, "ULe-1-G", "/documento/contenido"), Ct)).StatusCode);
    }

    [Fact]
    public async Task Edicion_y_eliminacion_de_funciones()
    {
        var id = await CrearEjecucionAsync();
        var e = await EnviarAsync(HttpMethod.Post, R(id, "ULe-1-G", "/inventario"), new ImportarInventarioSolicitud("Uno\nDos"));
        var uno = e.Funciones[0].Id;
        e = await EnviarAsync(HttpMethod.Put, R(id, "ULe-1-G", $"/funciones/{uno}/verificacion"), new VerificacionFuncionSolicitud(true));

        var duplicada = await cliente.PutAsJsonAsync(R(id, "ULe-1-G", $"/funciones/{uno}"), new EditarFuncionSolicitud("dos", null), Json, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, duplicada.StatusCode);

        e = await EnviarAsync(HttpMethod.Put, R(id, "ULe-1-G", $"/funciones/{uno}"), new EditarFuncionSolicitud("Uno renombrada", "RF-9"));
        Assert.Equal(("Uno renombrada", "RF-9", (bool?)null), (e.Funciones[0].Nombre, e.Funciones[0].Referencia, e.Funciones[0].Implementada));

        var r = await cliente.DeleteAsync(R(id, "ULe-1-G", $"/funciones/{uno}"), Ct);
        e = (await r.Content.ReadFromJsonAsync<EvaluacionRevisionFuncionesDto>(Json, Ct))!;
        Assert.Equal(["Dos"], e.Funciones.Select(f => f.Nombre));
    }

    [Fact]
    public async Task Carga_documental_valida_formato_tamano_y_contenido()
    {
        var id = await CrearEjecucionAsync();
        var exe = await SubirCrudoAsync(id, "ULe-1-G", "/documento", [1, 2, 3], "virus.exe");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, exe.StatusCode);

        var pdfFalso = await SubirCrudoAsync(id, "ULe-1-G", "/documento", Encoding.UTF8.GetBytes("no es pdf"), "Manual.pdf");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, pdfFalso.StatusCode);
        var problema = await pdfFalso.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Contains("No se pudo abrir Manual.pdf", problema.GetProperty("detail").GetString());

        var docx = DocumentosYDemostracionPruebasAccesor.Docx("Registrar unidad");
        var e = await SubirAsync(id, "ULe-1-G", "/documento", docx, "Manual.docx");
        Assert.Equal(".docx", e.Documento!.Extension);
    }

    [Fact]
    public async Task Ule_obtener_funciones_sin_srs_es_independiente_de_uap_y_tercera_respuesta_excluye_de_B()
    {
        var id = await CrearEjecucionAsync();
        // «Obtener funciones»: inventario preconfigurado sin SRS ni IA; origen Precarga (no extracción).
        var e = await EnviarAsync(HttpMethod.Post, R(id, "ULe-1-G", "/inventario/demostracion"), (object?)null);
        Assert.Equal(3, e.Funciones.Count);
        Assert.All(e.Funciones, f => Assert.Equal(OrigenFuncion.Precarga, f.Origen));
        Assert.Null(e.SrsExtraccion);
        // Repetir no duplica.
        e = await EnviarAsync(HttpMethod.Post, R(id, "ULe-1-G", "/inventario/demostracion"), (object?)null);
        Assert.Equal(3, e.Funciones.Count);
        // Independencia: UAp-1-G de la misma ejecución sigue vacía y pendiente.
        var uap = await ObtenerAsync(id, "UAp-1-G");
        Assert.Empty(uap.Funciones);
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, uap.Estado);

        foreach (var f in e.Funciones) e = await EnviarAsync(HttpMethod.Put, R(id, "ULe-1-G", $"/funciones/{f.Id}/verificacion"), new VerificacionFuncionSolicitud(true));
        e = await RevisarAsync(id, "ULe-1-G", e.Funciones[0].Id, RevisionFuncion.Documentada, null);
        e = await RevisarAsync(id, "ULe-1-G", e.Funciones[1].Id, RevisionFuncion.NoNecesaria, null);
        e = await RevisarAsync(id, "ULe-1-G", e.Funciones[2].Id, RevisionFuncion.NoDocumentada, null);
        Assert.Equal((1, 2, 1), (e.Resultado!.A, e.Resultado.B, e.NoNecesarias));
        Assert.Equal(0.5m, e.Resultado.X);
        var html = await (await cliente.GetAsync(R(id, "ULe-1-G", "/ficha"), Ct)).Content.ReadAsStringAsync(Ct);
        Assert.Contains("no necesita estarlo (excluida de B)", html);

        // Todas «no necesita»: B = 0 → No aplica (regla existente).
        e = await RevisarAsync(id, "ULe-1-G", e.Funciones[0].Id, RevisionFuncion.NoNecesaria, null);
        e = await RevisarAsync(id, "ULe-1-G", e.Funciones[2].Id, RevisionFuncion.NoNecesaria, null);
        Assert.Equal((0, false), (e.Resultado!.B, e.Resultado.Aplica));
        Assert.Equal(EstadoMetricaEjecucion.NoAplicable, e.Estado);
    }

    [Fact]
    public async Task Uap_rechaza_la_tercera_respuesta_exclusiva_de_ULe_1_G()
    {
        var id = await CrearEjecucionAsync();
        await SubirAsync(id, "UAp-1-G", "/documento", SrsSintetico, "SRS.md");
        await EnviarAsync(HttpMethod.Put, R(id, "UAp-1-G", "/documento/confirmacion"), new ConfirmacionDocumentoSolicitud(true));
        var e = await EnviarAsync(HttpMethod.Post, R(id, "UAp-1-G", "/inventario/demostracion"), (object?)null);
        foreach (var f in e.Funciones) e = await EnviarAsync(HttpMethod.Put, R(id, "UAp-1-G", $"/funciones/{f.Id}/verificacion"), new VerificacionFuncionSolicitud(true));
        using var m = new HttpRequestMessage(HttpMethod.Put, R(id, "UAp-1-G", $"/funciones/{e.Funciones[0].Id}/revision"))
        {
            Content = JsonContent.Create(new RevisionFuncionSolicitud(RevisionFuncion.NoNecesaria, null), options: Json)
        };
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await cliente.SendAsync(m, Ct)).StatusCode);
    }

    // ───────────── UAp-1-G ─────────────

    [Fact]
    public async Task Uap_con_srs_de_referencia_carga_funciones_sin_adjuntar_y_permite_descargarlo()
    {
        var carpeta = Path.Combine(fabrica.Carpeta, "srs");
        Directory.CreateDirectory(carpeta);
        File.WriteAllBytes(Path.Combine(carpeta, "SRS_SINTETICO.md"), SrsSintetico);
        File.WriteAllText(Path.Combine(carpeta, "UAp-1-G.json"), """{"metrica":"UAp-1-G","archivo":"SRS_SINTETICO.md","etiqueta":"SRS sintético"}""");
        try
        {
            var id = await CrearEjecucionAsync();
            var e = await ObtenerAsync(id, "UAp-1-G");
            Assert.Equal("SRS_SINTETICO.md", e.SrsReferencia!.Nombre);
            Assert.Null(e.Documento);
            var descarga = await cliente.GetAsync(R(id, "UAp-1-G", "/srs-referencia"), Ct);
            Assert.Equal(SrsSintetico, await descarga.Content.ReadAsByteArrayAsync(Ct));

            e = await EnviarAsync(HttpMethod.Post, R(id, "UAp-1-G", "/inventario/demostracion"), (object?)null);
            Assert.Equal(("SRS_SINTETICO.md", true, 2), (e.Documento!.Nombre, e.DocumentoConfirmado, e.Funciones.Count));
            Assert.All(e.Funciones, f => Assert.Equal((OrigenFuncion.Precarga, RevisionFuncion.SinRevisar, (bool?)null), (f.Origen, f.Revision, f.Implementada)));

            // Un documento ya adjunto no se reemplaza ni se confirma automáticamente.
            var otra = await CrearEjecucionAsync();
            await SubirAsync(otra, "UAp-1-G", "/documento", SrsSintetico, "Propio.md");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await cliente.PostAsync(R(otra, "UAp-1-G", "/inventario/demostracion"), null, Ct)).StatusCode);
            Assert.False((await ObtenerAsync(otra, "UAp-1-G")).DocumentoConfirmado);
        }
        finally { Directory.Delete(carpeta, recursive: true); }
    }

    [Fact]
    public async Task Uap_exige_srs_confirmado_precarga_y_reinicia_revision_al_cambiar_srs()
    {
        var id = await CrearEjecucionAsync();
        var e = await ObtenerAsync(id, "UAp-1-G");
        Assert.Equal(ModoInventarioDemostracion.Precarga, e.InventarioDemostracion.Modo);
        Assert.True(e.Reglas.RequiereDocumentoConfirmado);

        // Sin SRS confirmado no se importa ni se precarga.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await cliente.PostAsJsonAsync(R(id, "UAp-1-G", "/inventario"), new ImportarInventarioSolicitud("F1"), Json, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await cliente.PostAsync(R(id, "UAp-1-G", "/inventario/demostracion"), null, Ct)).StatusCode);
        // La extracción simulada es exclusiva de ULe-1-G.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SubirCrudoAsync(id, "UAp-1-G", "/extraccion-srs", SrsSintetico, "SRS.md")).StatusCode);

        // SRS sin texto legible: rechazado.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SubirCrudoAsync(id, "UAp-1-G", "/documento", Encoding.UTF8.GetBytes("   "), "SRS.txt")).StatusCode);

        e = await SubirAsync(id, "UAp-1-G", "/documento", SrsSintetico, "SRS-v1.md");
        Assert.False(e.DocumentoConfirmado);
        e = await EnviarAsync(HttpMethod.Put, R(id, "UAp-1-G", "/documento/confirmacion"), new ConfirmacionDocumentoSolicitud(true));
        e = await EnviarAsync(HttpMethod.Post, R(id, "UAp-1-G", "/inventario/demostracion"), (object?)null);
        Assert.Equal(2, e.Funciones.Count);
        Assert.All(e.Funciones, f => Assert.Equal(OrigenFuncion.Precarga, f.Origen));
        // El inventario no se limita a lo encontrado en el SRS: se añade una función existente no descrita.
        e = await EnviarAsync(HttpMethod.Post, R(id, "UAp-1-G", "/inventario"), new ImportarInventarioSolicitud("Función existente fuera del SRS"));
        Assert.Equal(3, e.Funciones.Count);

        foreach (var f in e.Funciones) e = await EnviarAsync(HttpMethod.Put, R(id, "UAp-1-G", $"/funciones/{f.Id}/verificacion"), new VerificacionFuncionSolicitud(true));
        e = await RevisarAsync(id, "UAp-1-G", e.Funciones[0].Id, RevisionFuncion.Documentada, "Sección 3.1");
        e = await RevisarAsync(id, "UAp-1-G", e.Funciones[1].Id, RevisionFuncion.Documentada, null);
        e = await RevisarAsync(id, "UAp-1-G", e.Funciones[2].Id, RevisionFuncion.NoDocumentada, null);
        Assert.Equal((2, 3), (e.Resultado!.A, e.Resultado.B));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, e.Estado);
        var ficha = await cliente.GetAsync(R(id, "UAp-1-G", "/ficha"), Ct);
        Assert.Equal("KEM_Ficha_Completitud_Descripcion.html", ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        // Cambiar el SRS: se reinician revisiones y observaciones, se anula la confirmación y vuelve a Preparar.
        e = await SubirAsync(id, "UAp-1-G", "/documento", SrsSintetico, "SRS-v2.md");
        Assert.Equal(("SRS-v2.md", false, 0, 0), (e.Documento!.Nombre, e.DocumentoConfirmado, e.Paso, e.Revisadas));
        Assert.All(e.Funciones, f => Assert.Equal(("", true), (f.Observacion, f.Implementada == true)));
        Assert.Equal([true, false, false, false], e.PasosPermitidos);
        Assert.Null(e.Resultado);
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, e.Estado);
    }

    [Fact]
    public async Task Reemplazar_recurso_de_demostracion_cambia_la_precarga_sin_reiniciar()
    {
        var id = await CrearEjecucionAsync();
        await SubirAsync(id, "UAp-1-G", "/documento", SrsSintetico, "SRS.md");
        await EnviarAsync(HttpMethod.Put, R(id, "UAp-1-G", "/documento/confirmacion"), new ConfirmacionDocumentoSolicitud(true));

        fabrica.EscribirInventario("UAp-1-G", "Precarga · fixture sintético v2", ["[Sintético] Alta de unidad", "[Sintético] Baja de unidad", "[Sintético] Reasignar unidad"]);
        try
        {
            var e = await ObtenerAsync(id, "UAp-1-G");
            Assert.Equal(3, e.InventarioDemostracion.Funciones);
            e = await EnviarAsync(HttpMethod.Post, R(id, "UAp-1-G", "/inventario/demostracion"), (object?)null);
            Assert.Equal(3, e.Funciones.Count);
            Assert.Equal("Precarga · fixture sintético v2", e.EtiquetaDemostracion);
        }
        finally
        {
            fabrica.EscribirInventario("UAp-1-G", "Precarga · fixture sintético", ["[Sintético] Alta de unidad", "[Sintético] Baja de unidad"]);
        }
    }

    // ───────────── Navegación entre métricas ─────────────

    [Fact]
    public async Task Navegacion_entre_metricas_implementadas_de_distintas_subcaracteristicas()
    {
        var id = await CrearEjecucionAsync();
        var panel = await cliente.GetFromJsonAsync<PanelEjecucionDto>($"/api/v1/ejecuciones/{id}/panel", Json, Ct);
        Assert.Equal(["UAp-1-G", "ULe-1-G", "ULe-3-S"], panel!.OrdenNavegacion);

        var uap = (await cliente.GetFromJsonAsync<NavegacionMetricaDto>($"/api/v1/ejecuciones/{id}/metricas/UAp-1-G", Json, Ct))!;
        Assert.Equal((true, (string?)null, "ULe-1-G"), (uap.Ejecutable, uap.Anterior, uap.Siguiente));
        var ule = (await cliente.GetFromJsonAsync<NavegacionMetricaDto>($"/api/v1/ejecuciones/{id}/metricas/ULe-1-G", Json, Ct))!;
        Assert.Equal(("UAp-1-G", "ULe-3-S"), (ule.Anterior, ule.Siguiente));
    }

    [Fact]
    public async Task Metrica_no_seleccionada_o_sin_procedimiento_devuelve_error()
    {
        var id = await CrearEjecucionAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(R(id, "ULe-2-S", ""), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(R(Guid.NewGuid(), "ULe-1-G", ""), Ct)).StatusCode);
    }

    // ───────────── utilidades ─────────────

    private static string R(Guid id, string metrica, string sufijo) =>
        $"/api/v1/ejecuciones/{id}/metricas/{metrica}/revision-funciones{sufijo}";

    private async Task<Guid> CrearEjecucionAsync()
    {
        var r = await cliente.PostAsJsonAsync("/api/v1/ejecuciones", new CrearEjecucionSolicitud("Producto sintético", null, null), Json, Ct);
        var e = (await r.Content.ReadFromJsonAsync<EjecucionDto>(Json, Ct))!;
        (await cliente.PutAsJsonAsync($"/api/v1/ejecuciones/{e.Id}/seleccion",
            new GuardarSeleccionSolicitud([CodigoSubcaracteristica.AppropriatenessRecognizability, CodigoSubcaracteristica.Learnability], ["UAp-1-G", "ULe-1-G", "ULe-3-S"]),
            Json, Ct)).EnsureSuccessStatusCode();
        return e.Id;
    }

    private async Task<EvaluacionRevisionFuncionesDto> ObtenerAsync(Guid id, string metrica) =>
        (await cliente.GetFromJsonAsync<EvaluacionRevisionFuncionesDto>(R(id, metrica, ""), Json, Ct))!;

    private async Task<EvaluacionRevisionFuncionesDto> EnviarAsync<T>(HttpMethod metodo, string ruta, T cuerpo)
    {
        using var m = new HttpRequestMessage(metodo, ruta);
        if (cuerpo is not null) m.Content = JsonContent.Create(cuerpo, options: Json);
        var r = await cliente.SendAsync(m, Ct);
        if (!r.IsSuccessStatusCode) Assert.Fail($"{metodo} {ruta} → {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync(Ct)}");
        return (await r.Content.ReadFromJsonAsync<EvaluacionRevisionFuncionesDto>(Json, Ct))!;
    }

    private Task<EvaluacionRevisionFuncionesDto> RevisarAsync(Guid id, string metrica, Guid funcion, RevisionFuncion? revision, string? observacion) =>
        EnviarAsync(HttpMethod.Put, R(id, metrica, $"/funciones/{funcion}/revision"), new RevisionFuncionSolicitud(revision, observacion));

    private async Task<HttpResponseMessage> SubirCrudoAsync(Guid id, string metrica, string sufijo, byte[] contenido, string nombre)
    {
        using var form = new MultipartFormDataContent();
        var parte = new ByteArrayContent(contenido);
        parte.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(parte, "archivo", nombre);
        return await cliente.PostAsync(R(id, metrica, sufijo), form, Ct);
    }

    private async Task<EvaluacionRevisionFuncionesDto> SubirAsync(Guid id, string metrica, string sufijo, byte[] contenido, string nombre)
    {
        var r = await SubirCrudoAsync(id, metrica, sufijo, contenido, nombre);
        if (!r.IsSuccessStatusCode) Assert.Fail($"POST {sufijo} → {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync(Ct)}");
        return (await r.Content.ReadFromJsonAsync<EvaluacionRevisionFuncionesDto>(Json, Ct))!;
    }
}

internal static class DocumentosYDemostracionPruebasAccesor
{
    public static byte[] Docx(params string[] parrafos) => Unitarias.DocumentosYDemostracionPruebas.CrearDocx(parrafos);
}
