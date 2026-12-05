using System.Net;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.ConsistenciaApariencia;

namespace KEM.Pruebas.Integracion;

/// <summary>UOp-8-S (M8) por la API sobre PostgreSQL temporal: flujo, X = 1 − A/B, ficha HTML, aislamiento y alcance.</summary>
public sealed class ConsistenciaAparienciaApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string M = "UOp-8-S";

    public ConsistenciaAparienciaApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica) => EscribirAlcance("[Sintético] Sistema A");

    private void EscribirAlcance(string sistema)
    {
        foreach (var i in new[] { 1, 2, 3, 4 }) Fabrica.EscribirImagen(M, $"ui{i}.png");
        Fabrica.EscribirJson(M, "alcance.json", new
        {
            metrica = M, etiqueta = "Fixture sintético UOp-8-S", ilustrativo = false, sintetico = true, sistema, alcance = "[Sintético] Alcance",
            pantallas = new[] { 1, 2, 3, 4 }.Select(i => new { id = $"UI-{i}", nombre = $"[Sintético] Pantalla {i}", modulo = "Mód", submodulo = "Sub", captura = $"ui{i}.png" }).ToArray(),
            grupos = new[] { new { id = "residual", nombre = "No debe cargarse" } } // M-06
        });
    }

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync([CodigoSubcaracteristica.Operability], [M]);

    private Task<EvaluacionConsistenciaAparienciaDto> A(Guid id, AccionConsistenciaApariencia a) =>
        AccionAsync<EvaluacionConsistenciaAparienciaDto, AccionConsistenciaApariencia>(id, M, a);

    private async Task<(string G1, string G2)> AgruparAsync(Guid id)
    {
        await A(id, new AcCrearGrupo());
        var e = await A(id, new AcCrearGrupo());
        var (g1, g2) = (e.Grupos[0].Id, e.Grupos[1].Id);
        await A(id, new AcEditarGrupo(g1, "[Sintético] Listados", "Comparten tabla"));
        await A(id, new AcEditarGrupo(g2, "[Sintético] Formularios", "Comparten campos"));
        await A(id, new AcMover("UI-1", g1, null));
        await A(id, new AcMover("UI-2", g1, null));
        await A(id, new AcMover("UI-3", g2, null));
        await A(id, new AcMover("UI-4", g2, null));
        return (g1, g2);
    }

    [Fact]
    public async Task Flujo_completo_resultado_y_ficha()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionConsistenciaAparienciaDto>(id, M);
        Assert.Equal((0, 4, 0, EstadoMetricaEjecucion.Pendiente), (e.Paso, e.SinAgrupar.Count, e.Grupos.Count, e.Encabezado.Estado));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await FichaAsync(id, M)).StatusCode);
        var (estado, detalle) = await AccionFallidaAsync<AccionConsistenciaApariencia>(id, M, new AcIrAComparar());
        Assert.Equal((HttpStatusCode.UnprocessableEntity, EvaluacionConsistenciaApariencia.MensajeAgrupacionIncompleta), (estado, detalle));

        var (g1, g2) = await AgruparAsync(id);
        e = await A(id, new AcIrAComparar());
        Assert.Equal((1, 0, 4, 0), (e.Paso, e.A, e.B, e.SinAgrupar.Count));
        await A(id, new AcMarcar("UI-2", true));
        (estado, detalle) = await AccionFallidaAsync<AccionConsistenciaApariencia>(id, M, new AcConfirmarGrupo(g1));
        Assert.Equal(EvaluacionConsistenciaApariencia.MensajeDiscordantesIncompletas, detalle);
        await A(id, new AcAspectos("UI-2", ["Colores"]));
        await A(id, new AcObservar("UI-2", "<b>Encabezado</b> distinto"));
        e = await A(id, new AcConfirmarGrupo(g1));
        Assert.Equal(EvaluacionConsistenciaApariencia.MensajeConfirmado, e.Mensaje);
        Assert.Null(e.Resultado);
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, await EstadoPanelAsync(id, M));
        await A(id, new AcReordenar("UI-4", 0));
        e = await A(id, new AcConfirmarGrupo(g2));
        Assert.Equal((1, 4, 0.75m, "0,75", "75,0 % · X = 1 − 1/4"),
            (e.Resultado!.A, e.Resultado.B, e.Resultado.X, e.Resultado.Valor, e.Resultado.Detalle));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, M));
        await A(id, new AcEvaluador("[Sintético] Evaluador"));

        var ficha = await FichaAsync(id, M);
        Assert.Equal(HttpStatusCode.OK, ficha.StatusCode);
        Assert.Equal("KEM_M8_Ficha_Consistencia_Apariencia.html",
            ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var html = Encoding.UTF8.GetString(await ficha.Content.ReadAsByteArrayAsync(Ct));
        Assert.Contains("data:image/png;base64,", html);
        Assert.Contains(WebUtility.HtmlEncode("<b>Encabezado</b> distinto"), html);
        Assert.DoesNotContain("<b>Encabezado</b>", html);
        Assert.Contains(WebUtility.HtmlEncode("[Sintético] Evaluador"), html);
    }

    [Fact]
    public async Task Aislamiento_y_reemplazo_del_alcance()
    {
        var id1 = await NuevaAsync();
        var id2 = await NuevaAsync();
        await A(id1, new AcIndicacionesVistas());
        await AgruparAsync(id1);
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id2, M));
        Assert.Empty((await ObtenerAsync<EvaluacionConsistenciaAparienciaDto>(id2, M)).Grupos);
        try
        {
            EscribirAlcance("[Sintético] Sistema B");
            var e = await ObtenerAsync<EvaluacionConsistenciaAparienciaDto>(id1, M);
            Assert.True(e.Encabezado.Alcance!.ActualizacionDisponible);
            Assert.Equal(2, e.Grupos.Count); // la evaluación existente no cambia
            e = await A(id1, new AcCargarAlcance());
            Assert.Equal(("[Sintético] Sistema B", 0, true), (e.Sistema, e.Grupos.Count, e.IndicacionesVistas));
        }
        finally { EscribirAlcance("[Sintético] Sistema A"); }
    }

    [Fact]
    public async Task Nueva_evaluacion_conserva_el_inventario()
    {
        var id = await NuevaAsync();
        var (g1, _) = await AgruparAsync(id);
        await A(id, new AcMarcar("UI-1", true));
        var e = await A(id, new AcEliminarGrupo(g1));
        Assert.Equal((1, 2, 0), (e.Grupos.Count, e.SinAgrupar.Count, e.Marcas.Count));
        e = await A(id, new AcNuevaEvaluacion());
        Assert.Equal((0, 4, 0, 0), (e.Grupos.Count, e.Pantallas.Count, e.Marcas.Count, e.Paso));
    }
}
