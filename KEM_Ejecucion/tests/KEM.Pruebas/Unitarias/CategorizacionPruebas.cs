using KEM.Aplicacion.Metricas.Categorizacion;
using KEM.Dominio;
using KEM.Dominio.Metricas.Categorizacion;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Pruebas.Unitarias;

/// <summary>UOp-7-S (M7): validación del alcance, A = familiar ∧ conveniente, reinicios por edición y zonas.</summary>
public sealed class CategorizacionPruebas
{
    private static readonly PantallaCategorizacion P1 = new("P1", "[Sintético] Pantalla", "Tarea", "Alta", "Alta", ImagenRef.DeDemostracion("p1.svg"));

    private static DatosEstructura X(string id, double[]? zona = null, string pantalla = "P1") =>
        new(id, pantalla, $"[Sintético] {id}", "Sección", "[Sintético] Pantalla", zona ?? [0, 0, 50, 50]);

    private static EvaluacionCategorizacion Nueva(params DatosEstructura[] xs) =>
        EvaluacionCategorizacion.Crear(Guid.NewGuid(), "UOp-7-S", "[Sintético] Sistema", null, [P1], xs);

    [Fact]
    public void Validacion_del_alcance()
    {
        Assert.Equal(EvaluacionCategorizacion.MensajeAlcanceInvalido,
            Assert.Throws<ErrorDominio>(() => EvaluacionCategorizacion.Crear(Guid.NewGuid(), "UOp-7-S", "S", null, null, [])).Message);
        Assert.Equal(EvaluacionCategorizacion.MensajePantallas,
            Assert.Throws<ErrorDominio>(() => EvaluacionCategorizacion.Crear(Guid.NewGuid(), "UOp-7-S", "S", null, [P1, P1], [])).Message);
        Assert.Equal(EvaluacionCategorizacion.MensajePantallas,
            Assert.Throws<ErrorDominio>(() => EvaluacionCategorizacion.Crear(Guid.NewGuid(), "UOp-7-S", "S", null, [P1 with { Captura = null }], [])).Message);
        Assert.Equal(EvaluacionCategorizacion.MensajeEstructuras, Assert.Throws<ErrorDominio>(() => Nueva(X("E1"), X("E1"))).Message);
        Assert.Equal(EvaluacionCategorizacion.MensajeEstructuras, Assert.Throws<ErrorDominio>(() => Nueva(X("E1", pantalla: "P9"))).Message);
        Assert.Equal(EvaluacionCategorizacion.MensajeEstructuras, Assert.Throws<ErrorDominio>(() => Nueva(X("E1", [60, 0, 50, 10]))).Message);
        Assert.Equal(EvaluacionCategorizacion.MensajeEstructuras, Assert.Throws<ErrorDominio>(() => Nueva(X("E1", [0, 0, 0, 10]))).Message);
        Assert.Equal(2, Nueva(X("E1"), X("E2")).Estado.Estructuras.Count);
    }

    [Fact]
    public void A_familiar_y_conveniente_B_total_y_etapas()
    {
        var e = Nueva(X("E1"), X("E2"), X("E3"));
        Assert.Equal(EvaluacionCategorizacion.MensajeIncompleto, Assert.Throws<ErrorDominio>(() => e.Navegar(2, null)).Message);
        e.Responder("E1", PreguntaCategorizacion.Familiar, true); e.Responder("E1", PreguntaCategorizacion.Conveniente, true);
        e.Responder("E2", PreguntaCategorizacion.Familiar, true); e.Responder("E2", PreguntaCategorizacion.Conveniente, false);
        Assert.Null(e.Resultado());
        e.Responder("E3", PreguntaCategorizacion.Familiar, false);
        Assert.False(e.Completa);
        e.Responder("E3", PreguntaCategorizacion.Conveniente, true);
        var r = ProcedimientoCategorizacion.AResultado(e.Resultado()!);
        Assert.Equal(("33.3 %", "1 / 3"), (r.Valor, r.Detalle));
        e.Navegar(2, null);
        e.ReiniciarRespuestas();
        Assert.Equal((EvaluacionCategorizacion.PasoEvaluacion, 0, 0), (e.Estado.Paso, e.Estado.Indice, e.Conteos().Respondidas));
    }

    [Fact]
    public void Editar_estructura_reinicia_respuestas_y_valida_zona()
    {
        var e = Nueva(X("E1"));
        e.Responder("E1", PreguntaCategorizacion.Familiar, true);
        e.GuardarEstructura("E1", "x", "P1", "[Sintético] E1", "Sección", "[Sintético] Pantalla", null); // sin cambios
        Assert.True(e.Estructura("E1").Familiar);
        Assert.Equal(EvaluacionCategorizacion.MensajeZonaPequena,
            Assert.Throws<ErrorDominio>(() => e.GuardarEstructura("E1", "x", "P1", "N", "Sección", "P", [0, 0, 0.5, 20])).Message);
        Assert.Throws<ErrorDominio>(() => e.GuardarEstructura("E1", "x", "P1", "N", "Botón", "P", null));
        e.GuardarEstructura("E1", "x", "P1", "[Sintético] E1", "Pestaña", "[Sintético] Pantalla", null);
        Assert.Null(e.Estructura("E1").Familiar);
        e.GuardarEstructura(null, "E9", "P1", "Nueva", "Título", "Pantalla", null);
        Assert.Equal(Ubicacion.Completa, e.Estructura("E9").Ubicacion);
        e.EliminarEstructura("E9");
        Assert.Single(e.Estado.Estructuras);
    }

    [Fact]
    public void Captura_nueva_reinicia_zonas_y_respuestas_de_su_pantalla()
    {
        var e = Nueva(X("E1", [10, 10, 20, 20]));
        e.Responder("E1", PreguntaCategorizacion.Familiar, true);
        var (reemplazada, cambio) = e.GuardarPantalla("P1", "x", "[Sintético] Pantalla", "Tarea", ImagenRef.DeEvidencia(Guid.NewGuid()));
        Assert.True(cambio);
        Assert.Equal(OrigenImagen.Demostracion, reemplazada!.Origen);
        Assert.Equal((Ubicacion.Completa, (bool?)null), (e.Estructura("E1").Ubicacion, e.Estructura("E1").Familiar));
        Assert.Single(e.Evidencias());
        Assert.Equal(EvaluacionCategorizacion.MensajeSeleccionaCaptura,
            Assert.Throws<ErrorDominio>(() => e.GuardarPantalla(null, "P2", "N", "T", null)).Message);
        e.Vaciar();
        Assert.Equal((0, 0), (e.Estado.Pantallas.Count, e.Estado.Estructuras.Count));
    }
}
