using KEM.Aplicacion.Metricas.CapacidadDeshacer;
using KEM.Dominio;
using KEM.Dominio.Metricas.CapacidadDeshacer;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Pruebas.Unitarias;

/// <summary>UOp-6-S (M6): validación del inventario, reglas de las tres preguntas, A/B/X y B = 0.</summary>
public sealed class CapacidadDeshacerPruebas
{
    private static readonly ModuloDeshacer[] Modulos = [new("m", "[Sintético] Módulo")];

    private static DatosTareaDeshacer T(string id, string crit = "Alta", bool? priorizada = null, string[]? pasos = null, string modulo = "m") =>
        new(id, modulo, $"[Sintético] Tarea {id}", crit, "Media", priorizada, pasos ?? ["Paso 1"], null, false);

    private static EvaluacionCapacidadDeshacer Nueva(params DatosTareaDeshacer[] tareas) =>
        EvaluacionCapacidadDeshacer.Crear(Guid.NewGuid(), "UOp-6-S", "[Sintético] Sistema", null, null, Modulos, tareas, "2026-12-04");

    [Fact]
    public void Tarea_con_referencia_al_manual_no_exige_pasos_ni_niveles()
    {
        var t = new DatosTareaDeshacer("T01", "m", "[Sintético] Tarea", "", "", true, [], null, false, "javascript:alert(1)", "Buscar tarea");
        var tarea = Nueva(t).Estado.Tareas[0];
        Assert.Equal(("", null, "Buscar tarea", 0), (tarea.Criticidad, tarea.ManualUrl, tarea.Consulta, tarea.Pasos.Count));
        Assert.Throws<ErrorDominio>(() => Nueva(t with { Consulta = null }));
        Assert.Throws<ErrorDominio>(() => Nueva(t with { Criticidad = "Urgente" }));
    }

    [Fact]
    public void Validacion_del_inventario_y_tareas_no_priorizadas()
    {
        Assert.Equal(EvaluacionCapacidadDeshacer.MensajeInventarioIncompleto,
            Assert.Throws<ErrorDominio>(() => EvaluacionCapacidadDeshacer.Crear(Guid.NewGuid(), "UOp-6-S", "S", null, null, null, [], "")).Message);
        Assert.Equal(EvaluacionCapacidadDeshacer.MensajeModulos,
            Assert.Throws<ErrorDominio>(() => EvaluacionCapacidadDeshacer.Crear(Guid.NewGuid(), "UOp-6-S", "S", null, null, [new("m", "A"), new("m", "B")], [], "")).Message);
        Assert.Equal(EvaluacionCapacidadDeshacer.MensajeTarea, Assert.Throws<ErrorDominio>(() => Nueva(T("t1"), T("t1"))).Message);
        Assert.Equal(EvaluacionCapacidadDeshacer.MensajeTarea, Assert.Throws<ErrorDominio>(() => Nueva(T("t1", "Muy alta"))).Message);
        Assert.Equal(EvaluacionCapacidadDeshacer.MensajeTarea, Assert.Throws<ErrorDominio>(() => Nueva(T("t1", pasos: [" "]))).Message);
        Assert.Equal(EvaluacionCapacidadDeshacer.MensajeTarea, Assert.Throws<ErrorDominio>(() => Nueva(T("t1", modulo: "x"))).Message);
        var e = Nueva(T("t1"), T("t2", priorizada: false), T("t3"));
        Assert.Equal(["t1", "t3"], e.Estado.Tareas.Select(t => t.Id));
        Assert.Equal(("Inventario previo", "2026-12-04"), (e.Estado.Fuente, e.Estado.Fecha));
    }

    [Fact]
    public void Necesidad_solo_con_ambas_No_y_se_borra_al_cambiar()
    {
        var e = Nueva(T("t1"));
        Assert.Equal(EvaluacionCapacidadDeshacer.MensajeResponderAnteriores,
            Assert.Throws<ErrorDominio>(() => e.Responder("t1", PreguntaDeshacer.Necesita, true)).Message);
        e.Responder("t1", PreguntaDeshacer.Deshacer, false);
        Assert.False(e.Completa);
        e.Responder("t1", PreguntaDeshacer.Confirmar, false);
        Assert.False(e.Completa); // falta «necesita»
        e.Responder("t1", PreguntaDeshacer.Necesita, true);
        Assert.True(e.Completa);
        e.Responder("t1", PreguntaDeshacer.Confirmar, true);
        Assert.Null(e.Tarea("t1").Necesita);
        Assert.True(e.Completa);
    }

