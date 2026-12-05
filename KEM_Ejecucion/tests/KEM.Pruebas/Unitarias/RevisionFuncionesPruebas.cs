using KEM.Dominio;
using KEM.Dominio.Calculo;
using KEM.Dominio.Metricas.RevisionFunciones;

namespace KEM.Pruebas.Unitarias;

/// <summary>Reglas del agregado de revisión de funciones (L_M1 · ULe-1-G y AR_M1 · UAp-1-G) y cálculo X = A/B.</summary>
public sealed class RevisionFuncionesPruebas
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private static Guid NuevoId() => Guid.NewGuid();

    private static EvaluacionRevisionFunciones Ule() =>
        new(Guid.NewGuid(), "ULe-1-G", ReglasRevisionFunciones.CompletitudOrientacionUsuario, Ahora);

    private static EvaluacionRevisionFunciones Uap() =>
        new(Guid.NewGuid(), "UAp-1-G", ReglasRevisionFunciones.CompletitudDescripcion, Ahora);

    // ───── Fórmula ─────

    [Theory]
    [InlineData(3, 4, 0.75)]
    [InlineData(0, 5, 0)]   // A = 0
    [InlineData(5, 5, 1)]
    public void Proporcion_calcula_A_sobre_B(int a, int b, double esperado)
    {
        var r = ResultadoProporcion.Calcular(a, b);
        Assert.True(r.Aplica);
        Assert.Equal((decimal)esperado, r.X);
    }

    [Fact]
    public void Proporcion_con_B_cero_no_aplica()
    {
        var r = ResultadoProporcion.Calcular(0, 0);
        Assert.False(r.Aplica);
        Assert.Null(r.X);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(3, 2)]
    [InlineData(0, -1)]
    public void Proporcion_rechaza_valores_fuera_de_rango(int a, int b) =>
        Assert.Throws<ErrorDominio>(() => ResultadoProporcion.Calcular(a, b));

    // ───── Importación ─────

    [Fact]
    public void Importar_quita_vinetas_y_numeracion_y_omite_duplicados_sin_tildes_ni_mayusculas()
    {
        var e = Ule();
        var agregadas = e.ImportarLista("- Registrar vehículo\n2) Consultar SOAT\n\n• registrar  VEHICULO\n* Emitir reporte", OrigenFuncion.Manual, NuevoId, Ahora);

        Assert.Equal(3, agregadas);
        Assert.Equal(["Registrar vehículo", "Consultar SOAT", "Emitir reporte"], e.Funciones.Select(f => f.Nombre));
        Assert.Equal(0, e.ImportarLista("Consultar soat", OrigenFuncion.Manual, NuevoId, Ahora));
    }

    [Fact]
    public void Importar_valida_lista_vacia_y_longitud()
    {
        var e = Ule();
        Assert.Equal("Pega al menos una función.", Assert.Throws<ErrorDominio>(() => e.ImportarLista(" \n  \n", OrigenFuncion.Manual, NuevoId, Ahora)).Message);
        Assert.Throws<ErrorDominio>(() => e.ImportarLista(new string('x', 251), OrigenFuncion.Manual, NuevoId, Ahora));
    }

    // ───── Etapas (allowed) y verificación ─────

    [Fact]
    public void Etapas_se_habilitan_como_en_el_prototipo()
    {
        var e = Ule();
        Assert.True(e.Permitido(0));
        Assert.False(e.Permitido(1));

        e.ImportarLista("F1\nF2", OrigenFuncion.Manual, NuevoId, Ahora);
        Assert.True(e.Permitido(1));
        Assert.False(e.Permitido(2));

        var (f1, f2) = (e.Funciones[0].Id, e.Funciones[1].Id);
        e.MarcarImplementacion(f1, true, Ahora);
        Assert.False(e.Permitido(2));
        e.MarcarImplementacion(f2, false, Ahora);
        Assert.True(e.Permitido(2));
        Assert.False(e.Permitido(3));

        e.Revisar(f1, RevisionFuncion.Documentada, null, Ahora);
        Assert.True(e.Permitido(3));
        Assert.True(e.Completa);
    }

    [Fact]
    public void Navegar_a_etapa_no_permitida_cae_en_la_ultima_permitida()
    {
        var e = Ule();
        e.ImportarLista("F1", OrigenFuncion.Manual, NuevoId, Ahora);
        e.Navegar(3, null, Ahora);
        Assert.Equal(1, e.Paso);
    }

    [Fact]
    public void Solo_se_revisan_funciones_implementadas_y_con_verificacion_completa()
    {
        var e = Ule();
        e.ImportarLista("F1\nF2", OrigenFuncion.Manual, NuevoId, Ahora);
        var f1 = e.Funciones[0].Id;
        e.MarcarImplementacion(f1, true, Ahora);
        Assert.Throws<ErrorDominio>(() => e.Revisar(f1, RevisionFuncion.Documentada, null, Ahora)); // F2 sin verificar
        e.MarcarImplementacion(e.Funciones[1].Id, false, Ahora);
        Assert.Throws<ErrorDominio>(() => e.Revisar(e.Funciones[1].Id, RevisionFuncion.Documentada, null, Ahora));
        Assert.Throws<ErrorDominio>(() => e.Revisar(f1, null, new string('o', 3001), Ahora));
    }

    [Fact]
    public void Editar_nombre_reinicia_verificacion_revision_y_observacion_pero_no_si_solo_cambia_la_referencia()
    {
        var e = Ule();
        e.ImportarLista("Registrar vehículo", OrigenFuncion.Manual, NuevoId, Ahora);
        var f = e.Funciones[0];
        e.MarcarImplementacion(f.Id, true, Ahora);
        e.Revisar(f.Id, RevisionFuncion.Documentada, "ok", Ahora);

        e.EditarFuncion(f.Id, "REGISTRAR VEHICULO", "RF-01", Ahora);
        Assert.Equal((true, RevisionFuncion.Documentada, "ok", "RF-01"), (f.Implementada, f.Revision, f.Observacion, f.Referencia));

        e.EditarFuncion(f.Id, "Dar de baja vehículo", null, Ahora);
        Assert.Equal((null, RevisionFuncion.SinRevisar, ""), (f.Implementada, f.Revision, f.Observacion));
    }

    [Fact]
    public void Editar_a_un_nombre_existente_se_rechaza()
    {
        var e = Ule();
        e.ImportarLista("Uno\nDos", OrigenFuncion.Manual, NuevoId, Ahora);
        var ex = Assert.Throws<ErrorDominio>(() => e.EditarFuncion(e.Funciones[1].Id, "uno", null, Ahora));
        Assert.Equal("Esta función ya está en el inventario.", ex.Message);
    }

    // ───── Resultado ─────

    [Fact]
    public void Resultado_cuenta_documentadas_sobre_implementadas()
    {
        var e = Ule();
        e.ImportarLista("F1\nF2\nF3\nF4", OrigenFuncion.Manual, NuevoId, Ahora);
        var f = e.Funciones;
        e.MarcarImplementacion(f[0].Id, true, Ahora);
        e.MarcarImplementacion(f[1].Id, true, Ahora);
        e.MarcarImplementacion(f[2].Id, true, Ahora);
        e.MarcarImplementacion(f[3].Id, false, Ahora); // no cuenta en B
        e.Revisar(f[0].Id, RevisionFuncion.Documentada, null, Ahora);
        e.Revisar(f[1].Id, RevisionFuncion.NoDocumentada, null, Ahora);
        e.Revisar(f[2].Id, RevisionFuncion.Documentada, null, Ahora);

        var r = e.Resultado();
        Assert.Equal((2, 3), (r.A, r.B));
        Assert.Equal(2m / 3m, r.X);
    }

    [Fact]
    public void Resultado_con_ninguna_implementada_es_completo_y_no_aplica()
    {
        var e = Ule();
        e.ImportarLista("F1", OrigenFuncion.Manual, NuevoId, Ahora);
        e.MarcarImplementacion(e.Funciones[0].Id, false, Ahora);
        Assert.True(e.Completa);
        Assert.False(e.Resultado().Aplica);
    }

    // ───── Reglas propias de AR_M1 (UAp-1-G) ─────

    [Fact]
    public void Uap_exige_srs_adjunto_y_confirmado_para_importar_y_avanzar()
    {
        var e = Uap();
        var ex = Assert.Throws<ErrorDominio>(() => e.ImportarLista("F1", OrigenFuncion.Manual, NuevoId, Ahora));
        Assert.Equal("Adjunta el SRS y confirma que corresponde al sistema evaluado.", ex.Message);

        e.VincularDocumento(new DocumentoVinculado(Guid.NewGuid(), "SRS.pdf"), Ahora);
        Assert.Throws<ErrorDominio>(() => e.ImportarLista("F1", OrigenFuncion.Manual, NuevoId, Ahora));
        e.ConfirmarDocumento(true, Ahora);
        e.ImportarLista("F1", OrigenFuncion.Manual, NuevoId, Ahora);
        Assert.True(e.Permitido(1));

        e.ConfirmarDocumento(false, Ahora);
        Assert.False(e.Permitido(1));
    }

    [Fact]
    public void Uap_cambiar_srs_reinicia_revisiones_observaciones_confirmacion_y_etapa()
    {
        var e = Uap();
        e.VincularDocumento(new DocumentoVinculado(Guid.NewGuid(), "SRS-v1.pdf"), Ahora);
        e.ConfirmarDocumento(true, Ahora);
        e.ImportarLista("F1", OrigenFuncion.Manual, NuevoId, Ahora);
        var f = e.Funciones[0];
        e.MarcarImplementacion(f.Id, true, Ahora);
        e.Revisar(f.Id, RevisionFuncion.Documentada, "sección 3", Ahora);
        e.Navegar(3, null, Ahora);

        var anterior = e.VincularDocumento(new DocumentoVinculado(Guid.NewGuid(), "SRS-v2.pdf"), Ahora);

        Assert.Equal("SRS-v1.pdf", anterior!.Nombre);
        Assert.Equal((RevisionFuncion.SinRevisar, "", true), (f.Revision, f.Observacion, f.Implementada == true));
        Assert.False(e.DocumentoConfirmado);
        Assert.Equal(0, e.Paso);
    }

    [Fact]
    public void Ule_cambiar_documento_conserva_las_revisiones()
    {
        var e = Ule();
        e.VincularDocumento(new DocumentoVinculado(Guid.NewGuid(), "Manual-v1.pdf"), Ahora);
        e.ImportarLista("F1", OrigenFuncion.Manual, NuevoId, Ahora);
        var f = e.Funciones[0];
        e.MarcarImplementacion(f.Id, true, Ahora);
        e.Revisar(f.Id, RevisionFuncion.Documentada, "ok", Ahora);

        e.VincularDocumento(new DocumentoVinculado(Guid.NewGuid(), "Manual-v2.pdf"), Ahora);
        Assert.Equal((RevisionFuncion.Documentada, "ok"), (f.Revision, f.Observacion));
    }

    [Fact]
    public void Reiniciar_borra_todo_y_devuelve_los_documentos_desvinculados()
    {
        var e = Ule();
        e.VincularDocumento(new DocumentoVinculado(Guid.NewGuid(), "Manual.pdf"), Ahora);
        e.VincularSrsExtraccion(new DocumentoVinculado(Guid.NewGuid(), "SRS.md"), Ahora);
        e.AgregarFunciones([("F1", "RF-1")], OrigenFuncion.ExtraccionSimulada, "Demostración", NuevoId, Ahora);

        var documentos = e.Reiniciar(Ahora);

        Assert.Equal(2, documentos.Count);
        Assert.Empty(e.Funciones);
        Assert.Null(e.EtiquetaDemostracion);
        Assert.False(e.TieneDatos);
        Assert.True(e.IndicacionesVistas);
    }
}
