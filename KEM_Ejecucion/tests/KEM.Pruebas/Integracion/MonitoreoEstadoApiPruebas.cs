using System.Net;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.MonitoreoEstado;

namespace KEM.Pruebas.Integracion;

/// <summary>UOp-5-S (M5) por la API sobre PostgreSQL temporal: flujo, PDF, aislamiento y validaciones.</summary>
public sealed class MonitoreoEstadoApiPruebas(FabricaApiKemProcedimientos fabrica)
    : ProcedimientosApiBase(fabrica), IClassFixture<FabricaApiKemProcedimientos>
{
    private const string M = "UOp-5-S";

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync([CodigoSubcaracteristica.Operability], [M, "UOp-4-S"]);

    private Task<EvaluacionMonitoreoEstadoDto> A(Guid id, AccionMonitoreoEstado a) =>
        AccionAsync<EvaluacionMonitoreoEstadoDto, AccionMonitoreoEstado>(id, M, a);

    [Fact]
    public async Task Precarga_local_de_funciones_propuestas_sin_respuestas_ni_duplicados()
    {
        var ruta = Path.Combine(Fabrica.Carpeta, M, "monitoreo-propuesto.json");
        var id = await NuevaAsync();
        Assert.Equal(0, (await ObtenerAsync<EvaluacionMonitoreoEstadoDto>(id, M)).PropuestasDisponibles);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await AccionFallidaAsync<AccionMonitoreoEstado>(id, M, new MoCargarPropuestas())).Item1);
        Fabrica.EscribirJson(M, "monitoreo-propuesto.json", new
        {
            metrica = M, sistema = "[Sintético] Sistema",
            funciones = new[] { new { nombre = "[Sintético] Consultar A", estadoAComprobar = "Estado A" },
                                new { nombre = "[Sintético] Consultar B", estadoAComprobar = "Estado B" } }
        });
        try
        {
            await A(id, new MoAgregarFuncion("[sintético] consultar a", ["Manual"], null)); // ya registrada manualmente
            var e = await A(id, new MoCargarPropuestas());
            Assert.Equal((2, 2), (e.PropuestasDisponibles, e.B));
            Assert.All(e.Funciones, f => Assert.Null(f.Respuesta));
            Assert.Equal(["Manual"], e.Funciones[0].Estados);           // la entrada manual se conserva
            Assert.Equal(["Estado B"], e.Funciones[1].Estados);
            Assert.Equal("[Sintético] Sistema", e.Sistema);
            e = await A(id, new MoCargarPropuestas());                   // idempotente
            Assert.Equal(2, e.B);
            Assert.Equal("Las funciones propuestas ya estaban registradas.", e.Mensaje);
            Assert.Null(e.Resultado);
        }
        finally { File.Delete(ruta); }
    }

    [Fact]
    public async Task Flujo_completo_resultado_y_ficha_pdf()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionMonitoreoEstadoDto>(id, M);
        Assert.Equal((0, 0, null), (e.Paso, e.B, e.Encabezado.Alcance)); // sin datos precargados (como el prototipo)
        Assert.Equal([true, false, false], e.PasosPermitidos);

        await A(id, new MoDatos("[Sintético] Sistema", "Evaluador sintético"));
        await A(id, new MoAgregarFuncion("[Sintético] Registro de pedido", ["Pendiente", "Aprobado"], "Seguimiento"));
        e = await A(id, new MoAgregarFuncion("[Sintético] Despacho", ["En ruta"], null));
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, await EstadoPanelAsync(id, M));
        e = await A(id, new MoNavegar(1));
        await A(id, new MoResponder(e.Funciones[0].Id, true));
        e = await A(id, new MoObservar(e.Funciones[1].Id, "No muestra el estado"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await FichaAsync(id, M)).StatusCode);
        e = await A(id, new MoResponder(e.Funciones[1].Id, false));
        Assert.Equal((1, 2, "50 %", "1 / 2"), (e.Resultado!.A, e.Resultado.B, e.Resultado.Valor, e.Resultado.Detalle));
        e = await A(id, new MoNavegar(2));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, M));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id, "UOp-4-S")); // aislamiento

        var ficha = await FichaAsync(id, M);
        ficha.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", ficha.Content.Headers.ContentType?.MediaType);
        Assert.Equal("KEM_M5_Ficha_de_observacion.pdf",
            ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var pdf = Encoding.ASCII.GetString(await ficha.Content.ReadAsByteArrayAsync(Ct));
        Assert.StartsWith("%PDF-1.4", pdf);
        Assert.Contains("/BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding", pdf);
        // «A = 1 | B = 2 | X = A/B = 0.5 (50 %)» en hexadecimal WinAnsi (el ajuste de líneas del prototipo colapsa espacios).
        Assert.Contains(Hex("A = 1 | B = 2 | X = A/B = 0.5 (50 %)"), pdf);
    }

    private static string Hex(string s) => string.Concat(Encoding.Latin1.GetBytes(s).Select(b => b.ToString("x2")));

    [Fact]
    public async Task Validaciones_y_otra_ejecucion_no_cambia()
    {
        var id1 = await NuevaAsync();
        var id2 = await NuevaAsync();
        Assert.Equal(EvaluacionMonitoreoEstado.MensajeSinFunciones,
            (await AccionFallidaAsync<AccionMonitoreoEstado>(id1, M, new MoNavegar(1))).Detalle);
        await A(id1, new MoAgregarFuncion("Pedido", ["E"], null));
        Assert.Equal(EvaluacionMonitoreoEstado.MensajeFuncionRepetida,
            (await AccionFallidaAsync<AccionMonitoreoEstado>(id1, M, new MoAgregarFuncion("pedido", ["E"], null))).Detalle);
        Assert.Equal(0, (await ObtenerAsync<EvaluacionMonitoreoEstadoDto>(id2, M)).B);
        var e = await A(id1, new MoNuevaEvaluacion());
        Assert.Equal(0, e.B);
    }
}
