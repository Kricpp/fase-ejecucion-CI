using System.Net;
using System.Text;
using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Pruebas.Unitarias;

namespace KEM.Pruebas.Integracion;

/// <summary>
/// UOp-3-S · Personalización funcional con los recursos REALES extraídos del prototipo (copiados de
/// <c>datos-demostracion/UOp-3-S</c> a una carpeta temporal).
/// </summary>
public sealed class UOp3SApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string Uop3 = "UOp-3-S", Uop2 = "UOp-2-G";

    public UOp3SApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica)
    {
        var origen = Path.Combine(DocumentosYDemostracionPruebas.BuscarRaiz(), "datos-demostracion");
        foreach (var metrica in new[] { Uop3, Uop2 })
            foreach (var archivo in Directory.GetFiles(Path.Combine(origen, metrica), "*", SearchOption.AllDirectories))
            {
                var destino = Path.Combine(Fabrica.Carpeta, Path.GetRelativePath(origen, archivo));
                Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                File.Copy(archivo, destino, overwrite: true);
            }
    }

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync([CodigoSubcaracteristica.Operability], [Uop2, Uop3]);

    private Task<EvaluacionRevisionDto> Rv(Guid id, AccionRevision a) => AccionAsync<EvaluacionRevisionDto, AccionRevision>(id, Uop3, a);

    [Fact]
    public async Task Conserva_las_seis_funciones_del_codigo_y_sus_dos_capturas()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionRevisionDto>(id, Uop3);
        Assert.Equal(["P01", "P02", "P03", "P04", "P05", "C01"], e.Items.Select(i => i.Id));
        Assert.Equal(6, e.Seleccion.Count);
        Assert.Equal("Anticipación del vencimiento de SOAT", e.Items[0].Texto("title"));
        Assert.Equal("https://sigesoas.mimp-qa.sigesonline.com/#", e.Acceso);
        var imagenes = e.Items[5].Datos.GetProperty("images").EnumerateArray().Select(x => x.GetProperty("file").GetString()!).ToList();
        Assert.Equal(["catalogo-datos.png", "catalogo-actividades.png"], imagenes);
        foreach (var f in imagenes)
            Assert.Equal(HttpStatusCode.OK, (await Cliente.GetAsync(R(id, Uop3, $"/imagenes/Demostracion/{f}"), Ct)).StatusCode);
        Assert.Single(e.Preguntas);
        Assert.Equal(3, e.Preguntas[0].Opciones.Count);
    }

    [Fact]
    public async Task Calcula_a_sobre_b_excluye_no_necesita_y_conserva_el_aislamiento()
    {
        var id = await NuevaAsync();
        var otra = await ObtenerAsync<EvaluacionRevisionDto>(id, Uop2);

        var e = await Rv(id, new RvComenzar());
        Assert.True(e.Confirmada);
        e = await Rv(id, new RvResponder("P01", "custom", "yes"));
        e = await AccionConImagenAsync<EvaluacionRevisionDto, AccionRevision>(id, Uop3, new RvAdjuntarEvidencia("P01", null));
        e = await Rv(id, new RvAnotar("P01", null, "Valor editable en Parámetros"));
        Assert.NotNull(e.Respuestas["P01"].Evidencia);
        // «Debería» conserva la observación y descarta la captura; «No necesita» descarta ambas (prototipo).
        e = await Rv(id, new RvResponder("P01", "custom", "should"));
        Assert.Null(e.Respuestas["P01"].Evidencia);
        Assert.Equal("Valor editable en Parámetros", e.Respuestas["P01"].Observacion);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await AccionFallidaAsync(id, Uop3, (AccionRevision)new RvAdjuntarEvidencia("P01", null))).Estado);
        e = await Rv(id, new RvResponder("P01", "custom", "no"));
        Assert.Equal("", e.Respuestas["P01"].Observacion);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AccionFallidaAsync(id, Uop3, (AccionRevision)new RvAnotar("P01", null, "x"))).Estado);

        e = await Rv(id, new RvResponder("P02", "custom", "yes"));
        e = await Rv(id, new RvResponder("P03", "custom", "should"));
        e = await Rv(id, new RvResponder("P04", "custom", "yes"));
        e = await Rv(id, new RvResponder("P05", "custom", "should"));
        Assert.False(e.PasosPermitidos[3]);
        e = await Rv(id, new RvResponder("C01", "custom", "yes"));
        Assert.Equal((3, 5, 1), (e.A, e.B, e.Excluidos));
        Assert.Equal("0.600", e.Resultado!.Valor);
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, Uop3));

        Assert.Equal(HttpStatusCode.OK, (await FichaAsync(id, Uop3)).StatusCode);
        var json = await Cliente.GetAsync($"/api/v1/ejecuciones/{id}/metricas/{Uop3}/procedimiento/exportar/json", Ct);
        Assert.Equal("KEM_UOp-3-S_Flota.json", json.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var informe = JsonDocument.Parse(await json.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal((3, 5), (informe.GetProperty("A").GetInt32(), informe.GetProperty("B").GetInt32()));
        Assert.Equal("DaysToExpireVehicleInspection", informe.GetProperty("items")[1].GetProperty("parameter_names")[0].GetString());
        Assert.False(informe.GetProperty("items")[5].GetProperty("context_images")[0].TryGetProperty("file", out _));
        var csv = await Cliente.GetAsync($"/api/v1/ejecuciones/{id}/metricas/{Uop3}/procedimiento/exportar/csv", Ct);
        Assert.Contains("Captura adicional", Encoding.UTF8.GetString(await csv.Content.ReadAsByteArrayAsync(Ct)));

        // Aislamiento: UOp-2-G no cambia; reiniciar UOp-3-S no toca UOp-2-G.
        var despues = await ObtenerAsync<EvaluacionRevisionDto>(id, Uop2);
        Assert.Equal((otra.Cargas, otra.Seleccion.Count, otra.Respuestas.Count), (despues.Cargas, despues.Seleccion.Count, despues.Respuestas.Count));
        e = await Rv(id, new RvReiniciar());
        Assert.Empty(e.Respuestas);
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id, Uop3));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id, Uop2));
    }

    [Fact]
    public async Task Anade_funciones_valida_el_enlace_y_conserva_el_acceso_al_reiniciar()
    {
        var id = await NuevaAsync();
        var e = await Rv(id, new RvComenzar());
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await AccionFallidaAsync(id, Uop3, (AccionRevision)new RvGuardarAcceso("ftp://x"))).Estado);
        e = await Rv(id, new RvGuardarAcceso("https://flota-qa.example.test/#/private/parameter"));
        Assert.Equal("https://flota-qa.example.test/#", e.Acceso);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AccionFallidaAsync(id, Uop3,
            (AccionRevision)new RvAgregar("Anticipación del vencimiento de SOAT", "Vehículo", "x", null, null))).Estado); // repetida
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AccionFallidaAsync(id, Uop3,
            (AccionRevision)new RvAgregar("Nueva", "Vehículo", "x", null, "https://otro.example.test/#/private/a"))).Estado); // otro ambiente
        e = await Rv(id, new RvAgregar("Formato del reporte de flota", "Reportes", "Elegir las columnas del reporte.", "ReportColumns",
            "https://flota-qa.example.test/#/private/reports"));
        var nueva = e.Items.Last();
        Assert.Equal(7, e.Seleccion.Count);
        Assert.False(e.Confirmada);
        Assert.Equal("/private/reports", nueva.Texto("path"));
        Assert.Equal("user", nueva.Texto("source"));
        Assert.Equal(1, e.Paso);

        e = await Rv(id, new RvReiniciar());
        Assert.Equal(6, e.Items.Count);
        Assert.Equal("https://flota-qa.example.test/#", e.Acceso);
    }
}
