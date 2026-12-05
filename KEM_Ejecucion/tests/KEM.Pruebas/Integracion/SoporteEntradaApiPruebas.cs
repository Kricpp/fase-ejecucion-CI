using System.Net;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.SoporteEntrada;

namespace KEM.Pruebas.Integracion;

/// <summary>UOp-9-S (M9) por la API sobre PostgreSQL temporal: flujo, X = A/B, ficha HTML, aislamiento y alcance.</summary>
public sealed class SoporteEntradaApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string M = "UOp-9-S";

    public SoporteEntradaApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica) => EscribirAlcance("[Sintético] Sistema A");

    private void EscribirAlcance(string sistema) => Fabrica.EscribirJson(M, "alcance.json", new
    {
        metrica = M, etiqueta = "Fixture sintético UOp-9-S", ilustrativo = false, sintetico = true, sistema,
        formasEntrada = new[] { "Teclado", "Mouse" },
        modulos = new[] { new { id = "m1", nombre = "[Sintético] Módulo" } },
        funciones = new object[]
        {
            new { id = "f1", modulo = "m1", nombre = "[Sintético] <b>Consultar</b>", priorizada = true },
            new { id = "f2", modulo = "m1", nombre = "[Sintético] Registrar", priorizada = true },
            new { id = "f3", modulo = "m1", nombre = "[Sintético] No priorizada", priorizada = false },
        }
    });

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync([CodigoSubcaracteristica.Operability], [M]);

    private Task<EvaluacionSoporteEntradaDto> A(Guid id, AccionSoporteEntrada a) =>
        AccionAsync<EvaluacionSoporteEntradaDto, AccionSoporteEntrada>(id, M, a);

    [Fact]
    public async Task Flujo_completo_resultado_y_ficha()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionSoporteEntradaDto>(id, M);
        Assert.Equal((2, 0, 2, EstadoMetricaEjecucion.Pendiente), (e.Total, e.Revisadas, e.B, e.Encabezado.Estado));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await FichaAsync(id, M)).StatusCode);
        var (estado, detalle) = await AccionFallidaAsync<AccionSoporteEntrada>(id, M, new SeNavegar(1));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, EvaluacionSoporteEntrada.MensajePendientes(2)), (estado, detalle));
        (_, detalle) = await AccionFallidaAsync<AccionSoporteEntrada>(id, M, new SeRevisar("f1", true));
        Assert.Equal(EvaluacionSoporteEntrada.MensajeMarcaRequerida, detalle);

        await A(id, new SeMarcar("f1", GrupoSoporte.Soporta, "Teclado", true));
        await A(id, new SeMarcar("f1", GrupoSoporte.Soporta, "Mouse", true));
        await A(id, new SeRevisar("f1", true));
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, await EstadoPanelAsync(id, M));
        await A(id, new SeMarcar("f2", GrupoSoporte.Soporta, "Teclado", true));
        await A(id, new SeMarcar("f2", GrupoSoporte.Falta, "Mouse", true));
        await A(id, new SeObservar("f2", "<i>Selección</i> con puntero"));
        e = await A(id, new SeRevisar("f2", true));
        Assert.Equal((1, 2, 0.5m, "50 %", "1 / 2"), (e.Resultado!.A, e.Resultado.B, e.Resultado.X, e.Resultado.Valor, e.Resultado.Detalle));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, M));
        Assert.Equal(1, (await A(id, new SeNavegar(1))).Paso);

        var ficha = await FichaAsync(id, M);
        Assert.Equal("Ficha_M9_Input_Device_Support.html",
            ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var html = Encoding.UTF8.GetString(await ficha.Content.ReadAsByteArrayAsync(Ct));
        Assert.Contains("<strong>50 %</strong><span>1 / 2</span>", html);
        Assert.Contains(WebUtility.HtmlEncode("[Sintético] <b>Consultar</b>"), html);
        Assert.DoesNotContain("<b>Consultar</b>", html);
        Assert.Contains(WebUtility.HtmlEncode("<i>Selección</i> con puntero"), html);
        Assert.Contains("Requieren soporte adicional · 1", html);

        e = await A(id, new SeFormas(["Teclado"], null)); // cambia el conjunto: todas sin revisar
        Assert.Equal((0, (ResultadoMedidaDto?)null, EstadoMetricaEjecucion.EnProgreso), (e.Revisadas, e.Resultado, await EstadoPanelAsync(id, M)));
    }

    [Fact]
    public async Task Funciones_y_reinicio()
    {
        var id = await NuevaAsync();
        var e = await A(id, new SeGuardarFuncion(null, "m1", "[Sintético] Nueva"));
        await A(id, new SeGuardarFuncion(null, "m1", "[Sintético] Otra")); // ids consecutivos distintos (I-02)
        var (_, detalle) = await AccionFallidaAsync<AccionSoporteEntrada>(id, M, new SeGuardarFuncion(null, "m1", "[sintético] nueva"));
        Assert.Equal(EvaluacionSoporteEntrada.MensajeFuncionDuplicada, detalle);
        var nueva = e.Funciones.Single(f => f.Nombre == "[Sintético] Nueva");
        e = await A(id, new SeEliminarFuncion(nueva.Id));
        Assert.Equal(3, e.Total);
        await A(id, new SeMarcar("f1", GrupoSoporte.Soporta, "Teclado", true));
        e = await A(id, new SeReiniciar());
        Assert.All(e.Funciones, f => Assert.Equal((0, false), (f.Soporta.Count, f.Revisada)));
    }

    [Fact]
    public async Task Aislamiento_y_reemplazo_del_alcance()
    {
        var id1 = await NuevaAsync();
        var id2 = await NuevaAsync();
        await A(id1, new SeIndicacionesVistas());
        await A(id1, new SeMarcar("f1", GrupoSoporte.Soporta, "Teclado", true));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id2, M));
        Assert.Empty((await ObtenerAsync<EvaluacionSoporteEntradaDto>(id2, M)).Funciones[0].Soporta);
        try
        {
            EscribirAlcance("[Sintético] Sistema B");
            var e = await ObtenerAsync<EvaluacionSoporteEntradaDto>(id1, M);
            Assert.True(e.Encabezado.Alcance!.ActualizacionDisponible);
            Assert.Single(e.Funciones[0].Soporta); // la evaluación existente no cambia
            e = await A(id1, new SeCargarAlcance());
            Assert.Equal(("[Sintético] Sistema B", 0, true), (e.Sistema, e.Funciones[0].Soporta.Count, e.IndicacionesVistas));
        }
        finally { EscribirAlcance("[Sintético] Sistema A"); }
    }
}
