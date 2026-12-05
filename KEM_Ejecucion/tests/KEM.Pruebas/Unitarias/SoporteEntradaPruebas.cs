using KEM.Aplicacion.Metricas.SoporteEntrada;
using KEM.Dominio;
using KEM.Dominio.Metricas.SoporteEntrada;

namespace KEM.Pruebas.Unitarias;

/// <summary>UOp-9-S (M9): validación del alcance, matriz de soporte, regla A sin soporte parcial (M-03) y formato.</summary>
public sealed class SoporteEntradaPruebas
{
    private static readonly ModuloEntrada M1 = new("m1", "[Sintético] Módulo 1");
    private static readonly ModuloEntrada M2 = new("m2", "[Sintético] Módulo 2");

    private static EvaluacionSoporteEntrada Nueva(int n = 3, string[]? formas = null) =>
        EvaluacionSoporteEntrada.Crear(Guid.NewGuid(), "UOp-9-S", "[Sintético] Sistema", null, formas ?? ["Teclado", "Mouse", "Voz"], null,
            [M1, M2], Enumerable.Range(0, n).Select(i => new DatosFuncionEntrada($"f{i}", "m1", $"[Sintético] F{i}", true)).ToList());

    [Fact]
    public void Validacion_del_alcance_y_filtro_de_priorizadas()
    {
        Assert.Equal(EvaluacionSoporteEntrada.MensajeDatosInvalidos, Assert.Throws<ErrorDominio>(() => Nueva(formas: [])).Message);
        Assert.Equal(EvaluacionSoporteEntrada.MensajeDatosInvalidos, Assert.Throws<ErrorDominio>(() => Nueva(formas: ["A", "A"])).Message);
        Assert.Equal(EvaluacionSoporteEntrada.MensajeDatosInvalidos,
            Assert.Throws<ErrorDominio>(() => Nueva(formas: Enumerable.Range(0, 13).Select(i => $"F{i}").ToArray())).Message);
        Assert.Equal(EvaluacionSoporteEntrada.MensajeAlcanceInvalido, Assert.Throws<ErrorDominio>(() =>
            EvaluacionSoporteEntrada.Crear(Guid.NewGuid(), "UOp-9-S", null, null, ["Teclado"], null, [M1, M1], [])).Message);
        Assert.Equal(EvaluacionSoporteEntrada.MensajeFuncionInvalida, Assert.Throws<ErrorDominio>(() =>
            EvaluacionSoporteEntrada.Crear(Guid.NewGuid(), "UOp-9-S", null, null, ["Teclado"], null, [M1], [new("f", "m9", "F", true)])).Message);
        var e = EvaluacionSoporteEntrada.Crear(Guid.NewGuid(), "UOp-9-S", null, null, ["Teclado"], null, [M1],
            [new("f1", "m1", "F1", true), new("f2", "m1", "F2", false), new("f3", "m1", "F3", null)]);
        Assert.Equal(["f1", "f3"], e.Estado.Funciones.Select(f => f.Id));
        Assert.Equal(EvaluacionSoporteEntrada.CatalogoPrototipo, e.Estado.Catalogo);
    }

    [Fact]
    public void Marcar_en_un_grupo_desmarca_el_otro_y_la_revision()
    {
        var e = Nueva();
        e.Marcar("f0", GrupoSoporte.Soporta, "Teclado", true);
        e.Revisar("f0", true);
        e.Marcar("f0", GrupoSoporte.Falta, "Teclado", true);
        var f = e.Funcion("f0");
        Assert.Equal((0, 1, false), (f.Soporta.Count, f.Faltan.Count, f.Revisada));
        e.Marcar("f0", GrupoSoporte.Soporta, "Mouse", false); // desmarcar en un grupo no toca el otro
        Assert.Equal(["Teclado"], e.Funcion("f0").Faltan);
        Assert.Equal(EvaluacionSoporteEntrada.MensajeMarcaRequerida, Assert.Throws<ErrorDominio>(() => e.Revisar("f1", true)).Message);
        Assert.Throws<ErrorDominio>(() => e.Marcar("f0", GrupoSoporte.Soporta, "Lápiz digital", true));
    }

