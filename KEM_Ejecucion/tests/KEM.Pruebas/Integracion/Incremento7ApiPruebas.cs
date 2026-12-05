using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Pruebas.Unitarias;

namespace KEM.Pruebas.Integracion;

/// <summary>
/// Incremento 7 con los recursos REALES extraídos de los prototipos (copiados de <c>datos-demostracion</c> a una carpeta
/// temporal): conservación de los datos precargados, fórmulas, exportaciones, fichas y aislamiento entre métricas.
/// </summary>
public sealed class Incremento7ApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string Uap2 = "UAp-2-S", Uap3 = "UAp-3-S", Ule3 = "ULe-3-S", Uop1 = "UOp-1-G", Uop2 = "UOp-2-G", Uin1 = "UIn-1-S";
    private readonly string origen;

    public Incremento7ApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica)
    {
        origen = Path.Combine(DocumentosYDemostracionPruebas.BuscarRaiz(), "datos-demostracion");
        foreach (var metrica in new[] { Uap2, Uap3, Ule3, Uop1, Uop2, Uin1 })
            foreach (var archivo in Directory.GetFiles(Path.Combine(origen, metrica), "*", SearchOption.AllDirectories))
                Copiar(archivo);
        Copiar(Path.Combine(origen, "srs", "UAp-2-S.json"));
        Copiar(Path.Combine(origen, "srs", "SRS_SIGES_Gestion_Comercial.docx"));
    }

    private void Copiar(string archivo)
    {
        var destino = Path.Combine(Fabrica.Carpeta, Path.GetRelativePath(origen, archivo));
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        File.Copy(archivo, destino, overwrite: true);
    }

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync(
        [CodigoSubcaracteristica.AppropriatenessRecognizability, CodigoSubcaracteristica.Learnability, CodigoSubcaracteristica.Operability, CodigoSubcaracteristica.Aesthetics],
        [Uap2, Uap3, Ule3, Uop1, Uop2, Uin1]);

    private Task<EvaluacionRevisionDto> Rv(Guid id, string metrica, AccionRevision a) => AccionAsync<EvaluacionRevisionDto, AccionRevision>(id, metrica, a);

    private List<string> Prioridades(string metrica) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(origen, metrica, "alcance.json"))).RootElement.GetProperty("prioridades")
            .EnumerateArray().Select(x => x.GetString()!).ToList();

    private async Task ExportacionesYFichaAsync(Guid id, string metrica, params string[] formatos)
    {
        Assert.Equal(HttpStatusCode.OK, (await FichaAsync(id, metrica)).StatusCode);
        foreach (var f in formatos)
            Assert.Equal(HttpStatusCode.OK, (await Cliente.GetAsync($"/api/v1/ejecuciones/{id}/metricas/{metrica}/procedimiento/exportar/{f}", Ct)).StatusCode);
    }

    [Fact]
    public async Task UAp_2_S_conserva_24_tareas_y_12_priorizadas_excluye_no_necesita_y_exporta_el_srs()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionRevisionDto>(id, Uap2);
        Assert.Equal(Prioridades(Uap2), e.Items.Select(i => i.Id));
        Assert.Empty(e.Seleccion);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AccionFallidaAsync(id, Uap2, (AccionRevision)new RvPriorizar())).Estado);

        e = await Rv(id, Uap2, new RvCargar());
        var catalogo = (await Cliente.GetFromJsonAsync<CatalogoRevisionDto>(R(id, Uap2, "/catalogo?categoria=ALL&texto=&pagina=0"), Json, Ct))!;
        Assert.Equal(24, catalogo.Total);
        e = await Rv(id, Uap2, new RvPriorizar());
        Assert.Equal(12, e.Seleccion.Count);
        e = await Rv(id, Uap2, new RvConfirmar(true));
        e = await Rv(id, Uap2, new RvComenzar());
        Assert.Equal(2, e.Paso);

        var ids = e.Seleccion.ToList();
        e = await Rv(id, Uap2, new RvResponder(ids[0], "demo", "covered"));
        e = await Rv(id, Uap2, new RvResponder(ids[1], "demo", "not_needed"));
        Assert.False(e.PasosPermitidos[3]);
        foreach (var x in ids.Skip(2)) e = await Rv(id, Uap2, new RvResponder(x, "demo", "missing"));
        e = await Rv(id, Uap2, new RvAnotar(ids[0], null, "Sección 3 del manual"));
        Assert.Equal((1, 11, 1), (e.A, e.B, e.Excluidos));
        Assert.Equal("0.091", e.Resultado!.Valor);
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, Uap2));

        await ExportacionesYFichaAsync(id, Uap2, "json", "csv");
        var srs = await Cliente.GetAsync(R(id, Uap2, "/exportar/srs"), Ct);
        Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(origen, "srs", "SRS_SIGES_Gestion_Comercial.docx"), Ct), await srs.Content.ReadAsByteArrayAsync(Ct));
        var json = JsonDocument.Parse(await Cliente.GetStringAsync(R(id, Uap2, "/exportar/json"), Ct)).RootElement;
        Assert.Equal((1, 11), (json.GetProperty("A").GetInt32(), json.GetProperty("B").GetInt32()));
    }

    [Fact]
    public async Task UAp_3_S_cuatro_paginas_captura_solo_con_si_y_resultado_a_sobre_b()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionRevisionDto>(id, Uap3);
        Assert.Equal(["PE01", "PE02", "PE03", "PE04"], e.Items.Select(i => i.Id));
        Assert.Equal("https://siges.tsolperu.com/", e.Items[0].Texto("url"));
        Assert.Equal(4, e.Seleccion.Count);
        e = await Rv(id, Uap3, new RvComenzar());
        Assert.True(e.Confirmada);

        e = await Rv(id, Uap3, new RvResponder("PE02", "purpose", "no"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AccionFallidaAsync(id, Uap3, (AccionRevision)new RvAnotar("PE02", null, "x"))).Estado);
        e = await Rv(id, Uap3, new RvResponder("PE01", "purpose", "yes"));
        e = await AccionConImagenAsync<EvaluacionRevisionDto, AccionRevision>(id, Uap3, new RvAdjuntarEvidencia("PE01", null));
        e = await Rv(id, Uap3, new RvAnotar("PE01", null, "Encabezado principal"));
        Assert.NotNull(e.Respuestas["PE01"].Evidencia);
        // Cambiar a «No» descarta la captura y la observación (regla del prototipo).
        e = await Rv(id, Uap3, new RvResponder("PE01", "purpose", "no"));
        Assert.Null(e.Respuestas["PE01"].Evidencia);
        e = await Rv(id, Uap3, new RvResponder("PE01", "purpose", "yes"));
        foreach (var x in new[] { "PE03", "PE04" }) e = await Rv(id, Uap3, new RvResponder(x, "purpose", "no"));
        Assert.Equal("0.250", e.Resultado!.Valor);
        await ExportacionesYFichaAsync(id, Uap3, "json", "csv");
    }

    [Fact]
    public async Task ULe_3_S_consulta_simulada_catalogo_1203_y_justificacion_de_no_es_posible()
    {
        var id = await NuevaAsync();
        var e = await Rv(id, Ule3, new RvCargar());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AccionFallidaAsync(id, Ule3, (AccionRevision)new RvPriorizar())).Estado);
        e = await Rv(id, Ule3, new RvCargar());
        var cat = (await Cliente.GetFromJsonAsync<CatalogoRevisionDto>(R(id, Ule3, "/catalogo?categoria=ERROR&texto=&pagina=0"), Json, Ct))!;
        Assert.Equal((745, 1203, 15), (cat.Total, cat.Categorias.Values.Sum(), cat.Elementos.Count));
        Assert.Equal((25, 399, 27), (cat.Categorias["EXITO"], cat.Categorias["PENDIENTE"], cat.Categorias["ERROR_TECNICO"]));
        e = await Rv(id, Ule3, new RvPriorizar());
        Assert.Equal(Prioridades(Ule3), e.Seleccion);
        e = await Rv(id, Ule3, new RvConfirmar(true));
        e = await Rv(id, Ule3, new RvComenzar());

        var ids = e.Seleccion.ToList();
        e = await Rv(id, Ule3, new RvResponder(ids[0], "cause", "yes"));
        e = await Rv(id, Ule3, new RvResponder(ids[0], "solution", "na"));
        Assert.DoesNotContain(ids[0], e.Contestados); // «No es posible» exige justificación
        e = await Rv(id, Ule3, new RvAnotar(ids[0], "No existe una acción del usuario.", null));
        Assert.Contains(ids[0], e.Cumplen);
        foreach (var x in ids.Skip(1))
        {
            e = await Rv(id, Ule3, new RvResponder(x, "cause", "yes"));
            e = await Rv(id, Ule3, new RvResponder(x, "solution", x == ids[1] ? "yes" : "no"));
        }
        Assert.Equal((2, 12), (e.Resultado!.A, e.Resultado.B));
        Assert.Equal("0.167", e.Resultado.Valor);
        await ExportacionesYFichaAsync(id, Ule3, "json", "csv");
    }

    [Fact]
    public async Task UOp_2_G_preguntas_segun_funciones_del_mensaje_y_aislamiento_de_ULe_3_S()
    {
        var id = await NuevaAsync();
        await Rv(id, Uop2, new RvCargar());
        await Rv(id, Uop2, new RvCargar());
        var cat = (await Cliente.GetFromJsonAsync<CatalogoRevisionDto>(R(id, Uop2, "/catalogo?categoria=RECOVERED&texto=&pagina=0"), Json, Ct))!;
        Assert.Equal(354, cat.Categorias.Values.Sum());
        var e = await Rv(id, Uop2, new RvPriorizar());
        Assert.Equal(12, e.Seleccion.Count);
        Assert.Equal(2, e.Items.Count(i => i.Preguntas.Contains("instruction")));
        Assert.All(e.Items, i => Assert.Contains("outcome", i.Preguntas));
        e = await Rv(id, Uop2, new RvConfirmar(true));
        e = await Rv(id, Uop2, new RvComenzar());
        var sinInstruccion = e.Items.First(i => !i.Preguntas.Contains("instruction"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await AccionFallidaAsync(id, Uop2, (AccionRevision)new RvResponder(sinInstruccion.Id, "instruction", "yes"))).Estado);
        foreach (var i in e.Items)
            foreach (var p in i.Preguntas)
                e = await Rv(id, Uop2, new RvResponder(i.Id, p, "yes"));
        Assert.Equal("1.000", e.Resultado!.Valor);

        // Aislamiento: ULe-3-S y las demás métricas no cambian.
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, Uop2));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id, Ule3));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id, Uop1));
        Assert.Equal(0, (await ObtenerAsync<EvaluacionRevisionDto>(id, Ule3)).Cargas);
        await ExportacionesYFichaAsync(id, Uop2, "json", "csv");

        // Reinicio independiente.
        e = await Rv(id, Uop2, new RvReiniciar());
        Assert.Equal((0, false, 1), (e.Cargas, e.Priorizada, e.Paso));
    }

    [Fact]
    public async Task UOp_1_G_agrupa_seis_tareas_con_61_capturas_y_calcula_uno_menos_a_sobre_b()
    {
        Task<EvaluacionConsistenciaOperativaDto> Co(Guid i, AccionConsistenciaOperativa a) =>
            AccionAsync<EvaluacionConsistenciaOperativaDto, AccionConsistenciaOperativa>(i, Uop1, a);
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionConsistenciaOperativaDto>(id, Uop1);
        Assert.Equal(["T01", "T02", "T03", "T04", "T05", "T06"], e.Tareas.Select(t => t.Id));
        var imagenes = e.Tareas.SelectMany(t => t.Pasos).SelectMany(p => p.Imagenes).ToList();
        Assert.Equal(61, imagenes.Count);
        Assert.Equal(["g1", "g2"], e.Grupos.Select(g => g.Id));
        Assert.Equal(HttpStatusCode.OK, (await Cliente.GetAsync(R(id, Uop1, $"/imagenes/Demostracion/{imagenes[1].Archivo}"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AccionFallidaAsync(id, Uop1, (AccionConsistenciaOperativa)new CoConfirmar())).Estado);

        e = await Co(id, new CoCrearGrupo());
        Assert.Equal(3, e.Grupos.Count);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AccionFallidaAsync(id, Uop1, (AccionConsistenciaOperativa)new CoCrearGrupo())).Estado);
        e = await Co(id, new CoAgruparPorTipo());
        Assert.True(e.GruposValidos);
        e = await Co(id, new CoConfirmar());
        e = await Co(id, new CoResponder("registrar", "behavior"));
        Assert.DoesNotContain("registrar", e.GruposRespondidos); // falta marcar las tareas con diferencias
        e = await Co(id, new CoMarcarAfectada("registrar", "T01", true));
        e = await Co(id, new CoMarcarAfectada("registrar", "T02", true));
        e = await Co(id, new CoAnotar("registrar", "Botón Nuevo frente a Registrar."));
        e = await Co(id, new CoResponder("consultar", "similar"));
        Assert.Equal((2, 6), (e.A, e.B));
        Assert.Equal("0.667", e.Resultado!.Valor);
        await ExportacionesYFichaAsync(id, Uop1, "json", "csv");

        // Cambiar la distribución reinicia las respuestas (regla del prototipo).
        e = await Co(id, new CoAsignar("T06", "registrar"));
        Assert.Empty(e.Respuestas);
        Assert.False(e.Confirmada);
    }

    [Fact]
    public async Task UIn_1_S_cinco_capturas_calista_con_umbral_del_prototipo_sin_redondear()
    {
        Task<EvaluacionEsteticaInterfazDto> Ei(Guid i, AccionEsteticaInterfaz a) =>
            AccionAsync<EvaluacionEsteticaInterfazDto, AccionEsteticaInterfaz>(i, Uin1, a);
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionEsteticaInterfazDto>(id, Uin1);
        Assert.Equal(["F01", "F02", "F03", "F04", "F05"], e.Pantallas.Select(p => p.Id));
        Assert.Equal(("B", 5d), (e.Rigor, e.Umbral));
        Assert.Equal(4.794453144073486, e.Pantallas[0].Puntaje);
        foreach (var p in e.Pantallas)
            Assert.Equal(HttpStatusCode.OK, (await Cliente.GetAsync(R(id, Uin1, $"/imagenes/Demostracion/{p.Archivo}"), Ct)).StatusCode);
        e = await Ei(id, new EiConfirmar());
        Assert.False(e.PasosPermitidos[3]);
        e = await Ei(id, new EiConsultar());
        Assert.Equal((0, 5), (e.A, e.B));
        Assert.Equal("0.000", e.Resultado!.Valor);
        await ExportacionesYFichaAsync(id, Uin1, "json", "csv");

        e = await Ei(id, new EiSeleccionar("F01", false));
        Assert.Equal((false, false, 1), (e.Confirmada, e.Consultada, e.Paso));
        Assert.Equal(4, e.B);
    }
}
