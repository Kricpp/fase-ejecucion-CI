using System.Text.Json;
using KEM.Aplicacion.Metricas.Incremento7;
using KEM.Aplicacion.Metricas.RevisionPriorizada;
using KEM.Dominio;
using KEM.Dominio.Metricas.ConsistenciaOperativa;
using KEM.Dominio.Metricas.EsteticaInterfaz;
using KEM.Dominio.Metricas.RevisionPriorizada;

namespace KEM.Pruebas.Unitarias;

/// <summary>Reglas de dominio del incremento 7 (datos sintéticos mínimos; los datos reales se prueban en integración).</summary>
public sealed class Incremento7Pruebas
{
    private static ItemRevision Item(string id, params string[] preguntas) => new(id, preguntas, JsonSerializer.SerializeToElement(new { id }));

    private static EvaluacionRevisionPriorizada Revision(ReglasRevision reglas, params ItemRevision[] items) =>
        EvaluacionRevisionPriorizada.Crear(reglas, Guid.NewGuid(), "Sistema", null, items);

    [Fact]
    public void Demostraciones_excluye_no_necesita_de_B_y_B_cero_no_es_calculable()
    {
        var e = Revision(ProcedimientoDemostraciones.Definicion, Item("T1", "demo"), Item("T2", "demo"));
        Assert.Throws<ErrorDominio>(e.Priorizar); // primero cargar
        e.Cargar();
        e.Priorizar();
        e.Confirmar(true);
        e.Comenzar();
        e.Responder("T1", "demo", "not_needed");
        e.Responder("T2", "demo", "not_needed");
        var r = e.Resultado()!;
        Assert.Equal((0, 0, false), (r.A, r.B, r.Aplica));
        e.Responder("T2", "demo", "covered");
        Assert.Equal((1, 1), e.Conteos());
    }

    [Fact]
    public void Comprension_errores_no_es_posible_exige_justificacion_y_cuenta_en_A()
    {
        var e = Revision(ProcedimientoComprensionErrores.Definicion, Item("M1", "cause", "solution"));
        e.Cargar();
        e.Cargar();
        e.Priorizar();
        e.Confirmar(true);
        e.Comenzar();
        e.Responder("M1", "cause", "yes");
        e.Responder("M1", "solution", "na");
        Assert.Null(e.Resultado());
        e.Anotar("M1", "Sin vía de resolución.", null);
        Assert.Equal((1, 1), e.Conteos());
        e.Responder("M1", "cause", "no");
        Assert.Equal((0, 1), e.Conteos());
    }

    [Fact]
    public void Cambiar_la_seleccion_quita_la_confirmacion()
    {
        var e = Revision(ProcedimientoClaridadMensajes.Definicion, Item("A", "outcome"), Item("B", "outcome", "instruction"));
        e.Cargar(); e.Cargar(); e.Priorizar(); e.Confirmar(true);
        e.Seleccionar("A", false);
        Assert.False(e.Estado.Confirmada);
        Assert.Throws<ErrorDominio>(() => e.Responder("A", "outcome", "yes"));
    }

    [Fact]
    public void Personalizacion_funcional_conserva_la_observacion_con_deberia_y_la_captura_solo_con_si()
    {
        var e = Revision(ProcedimientoPersonalizacionFuncional.Definicion, Item("P01", "custom"), Item("P02", "custom"));
        Assert.Equal(2, e.Estado.Seleccion.Count);
        e.Comenzar();
        e.Responder("P01", "custom", "should");
        e.Anotar("P01", null, "Sería útil.");
        Assert.Throws<ErrorDominio>(() => e.AdjuntarEvidencia("P01", new EvidenciaRevision(Guid.NewGuid(), "c.png")));
        e.Responder("P01", "custom", "yes");
        var ev = Guid.NewGuid();
        e.AdjuntarEvidencia("P01", new EvidenciaRevision(ev, "c.png"));
        Assert.Equal([ev], e.Responder("P01", "custom", "should"));
        Assert.Equal("Sería útil.", e.RespuestaDe("P01").Observacion);
        e.Responder("P01", "custom", "no");
        Assert.Equal("", e.RespuestaDe("P01").Observacion);
        e.Responder("P02", "custom", "no");
        Assert.Equal((false, 0), (e.Resultado()!.Aplica, e.Resultado()!.B));
        e.Agregar(Item("U1", "custom"));
        Assert.False(e.Estado.Confirmada);
        Assert.Equal(3, e.Estado.Seleccion.Count);
        Assert.Throws<ErrorDominio>(() => e.Agregar(Item("U1", "custom")));
        Assert.Throws<ErrorDominio>(() => Revision(ProcedimientoPuntosEntrada.Definicion, Item("A", "purpose")).Agregar(Item("B", "purpose")));
        Assert.Equal("https://flota.example.test/#", ProcedimientoPersonalizacionFuncional.BaseSegura("https://flota.example.test/#/public"));
        Assert.Null(ProcedimientoPersonalizacionFuncional.BaseSegura("https://u:p@flota.example.test/"));
    }

    private static TareaOperativa Tarea(string id, string grupo) => new(id, id, grupo, "M", "", [], []);

    [Fact]
    public void Consistencia_operativa_cuenta_cada_tarea_una_vez_y_limita_los_grupos()
    {
        var e = EvaluacionConsistenciaOperativa.Crear(Guid.NewGuid(), "S", null,
            [Tarea("T1", "Registrar"), Tarea("T2", "Registrar"), Tarea("T3", "Consultar"), Tarea("T4", "Consultar")]);
        Assert.Equal(2, e.MaximoGrupos);
        Assert.Throws<ErrorDominio>(e.CrearGrupo);
        e.AgruparPorTipo();
        e.Confirmar();
        e.Responder("registrar", "both");
        e.MarcarAfectada("registrar", "T1", true);
        e.MarcarAfectada("registrar", "T1", true);
        e.Responder("consultar", "appearance");
        e.MarcarAfectada("consultar", "T3", true);
        var r = e.Resultado()!;
        Assert.Equal((2, 4), (r.A, r.B));
        Assert.Equal(0.5m, r.X);
        e.Responder("registrar", "similar"); // «similar» vacía las tareas marcadas
        Assert.Equal((1, 4), e.Conteos());
        e.Renombrar("consultar", new string('x', 80));
        Assert.Equal(60, e.Estado.Grupos[1].Nombre.Length);
    }

    [Fact]
    public void Estetica_compara_el_puntaje_sin_redondear_con_el_umbral()
    {
        var e = EvaluacionEsteticaInterfaz.Crear(Guid.NewGuid(), "S", null,
            [new("F1", "a", "a.png", 4.999, "", 1, 1), new("F2", "b", "b.png", 5.0, "", 1, 1), new("F3", "c", "c.png", 6.2, "", 1, 1)],
            "B", new Dictionary<string, double> { ["A"] = 6, ["B"] = 5, ["C"] = 4 });
        Assert.Throws<ErrorDominio>(e.Consultar);
        e.Confirmar();
        Assert.Null(e.Resultado());
        e.Consultar();
        Assert.Equal((2, 3), e.Conteos());
        e.QuitarSeleccion();
        Assert.Throws<ErrorDominio>(e.Confirmar);
    }

    [Fact]
    public void Archivo_plano_de_capturas_de_UOp_1_G()
    {
        Assert.Equal("T01_01.png", ProcedimientoConsistenciaOperativa.ArchivoPlano("imagenes/T01/01.png"));
        Assert.Equal("4.79", ProcedimientoEsteticaInterfaz.Puntaje(4.794453144073486)); // toLocaleString("es-PE")
    }
}
