using System.Text;
using System.Text.RegularExpressions;
using KEM.Aplicacion.Metricas.MonitoreoEstado;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Dominio;
using KEM.Dominio.Metricas.MonitoreoEstado;

namespace KEM.Pruebas.Unitarias;

/// <summary>UOp-5-S (M5): registro de funciones, reglas del formulario, A/B, etapas y generador PDF propio.</summary>
public sealed class MonitoreoEstadoPruebas
{
    private static EvaluacionMonitoreoEstado Nueva() => EvaluacionMonitoreoEstado.Crear(Guid.NewGuid(), "UOp-5-S");

    [Fact]
    public void Validaciones_del_formulario_de_funcion()
    {
        var e = Nueva();
        Assert.Equal(EvaluacionMonitoreoEstado.MensajeFuncionIncompleta, Assert.Throws<ErrorDominio>(() => e.AgregarFuncion("f1", "Pedido", [" "], null)).Message);
        Assert.Equal(EvaluacionMonitoreoEstado.MensajeEstadoRepetido, Assert.Throws<ErrorDominio>(() => e.AgregarFuncion("f1", "Pedido", ["Aprobado", "aprobádo "], null)).Message);
        Assert.Equal(EvaluacionMonitoreoEstado.MensajeMaximoEstados,
            Assert.Throws<ErrorDominio>(() => e.AgregarFuncion("f1", "Pedido", Enumerable.Range(1, 31).Select(i => $"E{i}"), null)).Message);
        e.AgregarFuncion("f1", "Registro de pedido", ["Pendiente", "Aprobado"], "Seguimiento diario");
        Assert.Equal(EvaluacionMonitoreoEstado.MensajeFuncionRepetida,
            Assert.Throws<ErrorDominio>(() => e.AgregarFuncion("f2", "  REGISTRO   de pédido ", ["x"], null)).Message);
    }

    [Fact]
    public void Etapas_A_B_y_edicion_que_exige_verificar_de_nuevo()
    {
        var e = Nueva();
        Assert.Equal(EvaluacionMonitoreoEstado.MensajeSinFunciones, Assert.Throws<ErrorDominio>(() => e.Navegar(1)).Message);
        e.AgregarFuncion("f1", "A", ["e1"], null);
        e.AgregarFuncion("f2", "B", ["e1"], null);
        e.AgregarFuncion("f3", "C", ["e1"], null);
        e.Navegar(1);
        e.Responder("f1", true);
        e.Responder("f2", false);
        Assert.Equal(EvaluacionMonitoreoEstado.MensajeIncompleto, Assert.Throws<ErrorDominio>(() => e.Navegar(2)).Message);
        e.Responder("f3", true);
        var r = ProcedimientoMonitoreoEstado.AResultado(e.Resultado()!);
        Assert.Equal((2, 3, "66.7 %", "2 / 3"), (r.A, r.B, r.Valor, r.Detalle));

        // Solo el motivo: conserva la respuesta. Nombre o estados: la borra.
        Assert.Null(e.EditarFuncion("f1", "A", ["e1"], "nuevo motivo"));
        Assert.True(e.Funcion("f1").Respuesta);
        Assert.Equal(EvaluacionMonitoreoEstado.MensajeFuncionActualizada, e.EditarFuncion("f1", "A", ["e1", "e2"], null));
        Assert.Null(e.Funcion("f1").Respuesta);
        Assert.Null(e.Resultado());
    }

    [Fact]
    public void Reiniciar_respuestas_y_nueva_evaluacion()
    {
        var e = Nueva();
        Assert.Equal("No hay funciones registradas.", Assert.Throws<ErrorDominio>(() => e.ReiniciarRespuestas()).Message);
        e.DefinirDatos("Sis", "Eva");
        e.AgregarFuncion("f1", "A", ["e1"], null);
        e.Responder("f1", true);
        e.ReiniciarRespuestas();
        Assert.Equal((null, 1), (e.Funcion("f1").Respuesta, e.Estado.Paso));
        e.NuevaEvaluacion();
        Assert.Equal(("", "", 0, 0), (e.Estado.Sistema, e.Estado.Evaluador, e.Estado.Funciones.Count, e.Estado.Paso));
    }

    [Fact]
    public void Generador_pdf_produce_un_documento_valido_paginado_y_winansi()
    {
        var p = new GeneradorPdfFicha("OPERABILIDAD  /  UOp-5-S", "KEM | UOp-5-S | Ficha de observación");
        p.Parrafo("Ficha de observación – €", 22, true);
        for (var i = 0; i < 120; i++) p.Parrafo($"Línea {i} con un texto suficientemente largo para comprobar el ajuste de líneas del generador propio.");
        var bytes = p.Documento();
        var pdf = Encoding.ASCII.GetString(bytes);
        Assert.StartsWith("%PDF-1.4\n", pdf);
        Assert.EndsWith("%%EOF\n", pdf);
        var paginas = int.Parse(Regex.Match(pdf, @"/Count (\d+)").Groups[1].Value);
        Assert.True(paginas >= 3);
        // xref: cada desplazamiento apunta al inicio de su objeto.
        var xref = int.Parse(Regex.Match(pdf, @"startxref\n(\d+)").Groups[1].Value);
        var entradas = Regex.Matches(pdf[xref..], @"(\d{10}) 00000 n").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        for (var i = 0; i < entradas.Count; i++) Assert.StartsWith($"{i + 1} 0 obj", pdf[entradas[i]..]);
        // «ó» = 0xF3 y «€» = 0x80 en WinAnsi; «–» = 0x96.
        Assert.Contains("f3", pdf);
        Assert.Contains("2096", pdf);
        Assert.Contains("80>", pdf);
    }
}
