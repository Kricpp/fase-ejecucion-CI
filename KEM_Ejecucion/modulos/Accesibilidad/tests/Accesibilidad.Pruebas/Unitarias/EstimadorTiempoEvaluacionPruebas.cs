using Accesibilidad.Aplicacion.Evaluaciones;
using Accesibilidad.Dominio;
using static Accesibilidad.Dominio.PerfilDiscapacidad;

namespace Accesibilidad.Pruebas.Unitarias;

/// <summary>Tabla de la prueba piloto de accesibilidad (noviembre 2026): duraciones MM:SS, en segundos.</summary>
public class EstimadorTiempoEvaluacionPruebas
{
    private readonly EstimadorTiempoEvaluacion _e = new();

    private static TimeSpan S(int segundos) => TimeSpan.FromSeconds(segundos);

    private static string Texto(TimeSpan t) => EstimadorTiempoEvaluacion.FormatearTiempo(t);

    [Fact]
    public void Visual_AA_son_570_seg()
    {
        var t = _e.TiempoEstimado([Visual], NivelWcag.AA);
        Assert.Equal(S(570), t);
        Assert.Equal("9 min 30 seg", Texto(t));
    }

    [Fact]
    public void Visual_y_Cognitiva_AA_son_900_seg()
    {
        var t = _e.TiempoEstimado([Visual, Cognitiva], NivelWcag.AA);
        Assert.Equal(S(900), t);
        Assert.Equal("15 min", Texto(t));
    }

    [Fact]
    public void Los_cuatro_perfiles_AAA_son_1840_seg()
    {
        var t = _e.TiempoEstimado([Visual, Fisica, AuditivaHabla, Cognitiva], NivelWcag.AAA); // 690 + 490 + 120 + 540
        Assert.Equal(S(1840), t);
        Assert.Equal("30 min 40 seg", Texto(t));
    }

    [Fact]
    public void AuditivaHabla_A_es_1_min()
    {
        var t = _e.TiempoEstimado([AuditivaHabla], NivelWcag.A);
        Assert.Equal(S(60), t);
        Assert.Equal("1 min", Texto(t));
    }

    [Theory]
    [InlineData(Visual, 330)]
    [InlineData(Fisica, 230)]
    [InlineData(AuditivaHabla, 60)]
    [InlineData(Cognitiva, 180)]
    public void Un_perfil_nivel_A_es_el_valor_exacto_de_la_tabla(PerfilDiscapacidad perfil, int segundos) =>
        Assert.Equal(S(segundos), _e.TiempoEstimado([perfil], NivelWcag.A));

    [Fact]
    public void Perfil_fuera_de_la_tabla_lanza_ArgumentOutOfRange() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _e.TiempoEstimado([(PerfilDiscapacidad)99], NivelWcag.A));

    [Fact]
    public void Perfil_repetido_cuenta_una_vez() => Assert.Equal(S(570), _e.TiempoEstimado([Visual, Visual], NivelWcag.AA));

    [Theory]
    [InlineData(0, "menos de 30 seg")]
    [InlineData(25, "menos de 30 seg")]
    [InlineData(30, "30 seg")]
    [InlineData(59, "59 seg")]
    [InlineData(60, "1 min")]
    [InlineData(75, "1 min 15 seg")]
    [InlineData(330, "5 min 30 seg")]
    [InlineData(900, "15 min")]
    [InlineData(1840, "30 min 40 seg")]
    [InlineData(3599, "59 min 59 seg")]
    [InlineData(3600, "1 h")]
    [InlineData(3900, "1 h 5 min")]
    public void FormatearTiempo_texto_corto(int segundos, string esperado) =>
        Assert.Equal(esperado, Texto(S(segundos)));

    [Theory]
    [InlineData(15, "15 seg")]
    [InlineData(0, "0 seg")]
    [InlineData(240, "4 min")]
    public void FormatearIncremento_no_usa_el_umbral_de_30_seg(int segundos, string esperado) =>
        Assert.Equal(esperado, EstimadorTiempoEvaluacion.FormatearIncremento(S(segundos)));

    [Fact]
    public void Desglose_Visual_AAA() =>
        Assert.Equal(
            new[] { new TramoNivel(NivelWcag.A, S(330), S(330)), new TramoNivel(NivelWcag.AA, S(240), S(570)), new TramoNivel(NivelWcag.AAA, S(120), S(690)) },
            _e.DesglosePorPerfil(Visual, NivelWcag.AAA));

    [Fact]
    public void Desglose_AuditivaHabla_AA_con_textos_1_min_y_15_seg()
    {
        var tramos = _e.DesglosePorPerfil(AuditivaHabla, NivelWcag.AA);

        Assert.Equal(new[] { new TramoNivel(NivelWcag.A, S(60), S(60)), new TramoNivel(NivelWcag.AA, S(15), S(75)) }, tramos);
        Assert.Equal(["1 min", "15 seg"], tramos.Select(t => EstimadorTiempoEvaluacion.FormatearIncremento(t.Incremental)));
    }

    [Theory]
    [InlineData(Visual)]
    [InlineData(Fisica)]
    [InlineData(AuditivaHabla)]
    [InlineData(Cognitiva)]
    public void Desglose_nivel_A_es_un_solo_tramo_con_incremental_igual_al_acumulado(PerfilDiscapacidad perfil)
    {
        var tramo = Assert.Single(_e.DesglosePorPerfil(perfil, NivelWcag.A));
        Assert.Equal(NivelWcag.A, tramo.Nivel);
        Assert.Equal(tramo.Acumulado, tramo.Incremental);
    }

    [Theory]
    [InlineData(Visual)]
    [InlineData(Fisica)]
    [InlineData(AuditivaHabla)]
    [InlineData(Cognitiva)]
    public void Suma_de_incrementales_es_el_total_del_perfil(PerfilDiscapacidad perfil) =>
        Assert.Equal(_e.TiempoEstimado([perfil], NivelWcag.AAA),
            _e.DesglosePorPerfil(perfil, NivelWcag.AAA).Aggregate(TimeSpan.Zero, (s, t) => s + t.Incremental));
}
