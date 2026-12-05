using KEM.Aplicacion.Metricas.InterfazAutoexplicativa;
using KEM.Dominio;
using KEM.Dominio.Metricas.InterfazAutoexplicativa;

namespace KEM.Pruebas.Unitarias;

/// <summary>ULe-4-S (L_M4): validación del alcance, reglas de etapas, A/B, ayuda consultada y nueva evaluación. Fixtures sintéticos.</summary>
public sealed class InterfazAutoexplicativaPruebas
{
    private static TareaPasos T(string id, int pasos) =>
        new(id, "m", "[Sintético] " + id, "Alta", "Alta", Enumerable.Range(1, pasos).Select(i => $"Paso {i}").ToList(), null, null);

    private static EvaluacionInterfazAutoexplicativa Crear(params (TareaPasos, bool)[] t) =>
        EvaluacionInterfazAutoexplicativa.Crear(Guid.NewGuid(), "ULe-4-S", "[Sintético] Sistema", "Fuente", null,
            [new ModuloTareas("m", "Módulo")], t, "2026-12-04");

    [Fact]
    public void Crear_selecciona_las_priorizadas_y_rechaza_inventarios_no_validos()
    {
        var e = Crear((T("a", 2), true), (T("b", 1), false));
        Assert.Equal(["a"], e.Estado.Seleccionadas);
        Assert.True(e.Estado.PrimeraExperiencia);
        Assert.Equal([true, true, false], Enumerable.Range(0, 3).Select(e.Permitido));
        Assert.Equal("Inventario no válido", Assert.Throws<ErrorDominio>(() => Crear((T("a", 1), true), (T("a", 1), true))).Message);
        Assert.Equal("Inventario no válido", Assert.Throws<ErrorDominio>(() => Crear((T("a", 0), true))).Message);
    }

    [Fact]
    public void Ayuda_por_paso_exige_un_texto_por_paso_y_solo_conserva_capturas_web()
    {
        var e = Crear((T("a", 2) with { AyudasPaso = [new("Uno", "javascript:alert(1)"), new("Dos", "https://ejemplo.test/paso.jpg")] }, true));
        Assert.Equal([null, "https://ejemplo.test/paso.jpg"], e.Estado.Tareas[0].AyudasPaso!.Select(a => a.CapturaUrl));
        Assert.Throws<ErrorDominio>(() => Crear((T("a", 2) with { AyudasPaso = [new("Uno")] }, true)));
    }

    [Fact]
    public void Evaluacion_requiere_tareas_y_primera_experiencia()
    {
        var e = Crear((T("a", 1), true));
        e.DefinirPrimeraExperiencia(false);
        Assert.Equal(EvaluacionInterfazAutoexplicativa.MensajeInicio, Assert.Throws<ErrorDominio>(() => e.Navegar(1, 0)).Message);
        e.DefinirPrimeraExperiencia(true);
        e.Seleccionar("a", false);
        Assert.False(e.Permitido(1));
        e.Seleccionar("a", true);
        e.Navegar(1, 0);
        Assert.Equal(1, e.Estado.Paso);
    }

    [Fact]
    public void Resultado_es_A_sobre_B_solo_con_todos_los_pasos_registrados()
    {
        var e = Crear((T("a", 3), true), (T("b", 1), true));
        e.Responder("a", 0, ResultadoPaso.SinAyuda);
        e.Responder("a", 1, ResultadoPaso.ConAyuda);
        e.Responder("a", 2, ResultadoPaso.NoCompletado);
        Assert.Null(e.Resultado());
        Assert.Equal(EvaluacionInterfazAutoexplicativa.MensajeCalculo, Assert.Throws<ErrorDominio>(() => e.Navegar(2, null)).Message);
        e.Responder("b", 0, ResultadoPaso.SinAyuda);
        Assert.Equal((2, 4, 1, 1, 0), e.Conteos());
        var r = e.Resultado()!;
        Assert.Equal((2, 4, 0.5m), (r.A, r.B, r.X));
        Assert.Equal(("0.50", "2 / 4"), (ProcedimientoInterfazAutoexplicativa.AResultado(r).Valor, ProcedimientoInterfazAutoexplicativa.AResultado(r).Detalle));
        // Deseleccionar una tarea la excluye de B (sus respuestas se conservan).
        e.Seleccionar("b", false);
        Assert.Equal((1, 3), (e.Conteos().A, e.Conteos().B));
        e.Seleccionar("b", true);
        Assert.Equal(ResultadoPaso.SinAyuda, e.Registro("b").Resultados[0]);
    }

