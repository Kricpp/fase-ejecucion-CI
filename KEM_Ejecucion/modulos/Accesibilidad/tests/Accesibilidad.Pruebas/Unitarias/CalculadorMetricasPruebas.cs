using Accesibilidad.Aplicacion.Configuracion;
using Accesibilidad.Aplicacion.Metricas;
using Accesibilidad.Dominio;
using static Accesibilidad.Dominio.NivelWcag;
using static Accesibilidad.Dominio.PerfilDiscapacidad;
using static Accesibilidad.Dominio.ValorRespuesta;

namespace Accesibilidad.Pruebas.Unitarias;

/// <summary>Pruebas obligatorias 1–10 de la sección 11 sobre CalculadorMetricas (datos sintéticos).</summary>
public class CalculadorMetricasPruebas
{
    private const int Precision = 4;

    // ---------- Prueba 1 ----------

    /// <summary>
    /// Ficha › "Ejemplo ilustrativo": 10 funciones; B = 8; A = 6; X21 = 0,75; 2 de 3 idiomas; X22 = 0,6667;
    /// índice = 0,7083. F-09 y F-10 solo tienen NoAplica (no entran en B). F-07 y F-08 tienen un NoCumple.
    /// </summary>
    [Fact]
    public void P01_Caso_sintetico_B8_A6_da_X21_075_X22_06667_indice_07083()
    {
        var c1 = Escenario.Criterio(Visual, A, 0);
        var c2 = Escenario.Criterio(Visual, A, 1);
        var c3 = Escenario.Criterio(Visual, A, 2);
        var esc = new Escenario(A, Visual).ConFunciones(10).ResponderTodo(NoAplica).ConIdiomas(requeridos: 3, implementados: 2);

        for (var i = 1; i <= 8; i++) esc.Responder($"F-{i:00}", c1.Id, Cumple);
        for (var i = 1; i <= 4; i++) esc.Responder($"F-{i:00}", c3.Id, Cumple);
        esc.Responder("F-07", c2.Id, NoCumple, "Sintético: el botón no tiene texto alternativo.");
        esc.Responder("F-08", c2.Id, NoCumple);

        var m = esc.Metricas();
        var visual = Assert.Single(m.Perfiles);

        Assert.Equal(8, visual.B);
        Assert.Equal(6, visual.A);
        Assert.Equal(0.75, visual.X21!.Value, Precision);
        Assert.Equal(0.75, m.X21!.Value, Precision);
        Assert.Equal(0.6667, m.Idiomas.X22!.Value, Precision);
        Assert.Equal(0.7083, m.IndiceGeneral!.Value, Precision);
        Assert.Equal(70.83, m.IndiceGeneralPorcentaje!.Value, 2);
        Assert.Equal(new[] { "F-07", "F-08" }, visual.Incumplimientos.Select(i => i.FuncionId));
        Assert.Equal(new[] { "en", "es" }, m.Idiomas.Cumplidos);
        Assert.Equal(new[] { "pt" }, m.Idiomas.Faltantes);
    }

    // ---------- Prueba 2 ----------

    [Fact]
    public void P02_NoAplica_no_entra_en_B()
    {
        var c = Escenario.Criterio(Visual, A);
        var esc = new Escenario(A, Visual).ConFunciones(2).ResponderTodo(NoAplica);
        esc.Responder("F-01", c.Id, Cumple);

        var visual = esc.Metricas().Perfiles.Single();

        Assert.Equal(1, visual.B);
        Assert.Equal(1, visual.A);
        var f2 = visual.Funciones.Single(f => f.FuncionId == "F-02");
        Assert.Equal(0, f2.CriteriosContados);
        Assert.Null(f2.Usable);
    }

    [Fact]
    public void P02b_Perfil_solo_con_NoAplica_da_X21_nulo_y_se_ignora_en_el_promedio_con_aviso()
    {
        var esc = new Escenario(A, Visual, Fisica).ConFunciones(1).ResponderTodo(NoAplica).ConIdiomas(1, 1);
        esc.Responder("F-01", Escenario.Criterio(Visual, A).Id, Cumple);

        var m = esc.Metricas();

        Assert.Null(m.Perfiles.Single(p => p.Perfil == Fisica).X21);
        Assert.True(m.Perfiles.Single(p => p.Perfil == Fisica).SinDatos);
        Assert.Equal(1.0, m.X21!.Value, Precision);
        Assert.Equal(new[] { Fisica }, m.PerfilesSinDatos);
        Assert.Contains(m.Avisos, a => a.Contains("Fisica"));
    }

