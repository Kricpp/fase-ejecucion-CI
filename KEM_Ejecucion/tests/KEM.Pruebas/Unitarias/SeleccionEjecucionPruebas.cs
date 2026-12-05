using KEM.Dominio;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Seleccion;
using static KEM.Dominio.Catalogo.CodigoSubcaracteristica;

namespace KEM.Pruebas.Unitarias;

public sealed class SeleccionEjecucionPruebas
{
    // Catálogo sintético mínimo (no depende del catálogo real).
    private static readonly MetricaSeleccionable[] Catalogo =
    [
        new("A-1", Learnability, DisponibilidadMetrica.Implementada),
        new("A-2", Learnability, DisponibilidadMetrica.PrototipoDisponible),
        new("A-3", Learnability, DisponibilidadMetrica.SinPrototipo),
        new("B-1", Operability, DisponibilidadMetrica.PrototipoDisponible),
    ];

    [Fact]
    public void Seleccionar_subcaracteristica_preselecciona_todas_sus_metricas()
    {
        var s = new SeleccionEjecucion(Catalogo);
        s.SeleccionarSubcaracteristica(Learnability);

        Assert.True(s.EstaSeleccionada(Learnability));
        Assert.Equal(["A-1", "A-2", "A-3"], s.Metricas.Order());
        Assert.Equal(EstadoSeleccionSubcaracteristica.Completa, s.Estado(Learnability));
        Assert.Equal(EstadoSeleccionSubcaracteristica.NoSeleccionada, s.Estado(Operability));
    }

    [Fact]
    public void Desmarcar_una_metrica_deja_la_seleccion_parcial()
    {
        var s = new SeleccionEjecucion(Catalogo);
        s.SeleccionarSubcaracteristica(Learnability);
        s.EstablecerMetrica("A-2", false);

        Assert.False(s.EstaSeleccionada("A-2"));
        Assert.Equal(EstadoSeleccionSubcaracteristica.Parcial, s.Estado(Learnability));
        var r = s.Resumen().PorSubcaracteristica.Single(x => x.Codigo == Learnability);
        Assert.Equal((2, 3), (r.Seleccionadas, r.Total));
    }

    [Fact]
    public void Seleccionar_todas_restaura_la_seleccion_completa()
    {
        var s = new SeleccionEjecucion(Catalogo);
        s.SeleccionarSubcaracteristica(Learnability);
        s.EstablecerMetrica("A-1", false);
        s.EstablecerMetrica("A-3", false);

        s.SeleccionarTodas(Learnability);

        Assert.Equal(EstadoSeleccionSubcaracteristica.Completa, s.Estado(Learnability));
    }

    [Fact]
    public void Desmarcar_todas_las_metricas_deja_estado_sin_metricas()
    {
        var s = new SeleccionEjecucion(Catalogo);
        s.SeleccionarSubcaracteristica(Operability);
        s.EstablecerMetrica("B-1", false);

        Assert.True(s.EstaSeleccionada(Operability));
        Assert.Equal(EstadoSeleccionSubcaracteristica.SinMetricas, s.Estado(Operability));
    }

    [Fact]
    public void Deseleccionar_subcaracteristica_excluye_sus_metricas_y_reseleccionar_las_preselecciona()
    {
        var s = new SeleccionEjecucion(Catalogo);
        s.SeleccionarSubcaracteristica(Learnability);
        s.EstablecerMetrica("A-2", false);

        s.DeseleccionarSubcaracteristica(Learnability);
        Assert.Empty(s.Metricas);
        Assert.Equal(EstadoSeleccionSubcaracteristica.NoSeleccionada, s.Estado(Learnability));

        s.SeleccionarSubcaracteristica(Learnability);
        Assert.Equal(3, s.Metricas.Count);
    }

    [Fact]
    public void No_se_puede_marcar_una_metrica_de_subcaracteristica_no_seleccionada()
    {
        var s = new SeleccionEjecucion(Catalogo);
        Assert.Throws<ErrorDominio>(() => s.EstablecerMetrica("B-1", true));
    }

    [Fact]
    public void Metrica_inexistente_produce_error_de_dominio()
    {
        var s = new SeleccionEjecucion(Catalogo);
        s.SeleccionarSubcaracteristica(Learnability);
        Assert.Throws<ErrorDominio>(() => s.EstablecerMetrica("ZZ-9", true));
    }

    [Fact]
    public void Resumen_identifica_pendientes_y_disponibles()
    {
        var s = new SeleccionEjecucion(Catalogo);
        s.SeleccionarSubcaracteristica(Learnability);
        s.SeleccionarSubcaracteristica(Operability);

        var r = s.Resumen();
        Assert.Equal(2, r.SubcaracteristicasSeleccionadas);
        Assert.Equal(4, r.MetricasSeleccionadas);
        Assert.Equal(1, r.MetricasDisponibles);
        Assert.Equal(3, r.MetricasPendientes);
        Assert.True(r.ContienePendientes);
        Assert.True(r.PuedeIniciarEjecucion);
    }

    [Fact]
    public void No_se_puede_iniciar_ejecucion_vacia_o_solo_con_pendientes()
    {
        var s = new SeleccionEjecucion(Catalogo);
        Assert.False(s.Resumen().PuedeIniciarEjecucion);

        s.SeleccionarSubcaracteristica(Operability); // solo pendientes
        Assert.False(s.Resumen().PuedeIniciarEjecucion);

        s.SeleccionarSubcaracteristica(Learnability);
        s.EstablecerMetrica("A-1", false); // se quita la única implementada
        Assert.False(s.Resumen().PuedeIniciarEjecucion);
        Assert.True(s.Resumen().ContienePendientes);
    }

    [Fact]
    public void Restaurar_valida_coherencia_de_la_seleccion_persistida()
    {
        var ok = SeleccionEjecucion.Restaurar(Catalogo, [Learnability], ["A-1"]);
        Assert.Equal(EstadoSeleccionSubcaracteristica.Parcial, ok.Estado(Learnability));

        Assert.Throws<ErrorDominio>(() => SeleccionEjecucion.Restaurar(Catalogo, [], ["A-1"]));
    }

    [Fact]
    public void Catalogo_con_ids_duplicados_es_rechazado()
    {
        Assert.Throws<ErrorDominio>(() => new SeleccionEjecucion(
        [
            new("X", Learnability, DisponibilidadMetrica.SinPrototipo),
            new("X", Operability, DisponibilidadMetrica.SinPrototipo),
        ]));
    }
}