    [Fact]
    public void A_exige_soporte_completo_sin_parcial_y_formato_entero()
    {
        var e = Nueva();
        Assert.Equal(EvaluacionSoporteEntrada.MensajePendientes(3), Assert.Throws<ErrorDominio>(() => e.Navegar(1)).Message);
        e.Marcar("f0", GrupoSoporte.Soporta, "Teclado", true);                                       // A
        e.Marcar("f1", GrupoSoporte.Soporta, "Teclado", true); e.Marcar("f1", GrupoSoporte.Falta, "Voz", true); // parcial: no A
        e.Marcar("f2", GrupoSoporte.Falta, "Mouse", true);                                           // sin soporte: no A
        foreach (var id in new[] { "f0", "f1", "f2" }) e.Revisar(id, true);
        e.Observar("f1", "Dictado");
        Assert.True(e.Funcion("f1").Revisada); // observar no desmarca
        var r = e.Resultado()!;
        Assert.Equal((1, 3), (r.A, r.B));
        var dto = ProcedimientoSoporteEntrada.AResultado(r);
        Assert.Equal(("33 %", "1 / 3"), (dto.Valor, dto.Detalle));
        e.Navegar(1);
        Assert.Equal(EvaluacionSoporteEntrada.PasoResultados, e.Estado.Paso);
        Assert.Equal(67, ProcedimientoSoporteEntrada.PorcentajeEntero(2m / 3));
        Assert.Equal(1, ProcedimientoSoporteEntrada.PorcentajeEntero(0.005m)); // Math.round: mitades hacia arriba
        Assert.Equal(0, ProcedimientoSoporteEntrada.PorcentajeEntero(0m));

        e.ReiniciarRespuestas();
        Assert.Equal((0, 3, EvaluacionSoporteEntrada.PasoMatriz), (e.Conteos().Revisadas, e.Conteos().Pendientes, e.Estado.Paso));
        Assert.Equal("", e.Funcion("f1").Observacion);
    }

    [Fact]
    public void Formas_de_entrada_filtran_marcas_y_desmarcan_todo()
    {
        var e = Nueva(1);
        e.Marcar("f0", GrupoSoporte.Soporta, "Teclado", true); e.Marcar("f0", GrupoSoporte.Falta, "Voz", true);
        e.Revisar("f0", true);
        e.DefinirFormas(["Teclado", "Mouse", "Voz"], "teclado"); // sin cambios («Otra» repetida sin distinguir mayúsculas)
        Assert.True(e.Funcion("f0").Revisada);
        e.DefinirFormas(["Teclado", "Pantalla táctil"], "Lector RFID");
        Assert.Equal(["Teclado", "Pantalla táctil", "Lector RFID"], e.Estado.Formas);
        Assert.Equal(["Teclado"], e.Funcion("f0").Soporta);
        Assert.Equal((0, false), (e.Funcion("f0").Faltan.Count, e.Funcion("f0").Revisada));
        Assert.Equal(EvaluacionSoporteEntrada.MensajeAlMenosUnaForma, Assert.Throws<ErrorDominio>(() => e.DefinirFormas([], " ")).Message);
        Assert.Throws<ErrorDominio>(() => e.DefinirFormas(["Inexistente"], null));
    }

    [Fact]
    public void Funciones_agregar_editar_y_eliminar()
    {
        var e = Nueva(1);
        Assert.Equal(EvaluacionSoporteEntrada.MensajeNombreVacio, Assert.Throws<ErrorDominio>(() => e.GuardarFuncion(null, "n1", "m1", "  ")).Message);
        Assert.Equal(EvaluacionSoporteEntrada.MensajeFuncionDuplicada,
            Assert.Throws<ErrorDominio>(() => e.GuardarFuncion(null, "n1", "m1", "[SINTÉTICO] f0")).Message);
        e.GuardarFuncion(null, "n1", "m2", "[Sintético] F0"); // mismo nombre en otro módulo: permitido
        e.Marcar("f0", GrupoSoporte.Soporta, "Mouse", true); e.Revisar("f0", true);
        e.GuardarFuncion("f0", "x", "m1", "[Sintético] F0");  // sin cambios: sigue revisada
        Assert.True(e.Funcion("f0").Revisada);
        e.GuardarFuncion("f0", "x", "m1", "[Sintético] Renombrada");
        Assert.False(e.Funcion("f0").Revisada);
        e.EliminarFuncion("n1");
        Assert.Single(e.Estado.Funciones);
        e.EliminarFuncion("f0");
        Assert.Equal(EvaluacionSoporteEntrada.MensajeSinFunciones, Assert.Throws<ErrorDominio>(() => e.Navegar(1)).Message);
    }
}