    // ---------- Prueba 3 ----------

    [Fact]
    public void P03_Un_NoCumple_en_un_criterio_del_perfil_hace_la_funcion_no_usable()
    {
        var esc = new Escenario(A, Visual).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", Escenario.Criterio(Visual, A, 3).Id, NoCumple);

        var visual = esc.Metricas().Perfiles.Single();

        Assert.Equal(1, visual.B);
        Assert.Equal(0, visual.A);
        Assert.False(visual.Funciones.Single().Usable);
        Assert.Equal(0.0, visual.X21!.Value, Precision);
    }

    [Fact]
    public void P03b_El_NoCumple_solo_afecta_a_los_perfiles_del_criterio()
    {
        // Criterio de Visual que no pertenece a Fisica: solo Visual pierde la función.
        var c = Escenario.Catalogo.Todos.First(x => x.Nivel == A && x.PerteneceA(Visual) && !x.PerteneceA(Fisica));
        var esc = new Escenario(A, Visual, Fisica).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", c.Id, NoCumple);

        var m = esc.Metricas();

        Assert.False(m.Perfiles.Single(p => p.Perfil == Visual).Funciones.Single().Usable);
        Assert.True(m.Perfiles.Single(p => p.Perfil == Fisica).Funciones.Single().Usable);
    }

    // ---------- Prueba 4 (versión unitaria; la versión HTTP 422 está en las pruebas de integración) ----------

    [Fact]
    public void P04_Par_Pendiente_dentro_del_nivel_bloquea_el_calculo()
    {
        var c = Escenario.Criterio(Visual, A);
        var esc = new Escenario(A, Visual).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", c.Id, Pendiente);

        var r = esc.Calcular();

        Assert.True(r.TienePendientes);
        Assert.Null(r.Metricas);
        var p = Assert.Single(r.Pendientes);
        Assert.Equal(("F-01", c.Id), (p.FuncionId, p.CriterioId));
    }

    [Fact]
    public void P04b_Par_sin_respuesta_cuenta_como_Pendiente()
    {
        var esc = new Escenario(A, Visual).ConFunciones(1);
        var r = esc.Calcular();
        Assert.Equal(Escenario.Catalogo.Todos.Count(c => c.Nivel == A && c.PerteneceA(Visual)), r.Pendientes.Count);
    }

    // ---------- Prueba 5 ----------

    [Fact]
    public void P05_Con_L_A_un_NoCumple_en_AA_no_afecta_usabilidad_ni_clasificacion()
    {
        var esc = new Escenario(A, Visual).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", Escenario.Criterio(Visual, AA).Id, NoCumple);

        var visual = esc.Metricas().Perfiles.Single();

        Assert.True(visual.Funciones.Single().Usable);
        Assert.Equal(1, visual.A);
        Assert.Equal(RangoAccesibilidad.Medio, visual.Rango);
        Assert.Empty(visual.Incumplimientos);
        Assert.Equal(new[] { A }, visual.Niveles.Select(n => n.Nivel));
        Assert.Equal(EstadoNivel.Cumple, visual.Niveles.Single().Estado);
    }

    // ---------- Prueba 6 ----------

    [Fact]
    public void P06a_Con_L_AA_un_NoCumple_en_AA_deja_la_funcion_fuera()
    {
        var esc = new Escenario(AA, Visual).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", Escenario.Criterio(Visual, AA).Id, NoCumple);

        var visual = esc.Metricas().Perfiles.Single();

        Assert.False(visual.Funciones.Single().Usable);
        Assert.Equal((0, 1), (visual.A, visual.B));
    }

    [Fact]
    public void P06b_Con_L_AA_un_NoCumple_en_AAA_se_ignora()
    {
        var esc = new Escenario(AA, Visual).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", Escenario.Criterio(Visual, AAA).Id, NoCumple);

        var visual = esc.Metricas().Perfiles.Single();

        Assert.True(visual.Funciones.Single().Usable);
        Assert.Equal((1, 1), (visual.A, visual.B));
        Assert.Equal(RangoAccesibilidad.Alto, visual.Rango);
    }

    // ---------- Prueba 7 ----------

