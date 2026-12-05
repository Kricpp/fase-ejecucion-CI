using KEM.Dominio;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Seleccion;
using static KEM.Dominio.Catalogo.CodigoSubcaracteristica;

namespace KEM.Pruebas.Unitarias;

public sealed class PanelEjecucionPruebas
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    // Catálogo sintético en orden de presentación.
    private static readonly MetricaSeleccionable[] Catalogo =
    [
        new("A-1", Learnability, DisponibilidadMetrica.Implementada),
        new("A-2", Learnability, DisponibilidadMetrica.PrototipoDisponible),
        new("A-3", Learnability, DisponibilidadMetrica.Implementada),
        new("B-1", Operability, DisponibilidadMetrica.Implementada),
        new("C-1", Aesthetics, DisponibilidadMetrica.SinPrototipo),
    ];

    private static Ejecucion NuevaEjecucion(params (CodigoSubcaracteristica Sub, string[] Excluir)[] subs)
    {
        var e = new Ejecucion(Guid.NewGuid(), new ContextoEvaluacion("P", null, null, OrigenContexto.IngresoProvisional), T0, "v");
        var s = new SeleccionEjecucion(Catalogo);
        foreach (var (sub, excluir) in subs)
        {
            s.SeleccionarSubcaracteristica(sub);
            foreach (var x in excluir) s.EstablecerMetrica(x, false);
        }
        e.ActualizarSeleccion(s, "v", T0);
        return e;
    }

    private static SeleccionEjecucion Seleccion(Ejecucion e) =>
        SeleccionEjecucion.Restaurar(Catalogo, e.Subcaracteristicas, e.Metricas);

    [Fact]
    public void Deriva_estados_pendiente_no_implementada_y_excluida()
    {
        var e = NuevaEjecucion((Learnability, ["A-3"]));
        var p = PanelEjecucion.Calcular(Catalogo, e);

        Assert.Equal(EstadoMetricaEjecucion.Pendiente, p.Estado("A-1")!.Estado);
        Assert.Equal(EstadoMetricaEjecucion.NoImplementada, p.Estado("A-2")!.Estado);
        Assert.Equal(EstadoMetricaEjecucion.Excluida, p.Estado("A-3")!.Estado);
        Assert.Null(p.Estado("B-1")); // subcaracterística no seleccionada: fuera del panel
    }

    [Fact]
    public void Calcula_progreso_por_subcaracteristica_y_total()
    {
        var e = NuevaEjecucion((Learnability, []), (Operability, []), (Aesthetics, []));
        e.RegistrarProgreso("A-1", EstadoProgreso.Evaluada, "1", false, null, T0);
        e.RegistrarProgreso("B-1", EstadoProgreso.EnProgreso, "1", false, null, T0);

        var p = PanelEjecucion.Calcular(Catalogo, e);

        var learn = p.PorSubcaracteristica.Single(x => x.Codigo == Learnability).Progreso;
        Assert.Equal(new ProgresoEjecucion(3, 2, 1, 0, 1, 0), learn);
        Assert.Equal(new ProgresoEjecucion(5, 3, 1, 1, 2, 0), p.Total);
        Assert.Equal([Learnability, Operability, Aesthetics], p.PorSubcaracteristica.Select(x => x.Codigo));
    }

    [Fact]
    public void Navegacion_anterior_siguiente_recorre_solo_metricas_ejecutables_en_orden()
    {
        var e = NuevaEjecucion((Learnability, []), (Operability, []), (Aesthetics, []));
        var p = PanelEjecucion.Calcular(Catalogo, e);

        Assert.Equal(["A-1", "A-3", "B-1"], p.OrdenNavegacion);
        Assert.Null(p.Anterior("A-1"));
        Assert.Equal("A-3", p.Siguiente("A-1"));
        Assert.Equal("B-1", p.Siguiente("A-3"));
        Assert.Null(p.Siguiente("B-1"));
        Assert.Null(p.Siguiente("A-2")); // no navegable
    }

    [Fact]
    public void Sugiere_reanudar_en_progreso_y_si_no_la_primera_pendiente()
    {
        var e = NuevaEjecucion((Learnability, []), (Operability, []));
        Assert.Equal("A-1", PanelEjecucion.Calcular(Catalogo, e).SugeridaParaReanudar);

        e.RegistrarProgreso("B-1", EstadoProgreso.EnProgreso, "1", false, null, T0);
        Assert.Equal("B-1", PanelEjecucion.Calcular(Catalogo, e).SugeridaParaReanudar);

        e.RegistrarProgreso("B-1", EstadoProgreso.Evaluada, "1", false, null, T0);
        e.RegistrarProgreso("A-1", EstadoProgreso.Evaluada, "1", false, null, T0);
        e.RegistrarProgreso("A-3", EstadoProgreso.Evaluada, "1", false, null, T0);
        Assert.Null(PanelEjecucion.Calcular(Catalogo, e).SugeridaParaReanudar);
    }

    [Fact]
    public void Sin_metricas_implementadas_no_hay_navegacion_ni_sugerencia()
    {
        var e = NuevaEjecucion((Aesthetics, []));
        var p = PanelEjecucion.Calcular(Catalogo, e);
        Assert.Empty(p.OrdenNavegacion);
        Assert.Null(p.SugeridaParaReanudar);
        Assert.Equal(0, p.Total.Ejecutables);
    }

    [Fact]
    public void Excluir_metrica_con_avance_exige_confirmacion_y_conserva_el_avance()
    {
        var e = NuevaEjecucion((Learnability, []));
        e.RegistrarProgreso("A-1", EstadoProgreso.EnProgreso, "1", false, null, T0);

        var nueva = Seleccion(e);
        nueva.EstablecerMetrica("A-1", false);

        var ex = Assert.Throws<SeleccionAfectaResultados>(() => e.ActualizarSeleccion(nueva, "v", T0));
        Assert.Equal(["A-1"], ex.Metricas);
        Assert.Contains("A-1", e.Metricas); // sin cambios

        e.ActualizarSeleccion(nueva, "v", T0, confirmarCambiosConResultados: true);
        var p = PanelEjecucion.Calcular(Catalogo, e);
        Assert.Equal(EstadoMetricaEjecucion.Excluida, p.Estado("A-1")!.Estado);
        Assert.True(p.Estado("A-1")!.TieneAvanceConservado);
        Assert.NotNull(e.ProgresoDe("A-1"));

        // Al volver a seleccionarla, el avance reaparece.
        var otra = Seleccion(e);
        otra.SeleccionarTodas(Learnability);
        e.ActualizarSeleccion(otra, "v", T0);
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, PanelEjecucion.Calcular(Catalogo, e).Estado("A-1")!.Estado);
    }

    [Fact]
    public void Deseleccionar_subcaracteristica_con_avance_tambien_exige_confirmacion()
    {
        var e = NuevaEjecucion((Learnability, []), (Operability, []));
        e.RegistrarProgreso("B-1", EstadoProgreso.Evaluada, "1", false, null, T0);
        var nueva = Seleccion(e);
        nueva.DeseleccionarSubcaracteristica(Operability);

        Assert.Throws<SeleccionAfectaResultados>(() => e.ActualizarSeleccion(nueva, "v", T0));
    }

    [Fact]
    public void Cambios_sin_avance_afectado_no_requieren_confirmacion()
    {
        var e = NuevaEjecucion((Learnability, []));
        e.RegistrarProgreso("A-1", EstadoProgreso.EnProgreso, "1", false, null, T0);
        var nueva = Seleccion(e);
        nueva.EstablecerMetrica("A-3", false);

        e.ActualizarSeleccion(nueva, "v", T0);
        Assert.DoesNotContain("A-3", e.Metricas);
    }

    [Fact]
    public void Registrar_avance_requiere_metrica_seleccionada()
    {
        var e = NuevaEjecucion((Learnability, ["A-3"]));
        Assert.Throws<ErrorDominio>(() => e.RegistrarProgreso("A-3", EstadoProgreso.EnProgreso, "1", false, null, T0));
        Assert.Throws<ErrorDominio>(() => e.RegistrarProgreso("B-1", EstadoProgreso.EnProgreso, "1", false, null, T0));
    }

    [Fact]
    public void No_aplicable_solo_si_la_metrica_lo_permite_y_con_justificacion()
    {
        var e = NuevaEjecucion((Learnability, []));
        Assert.Throws<ErrorDominio>(() => e.RegistrarProgreso("A-1", EstadoProgreso.NoAplicable, "1", false, "motivo", T0));
        Assert.Throws<ErrorDominio>(() => e.RegistrarProgreso("A-1", EstadoProgreso.NoAplicable, "1", true, "  ", T0));

        e.RegistrarProgreso("A-1", EstadoProgreso.NoAplicable, "1", true, " regla documentada ", T0);
        Assert.Equal("regla documentada", e.ProgresoDe("A-1")!.JustificacionNoAplica);
        Assert.Equal(EstadoMetricaEjecucion.NoAplicable, PanelEjecucion.Calcular(Catalogo, e).Estado("A-1")!.Estado);
        Assert.Equal(1, PanelEjecucion.Calcular(Catalogo, e).Total.Completadas);
    }
}