    [Fact]
    public void A_B_X_y_etapas()
    {
        var e = Nueva(T("t1"), T("t2"), T("t3"), T("t4"));
        Assert.Equal("Responda las 4 tareas que faltan antes de continuar.", Assert.Throws<ErrorDominio>(() => e.Navegar(1)).Message);
        // t1: deshacer y confirmar (A, cuenta una sola vez); t2: solo confirmar (A); t3: ninguna, debería (B); t4: ninguna, no debería.
        e.Responder("t1", PreguntaDeshacer.Deshacer, true); e.Responder("t1", PreguntaDeshacer.Confirmar, true);
        e.Responder("t2", PreguntaDeshacer.Deshacer, false); e.Responder("t2", PreguntaDeshacer.Confirmar, true);
        e.Responder("t3", PreguntaDeshacer.Deshacer, false); e.Responder("t3", PreguntaDeshacer.Confirmar, false); e.Responder("t3", PreguntaDeshacer.Necesita, true);
        e.Responder("t4", PreguntaDeshacer.Deshacer, false); e.Responder("t4", PreguntaDeshacer.Confirmar, false); e.Responder("t4", PreguntaDeshacer.Necesita, false);
        var k = e.Conteos();
        Assert.Equal((4, 0, 2, 3, 1, 1), (k.Respondidas, k.Pendientes, k.A, k.B, k.SinProteccion, k.FueraDeB));
        var r = ProcedimientoCapacidadDeshacer.AResultado(e.Resultado()!);
        Assert.Equal(("66.7 %", "2 / 3 · X = 0.667"), (r.Valor, r.Detalle));
        e.Navegar(1);
        // Cambiar una respuesta que deja la tarea incompleta devuelve a Evaluación.
        e.Responder("t4", PreguntaDeshacer.Confirmar, true);
        e.Responder("t4", PreguntaDeshacer.Confirmar, false);
        Assert.Equal(EvaluacionCapacidadDeshacer.PasoEvaluacion, e.Estado.Paso);
    }

    [Fact]
    public void B_cero_no_aplica_y_nueva_evaluacion_conserva_tareas()
    {
        var e = Nueva(T("t1"));
        e.DefinirDatos("Evaluador", "2026-01-02");
        e.Responder("t1", PreguntaDeshacer.Deshacer, false); e.Responder("t1", PreguntaDeshacer.Confirmar, false); e.Responder("t1", PreguntaDeshacer.Necesita, false);
        var r = e.Resultado()!;
        Assert.False(r.Aplica);
        Assert.Equal(("No aplica", "No se identificaron tareas que requieran protección."),
            (ProcedimientoCapacidadDeshacer.AResultado(r).Valor, ProcedimientoCapacidadDeshacer.AResultado(r).Detalle));
        Assert.Throws<ErrorDominio>(() => e.DefinirDatos(null, "02/01/2026"));
        e.NuevaEvaluacion("2026-12-04");
        Assert.Equal(("", "2026-12-04", 1, 1), (e.Estado.Evaluador, e.Estado.Fecha, e.Estado.Tareas.Count, e.Conteos().Pendientes));
        Assert.Null(e.Resultado());
    }

    [Fact]
    public void Inventario_vacio_no_permite_resultados()
    {
        var e = EvaluacionCapacidadDeshacer.Vacia(Guid.NewGuid(), "UOp-6-S", "2026-12-04");
        Assert.Equal(EvaluacionCapacidadDeshacer.MensajeSinTareas, Assert.Throws<ErrorDominio>(() => e.Navegar(1)).Message);
        Assert.False(e.Completa);
        Assert.Null(e.Resultado());
        Assert.Null(e.Estado.Origen);
        _ = ResultadoMedida.Proporcion(0, 0);
    }
}