    [Fact]
    public void P07_Con_L_A_un_par_Pendiente_de_nivel_AAA_no_bloquea()
    {
        var esc = new Escenario(A, Visual).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", Escenario.Criterio(Visual, AAA).Id, Pendiente);

        var r = esc.Calcular();

        Assert.False(r.TienePendientes);
        Assert.NotNull(r.Metricas);
    }

    // ---------- Pruebas 8, 9 y 10: clasificación (D7) ----------

    [Theory]
    // Prueba 8: L = A
    [InlineData(A, null, RangoAccesibilidad.Medio)]
    [InlineData(A, A, RangoAccesibilidad.Basico)]
    // Prueba 9: L = AA
    [InlineData(AA, null, RangoAccesibilidad.Alto)]
    [InlineData(AA, AA, RangoAccesibilidad.Medio)]
    [InlineData(AA, A, RangoAccesibilidad.Basico)]
    // Prueba 10: L = AAA
    [InlineData(AAA, null, RangoAccesibilidad.MuyAlto)]
    [InlineData(AAA, AAA, RangoAccesibilidad.Alto)]
    [InlineData(AAA, AA, RangoAccesibilidad.Medio)]
    [InlineData(AAA, A, RangoAccesibilidad.Basico)]
    public void P08_P09_P10_Clasificacion_por_nivel_objetivo(NivelWcag objetivo, NivelWcag? nivelConFallo, RangoAccesibilidad esperado)
    {
        var esc = new Escenario(objetivo, Visual).ConFunciones(3).ResponderTodo(Cumple);
        if (nivelConFallo is { } n) esc.Responder("F-02", Escenario.Criterio(Visual, n).Id, NoCumple);

        Assert.Equal(esperado, esc.Metricas().Perfiles.Single().Rango);
    }

    [Fact]
    public void P10b_Fallo_en_AA_y_en_AAA_con_L_AAA_da_Medio()
    {
        var esc = new Escenario(AAA, Visual).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", Escenario.Criterio(Visual, AA).Id, NoCumple);
        esc.Responder("F-01", Escenario.Criterio(Visual, AAA).Id, NoCumple);
        Assert.Equal(RangoAccesibilidad.Medio, esc.Metricas().Perfiles.Single().Rango);
    }

    [Fact]
    public void Clasificacion_NoAplica_cuenta_como_cumplido_por_defecto_y_es_configurable()
    {
        var esc = new Escenario(AA, Visual).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", Escenario.Criterio(Visual, A).Id, NoAplica);

        Assert.Equal(RangoAccesibilidad.Alto, esc.Metricas().Perfiles.Single().Rango);

        var estricta = new ConfiguracionMetricas { NoAplicaCuentaComoCumpleEnClasificacion = false };
        Assert.Equal(RangoAccesibilidad.Basico, esc.Metricas(estricta).Perfiles.Single().Rango);
    }

    [Fact]
    public void Clasificacion_es_por_perfil()
    {
        var c = Escenario.Catalogo.Todos.First(x => x.Nivel == A && x.PerteneceA(Visual) && !x.PerteneceA(Cognitiva));
        var esc = new Escenario(AA, Visual, Cognitiva).ConFunciones(1).ResponderTodo(Cumple);
        esc.Responder("F-01", c.Id, NoCumple);

        var m = esc.Metricas();

        Assert.Equal(RangoAccesibilidad.Basico, m.Perfiles.Single(p => p.Perfil == Visual).Rango);
        Assert.Equal(RangoAccesibilidad.Alto, m.Perfiles.Single(p => p.Perfil == Cognitiva).Rango);
    }

    // ---------- Pruebas 15, 16 y 17: perfil SinDatos (D7 confirmada) ----------

    [Theory]
    [InlineData(A)]
    [InlineData(AA)]
    [InlineData(AAA)]
    public void P15_Perfil_solo_con_NoAplica_devuelve_SinDatos(NivelWcag objetivo)
    {
        var esc = new Escenario(objetivo, Visual).ConFunciones(3).ResponderTodo(NoAplica);

        var visual = esc.Metricas().Perfiles.Single();

        Assert.Equal(RangoAccesibilidad.SinDatos, visual.Rango);
        Assert.NotEqual(RangoAccesibilidad.MuyAlto, visual.Rango);
        Assert.NotEqual(RangoAccesibilidad.Alto, visual.Rango);
        Assert.All(visual.Niveles, n => Assert.Equal(EstadoNivel.SinDatos, n.Estado));
        Assert.Equal("Sin datos", visual.RangoEtiqueta);
        Assert.Equal(0, visual.B);
        Assert.Null(visual.X21);
    }

