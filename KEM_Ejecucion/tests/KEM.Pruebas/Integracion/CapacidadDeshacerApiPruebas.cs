using System.Net;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.CapacidadDeshacer;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Pruebas.Integracion;

/// <summary>UOp-6-S (M6) por la API sobre PostgreSQL temporal: flujo, ficha HTML, B = 0, aislamiento y recurso reemplazable.</summary>
public sealed class CapacidadDeshacerApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string M = "UOp-6-S";

    public CapacidadDeshacerApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica) => EscribirAlcance("[Sintético] Sistema A");

    private void EscribirAlcance(string sistema)
    {
        Fabrica.EscribirImagen(M, "t1.png");
        Fabrica.EscribirJson(M, "alcance.json", new
        {
            metrica = M, etiqueta = "Fixture sintético UOp-6-S", ilustrativo = false, sintetico = true, sistema, fuente = "Inventario sintético",
            modulos = new object[] { new { id = "m", nombre = "[Sintético] Módulo" } },
            tareas = new object[]
            {
                new { id = "t1", modulo = "m", nombre = "[Sintético] Eliminar <registro>", criticidad = "Alta", frecuencia = "Baja", priorizada = true, pasos = new[] { "Abrir", "Eliminar" }, captura = "t1.png" },
                new { id = "t2", modulo = "m", nombre = "[Sintético] Editar", criticidad = "Media", frecuencia = "Alta", priorizada = true, pasos = new[] { "Editar" } },
                new { id = "t3", modulo = "m", nombre = "[Sintético] Excluida", criticidad = "Baja", frecuencia = "Baja", priorizada = false, pasos = new[] { "x" } },
            }
        });
    }

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync([CodigoSubcaracteristica.Operability], [M]);

    private Task<EvaluacionCapacidadDeshacerDto> A(Guid id, AccionCapacidadDeshacer a) =>
        AccionAsync<EvaluacionCapacidadDeshacerDto, AccionCapacidadDeshacer>(id, M, a);

    [Fact]
    public async Task Flujo_completo_resultado_ficha_html_y_recuperacion()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionCapacidadDeshacerDto>(id, M);
        Assert.Equal((0, 2, 2, "Inventario sintético", EstadoMetricaEjecucion.Pendiente), (e.Paso, e.Total, e.TareasAlcanceConfigurado, e.Fuente, e.Encabezado.Estado));
        Assert.Equal((OrigenImagen.Demostracion, true), (e.Tareas[0].Captura!.Origen, e.Tareas[0].CapturaReferencia));
        Assert.Null(e.Tareas[1].Captura);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await FichaAsync(id, M)).StatusCode);

        var (estado, detalle) = await AccionFallidaAsync<AccionCapacidadDeshacer>(id, M, new UdNavegar(1));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "Responda las 2 tareas que faltan antes de continuar."), (estado, detalle));

        await A(id, new UdDatos("Evaluador sintético", "2026-12-04"));
        await A(id, new UdResponder("t1", PreguntaDeshacer.Deshacer, false));
        await A(id, new UdResponder("t1", PreguntaDeshacer.Confirmar, true));
        await A(id, new UdObservar("t1", "Pide confirmación"));
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, await EstadoPanelAsync(id, M));
        await A(id, new UdResponder("t2", PreguntaDeshacer.Deshacer, false));
        await A(id, new UdResponder("t2", PreguntaDeshacer.Confirmar, false));
        e = await A(id, new UdResponder("t2", PreguntaDeshacer.Necesita, true));
        Assert.Equal((1, 2, "50 %", "1 / 2 · X = 0.500"), (e.Resultado!.A, e.Resultado.B, e.Resultado.Valor, e.Resultado.Detalle));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, M));
        e = await A(id, new UdNavegar(1));
        Assert.Equal(1, e.Paso);
        Assert.Equal(e.Resultado, (await ObtenerAsync<EvaluacionCapacidadDeshacerDto>(id, M)).Resultado);

        var ficha = await FichaAsync(id, M);
        Assert.Equal("Ficha_KEM_UOp-6-S.html",
            ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var html = Encoding.UTF8.GetString(await ficha.Content.ReadAsByteArrayAsync(Ct));
        Assert.Contains("<h1>Capacidad de deshacer · UOp-6-S</h1>", html);
        Assert.Contains("<b>X = A / B: 1 / 2 = 0.500 (50.0 %).</b>", html);
        Assert.Contains(WebUtility.HtmlEncode("[Sintético] Eliminar <registro>"), html); // texto escapado
        Assert.Contains("<td>No</td><td>Sí</td><td>Ya tiene</td><td>1</td><td>1</td><td>" + WebUtility.HtmlEncode("Pide confirmación") + "</td>", html);
        Assert.Contains("<b>Fecha:</b> 2026-12-04", html);
    }

    [Fact]
    public async Task B_cero_no_aplicable_y_nueva_evaluacion()
    {
        var id = await NuevaAsync();
        foreach (var t in new[] { "t1", "t2" })
        {
            await A(id, new UdResponder(t, PreguntaDeshacer.Deshacer, false));
            await A(id, new UdResponder(t, PreguntaDeshacer.Confirmar, false));
            await A(id, new UdResponder(t, PreguntaDeshacer.Necesita, false));
        }
        var e = await ObtenerAsync<EvaluacionCapacidadDeshacerDto>(id, M);
        Assert.Equal((false, "No aplica", 2), (e.Resultado!.Aplica, e.Resultado.Valor, e.FueraDeB));
        Assert.Equal(EstadoMetricaEjecucion.NoAplicable, await EstadoPanelAsync(id, M));
        var html = Encoding.UTF8.GetString(await (await FichaAsync(id, M)).Content.ReadAsByteArrayAsync(Ct));
        Assert.Contains("No aplica (B = 0)", html);
        e = await A(id, new UdNuevaEvaluacion());
        Assert.Equal((2, 2, ""), (e.Total, e.Pendientes, e.Evaluador));
        Assert.NotEqual(EstadoMetricaEjecucion.NoAplicable, await EstadoPanelAsync(id, M));
    }

    [Fact]
    public async Task Aislamiento_y_reemplazo_del_inventario()
    {
        var id1 = await NuevaAsync();
        var id2 = await NuevaAsync();
        await A(id1, new UdIndicacionesVistas());
        await A(id1, new UdResponder("t1", PreguntaDeshacer.Deshacer, true));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id2, M));
        Assert.Null((await ObtenerAsync<EvaluacionCapacidadDeshacerDto>(id2, M)).Tareas[0].Deshacer);
        try
        {
            EscribirAlcance("[Sintético] Sistema B");
            var e = await ObtenerAsync<EvaluacionCapacidadDeshacerDto>(id1, M);
            Assert.True(e.Encabezado.Alcance!.ActualizacionDisponible);
            Assert.Equal(("[Sintético] Sistema A", "[Sintético] Sistema B"), (e.Sistema, e.SistemaAlcanceConfigurado));
            e = await A(id1, new UdCargarAlcance());
            Assert.Equal(("[Sintético] Sistema B", 2, true), (e.Sistema, e.Pendientes, e.IndicacionesVistas));
        }
        finally { EscribirAlcance("[Sintético] Sistema A"); }
    }
}