    [Fact]
    public void Ayuda_consultada_impide_Sin_ayuda_y_borra_el_previo()
    {
        var e = Crear((T("a", 2), true));
        e.Responder("a", 0, ResultadoPaso.SinAyuda);
        e.MostrarAyuda("a", 0);
        Assert.Null(e.Registro("a").Resultados[0]); // se retira «Sin ayuda»; pedir ayuda no completa el paso
        Assert.True(e.Registro("a").AyudaConsultada[0]);
        Assert.Equal(EvaluacionInterfazAutoexplicativa.MensajeAyudaConsultada,
            Assert.Throws<ErrorDominio>(() => e.Responder("a", 0, ResultadoPaso.SinAyuda)).Message);
        e.Responder("a", 0, ResultadoPaso.ConAyuda);

        // «Necesito ayuda»: primer paso sin registrar; null cuando ya no queda ninguno.
        Assert.Equal(1, e.SolicitarAyuda("a"));
        e.Responder("a", 1, ResultadoPaso.NoCompletado);
        Assert.Null(e.SolicitarAyuda("a"));
    }

    [Fact]
    public void Mostrar_ayuda_registra_el_uso_sin_completar_el_paso_y_conserva_No_completado()
    {
        var e = Crear((T("a", 3), true));
        e.MostrarAyuda("a", 0);                                  // sigue pendiente
        e.Responder("a", 1, ResultadoPaso.NoCompletado);
        e.MostrarAyuda("a", 1);                                  // No completado se conserva
        e.MostrarAyuda("a", 0);                                  // idempotente
        Assert.Equal([null, ResultadoPaso.NoCompletado, null], e.Registro("a").Resultados);
        Assert.Equal([true, true, false], e.Registro("a").AyudaConsultada);
        e.Responder("a", 0, ResultadoPaso.NoCompletado);         // tras la ayuda sigue siendo posible «No completado»
        Assert.Throws<ErrorDominio>(() => e.Responder("a", 1, ResultadoPaso.SinAyuda));
        Assert.Equal((0, 3, 0, 2, 1), e.Conteos());
    }

    [Fact]
    public void Validaciones_de_tarea_paso_fecha_y_tarea_no_seleccionada()
    {
        var e = Crear((T("a", 1), true), (T("b", 1), false));
        Assert.Equal("El paso no existe.", Assert.Throws<ErrorDominio>(() => e.Responder("a", 5, ResultadoPaso.ConAyuda)).Message);
        Assert.Equal("La tarea no está seleccionada.", Assert.Throws<ErrorDominio>(() => e.Responder("b", 0, ResultadoPaso.ConAyuda)).Message);
        Assert.Equal("La tarea no existe.", Assert.Throws<ErrorDominio>(() => e.Seleccionar("z", true)).Message);
        Assert.Equal("Indica una fecha válida.", Assert.Throws<ErrorDominio>(() => e.DefinirDatos("P", "E", "04/12/2026")).Message);
        // Cada campo se guarda por separado: null conserva el valor actual (no pisa otro campo editado antes).
        e.DefinirDatos("P-01", null, null);
        e.DefinirDatos(null, "Evaluador", null);
        Assert.Equal(("P-01", "Evaluador", "2026-12-04"), (e.Estado.Participante, e.Estado.Evaluador, e.Estado.Fecha));
    }

    [Fact]
    public void Nueva_evaluacion_borra_el_registro_y_selecciona_todas_las_tareas()
    {
        var e = Crear((T("a", 1), true), (T("b", 1), false));
        e.DefinirDatos("P-01", "Evaluador", "2026-12-01");
        e.Responder("a", 0, ResultadoPaso.SinAyuda);
        e.Observar("a", "Nota");
        e.NuevaEvaluacion("2026-12-04");
        Assert.Equal(["a", "b"], e.Estado.Seleccionadas);
        Assert.Equal(("", "", "2026-12-04", 0), (e.Estado.Participante, e.Estado.Evaluador, e.Estado.Fecha, e.Estado.Paso));
        Assert.All(e.Estado.Registros, r => Assert.True(r.Resultados.All(x => x is null) && r.Observacion == ""));
        Assert.False(e.TieneDatos);
    }
}