    [Fact]
    public void P16_Perfil_SinDatos_queda_fuera_del_promedio_de_X21()
    {
        // Criterio de Visual que no pertenece a Fisica: Fisica queda solo con NoAplica.
        var c = Escenario.Catalogo.Todos.First(x => x.Nivel == A && x.PerteneceA(Visual) && !x.PerteneceA(Fisica));
        var esc = new Escenario(A, Visual, Fisica).ConFunciones(2).ResponderTodo(NoAplica).ConIdiomas(1, 1);
        esc.Responder("F-01", c.Id, Cumple);
        esc.Responder("F-02", c.Id, NoCumple);

        var m = esc.Metricas();
        var visual = m.Perfiles.Single(p => p.Perfil == Visual);
        var fisica = m.Perfiles.Single(p => p.Perfil == Fisica);

        Assert.Equal(0.5, visual.X21!.Value, Precision);
        Assert.Equal(RangoAccesibilidad.Basico, visual.Rango);
        Assert.Equal(RangoAccesibilidad.SinDatos, fisica.Rango);
        Assert.Equal(visual.X21!.Value, m.X21!.Value, Precision);
        Assert.Equal(new[] { Fisica }, m.PerfilesSinDatos);
    }

    [Fact]
    public void P17_Todos_los_perfiles_SinDatos_dan_X21_e_indice_nulos_con_aviso()
    {
        var esc = new Escenario(AA, Visual, Cognitiva).ConFunciones(2).ResponderTodo(NoAplica).ConIdiomas(2, 2);

        var m = esc.Metricas();

        Assert.All(m.Perfiles, p => Assert.Equal(RangoAccesibilidad.SinDatos, p.Rango));
        Assert.Null(m.X21);
        Assert.Equal(1.0, m.Idiomas.X22!.Value, Precision);
        Assert.Null(m.IndiceGeneral);
        Assert.Null(m.IndiceGeneralPorcentaje);
        Assert.Contains(m.Avisos, a => a.Contains("X21 es nulo"));
        Assert.Contains(m.Avisos, a => a.Contains("índice general es nulo"));
    }

    // ---------- Pruebas 18, 19 y 20: salida por nivel (versión unitaria) ----------

    [Theory]
    [InlineData(RangoAccesibilidad.Basico, "Básico")]
    [InlineData(RangoAccesibilidad.Medio, "Medio")]
    [InlineData(RangoAccesibilidad.Alto, "Alto")]
    [InlineData(RangoAccesibilidad.MuyAlto, "Muy alto")]
    [InlineData(RangoAccesibilidad.SinDatos, "Sin datos")]
    public void P18_Etiquetas_de_rango_con_texto_exacto(RangoAccesibilidad rango, string etiqueta) =>
        Assert.Equal(etiqueta, EtiquetasRango.De(rango));

    [Fact]
    public void P18b_Todo_valor_del_enum_tiene_etiqueta() =>
        Assert.All(Enum.GetValues<RangoAccesibilidad>(), r => Assert.False(string.IsNullOrWhiteSpace(EtiquetasRango.De(r))));

    [Theory]
    [InlineData(A, new[] { A })]
    [InlineData(AA, new[] { A, AA })]
    [InlineData(AAA, new[] { A, AA, AAA })]
    public void P19_Niveles_son_exactamente_los_menores_o_iguales_al_objetivo_en_orden(NivelWcag objetivo, NivelWcag[] esperados)
    {
        var visual = new Escenario(objetivo, Visual).ConFunciones(1).ResponderTodo(Cumple).Metricas().Perfiles.Single();
        Assert.Equal(esperados, visual.Niveles.Select(n => n.Nivel));
    }

    [Fact]
    public void P20_Nivel_sin_Cumple_ni_NoCumple_devuelve_SinDatos_y_el_rango_no_cambia()
    {
        // L = AA: el nivel A se verifica (Cumple) y todo AA queda en NoAplica.
        var esc = new Escenario(AA, Visual).ConFunciones(2).ResponderTodo(NoAplica);
        foreach (var c in Escenario.Catalogo.Todos.Where(c => c.Nivel == A && c.PerteneceA(Visual)))
            esc.Responder("F-01", c.Id, Cumple);

        var visual = esc.Metricas().Perfiles.Single();

        Assert.Equal(new NivelPerfil(A, EstadoNivel.Cumple, 0), visual.Niveles[0]);
        Assert.Equal(new NivelPerfil(AA, EstadoNivel.SinDatos, 0), visual.Niveles[1]);
        // D7 no cambia: con B ≥ 1, un nivel solo con NoAplica cuenta como cumplido para el rango.
        Assert.Equal(RangoAccesibilidad.Alto, visual.Rango);
    }

    [Fact]
    public void Nivel_NoCumple_cuenta_criterios_distintos()
    {
        var c1 = Escenario.Criterio(Visual, AA, 0);
        var c2 = Escenario.Criterio(Visual, AA, 1);
        var esc = new Escenario(AA, Visual).ConFunciones(3).ResponderTodo(Cumple);
        esc.Responder("F-01", c1.Id, NoCumple);
        esc.Responder("F-02", c1.Id, NoCumple);
        esc.Responder("F-03", c2.Id, NoCumple);

        var visual = esc.Metricas().Perfiles.Single();

        Assert.Equal(new NivelPerfil(AA, EstadoNivel.NoCumple, 2), visual.Niveles[1]);
        Assert.Equal(EstadoNivel.Cumple, visual.Niveles[0].Estado);
        Assert.Equal(RangoAccesibilidad.Medio, visual.Rango);
    }

    // ---------- Otras reglas de la sección 8 ----------

    [Fact]
    public void Funciones_descartadas_no_cuentan_ni_generan_pendientes()
    {
        var esc = new Escenario(A, Visual).ConFunciones(2).ResponderTodo(Cumple);
        esc.Evaluacion.Funciones.Add(new Funcion { Id = "F-99", EvaluacionId = esc.Evaluacion.Id, Nombre = "Descartada", Estado = EstadoFuncion.Descartada });
        esc.Responder("F-99", Escenario.Criterio(Visual, A).Id, NoCumple);

        var visual = esc.Metricas().Perfiles.Single();

        Assert.Equal((2, 2), (visual.A, visual.B));
        Assert.Equal(RangoAccesibilidad.Medio, visual.Rango);
    }

    [Fact]
    public void X22_e_indice_son_nulos_sin_idiomas_requeridos()
    {
        var m = new Escenario(A, Visual).ConFunciones(1).ResponderTodo(Cumple).Metricas();
        Assert.Null(m.Idiomas.X22);
        Assert.Null(m.IndiceGeneral);
        Assert.Contains(m.Avisos, a => a.Contains("X22"));
    }

    [Fact]
    public void Idioma_implementado_no_requerido_no_suma_en_X22()
    {
        var esc = new Escenario(A, Visual).ConFunciones(1).ResponderTodo(Cumple).ConIdiomas(2, 1);
        esc.Evaluacion.Idiomas.Add(new IdiomaEvaluado { Codigo = "fr", Requerido = false, Implementado = true });
        Assert.Equal(0.5, esc.Metricas().Idiomas.X22!.Value, Precision);
    }

    [Fact]
    public void Umbral_P1_nulo_no_juzga_y_definido_si()
    {
        var esc = new Escenario(A, Visual).ConFunciones(2).ResponderTodo(Cumple);
        esc.Responder("F-02", Escenario.Criterio(Visual, A).Id, NoCumple);

        Assert.Null(esc.Metricas().Perfiles.Single().AlcanzaUmbral);

        var conUmbral = new ConfiguracionMetricas { UmbralAprobadoPorPerfil = new() { [Visual] = 0.8 } };
        var visual = esc.Metricas(conUmbral).Perfiles.Single();
        Assert.Equal(0.8, visual.Umbral);
        Assert.False(visual.AlcanzaUmbral);
    }

    [Fact]
    public void Clasificar_respeta_el_maximo_segun_el_nivel_objetivo()
    {
        var todos = new Dictionary<NivelWcag, bool> { [A] = true, [AA] = true, [AAA] = true };
        Assert.Equal(RangoAccesibilidad.Medio, CalculadorMetricas.Clasificar(todos, A));
        Assert.Equal(RangoAccesibilidad.Alto, CalculadorMetricas.Clasificar(todos, AA));
        Assert.Equal(RangoAccesibilidad.MuyAlto, CalculadorMetricas.Clasificar(todos, AAA));
    }
}
