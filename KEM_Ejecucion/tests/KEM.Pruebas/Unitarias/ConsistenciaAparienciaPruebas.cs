using KEM.Aplicacion.Metricas.ConsistenciaApariencia;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.ConsistenciaApariencia;

namespace KEM.Pruebas.Unitarias;

/// <summary>UOp-8-S (M8): inventario, agrupación, confirmación por grupo y X = 1 − A/B (sin normalizar).</summary>
public sealed class ConsistenciaAparienciaPruebas
{
    private static PantallaApariencia P(string id) => new(id, $"[Sintético] {id}", "Módulo", "Sub", ImagenRef.DeDemostracion($"{id}.svg"));

    private static EvaluacionConsistenciaApariencia Nueva(int n = 4) =>
        EvaluacionConsistenciaApariencia.Crear(Guid.NewGuid(), "UOp-8-S", "[Sintético] Sistema", "Alcance", null,
            Enumerable.Range(1, n).Select(i => P($"UI-{i}")).ToList());

    /// <summary>Dos grupos completos: G1 = {UI-1, UI-2}, G2 = {UI-3, UI-4}.</summary>
    private static EvaluacionConsistenciaApariencia Agrupada()
    {
        var e = Nueva();
        e.CrearGrupo("G1"); e.CrearGrupo("G2");
        e.EditarGrupo("G1", "Listados", "Comparten tabla");
        e.EditarGrupo("G2", "Formularios", "Comparten campos");
        e.Mover("UI-1", "G1", null); e.Mover("UI-2", "G1", null);
        e.Mover("UI-3", "G2", null); e.Mover("UI-4", "G2", null);
        return e;
    }

    [Fact]
    public void Validacion_del_inventario()
    {
        Assert.Equal(EvaluacionConsistenciaApariencia.MensajeInventarioVacio,
            Assert.Throws<ErrorDominio>(() => EvaluacionConsistenciaApariencia.Crear(Guid.NewGuid(), "UOp-8-S", null, null, null, [])).Message);
        Assert.Equal(EvaluacionConsistenciaApariencia.MensajeIdsRepetidos,
            Assert.Throws<ErrorDominio>(() => EvaluacionConsistenciaApariencia.Crear(Guid.NewGuid(), "UOp-8-S", null, null, null, [P("A"), P("A")])).Message);
        Assert.Equal(EvaluacionConsistenciaApariencia.MensajeSinCaptura,
            Assert.Throws<ErrorDominio>(() => EvaluacionConsistenciaApariencia.Crear(Guid.NewGuid(), "UOp-8-S", null, null, null, [P("A") with { Captura = null }])).Message);
        var e = EvaluacionConsistenciaApariencia.Crear(Guid.NewGuid(), "UOp-8-S", null, null, null, [P("X") with { Id = "", Nombre = "" }]);
        Assert.Equal(("UI-1", "UI-1", "Sistema en evaluación"), (e.Estado.Pantallas[0].Id, e.Estado.Pantallas[0].Nombre, e.Estado.Sistema));
        Assert.Empty(e.Estado.Grupos); // M-06: sin grupos residuales
    }

    [Fact]
    public void Problemas_bloquean_la_comparacion()
    {
        var e = Nueva();
        Assert.Equal(["4 pantalla(s) sin agrupar.", "Cree los grupos de comparación."], e.Problemas());
        Assert.Equal(EvaluacionConsistenciaApariencia.MensajeAgrupacionIncompleta, Assert.Throws<ErrorDominio>(e.IrAComparar).Message);
        e.CrearGrupo("G1");
        Assert.Equal("Grupo 1", e.Grupo("G1").Nombre);
        e.EditarGrupo("G1", "", null);
        e.Mover("UI-1", "G1", null);
        Assert.Contains("Grupo sin nombre: necesita al menos dos pantallas.", e.Problemas());
        Assert.Contains("Grupo sin nombre: complete el nombre y el criterio de agrupación.", e.Problemas());
        e = Agrupada();
        Assert.Empty(e.Problemas());
        e.IrAComparar();
        Assert.Equal(EvaluacionConsistenciaApariencia.PasoComparar, e.Estado.Paso);
    }

    [Fact]
    public void X_es_uno_menos_A_sobre_B_y_requiere_confirmar_todos_los_grupos()
    {
        var e = Agrupada();
        e.Marcar("UI-2", true);
        Assert.Equal(EvaluacionConsistenciaApariencia.MensajeDiscordantesIncompletas, Assert.Throws<ErrorDominio>(() => e.ConfirmarGrupo("G1")).Message);
        e.DefinirAspectos("UI-2", ["Tipografía", "Colores"]);
        Assert.Equal(["Colores", "Tipografía"], e.Marca("UI-2")!.Aspectos); // orden del prototipo
        Assert.Throws<ErrorDominio>(() => e.DefinirAspectos("UI-2", ["Otro"]));
        e.Observar("UI-2", "Encabezado distinto");
        e.ConfirmarGrupo("G1");
        Assert.Null(e.Resultado());
        e.ConfirmarGrupo("G2");
        var r = e.Resultado()!;
        Assert.Equal((1, 4, 0.75m), (r.A, r.B, r.X));
        var dto = ProcedimientoConsistenciaApariencia.AResultado(r);
        Assert.Equal(("0,75", "75,0 % · X = 1 − 1/4"), (dto.Valor, dto.Detalle));

        e.Observar("UI-2", "Otra nota"); // editar desconfirma el grupo
        Assert.False(e.Grupo("G1").Confirmado);
        Assert.Null(e.Resultado());
    }

    [Fact]
    public void Cero_discordantes_da_uno_y_todas_discordantes_da_cero()
    {
        var e = Agrupada();
        e.ConfirmarGrupo("G1"); e.ConfirmarGrupo("G2");
        Assert.Equal(1m, e.Resultado()!.X);
        foreach (var id in new[] { "UI-1", "UI-2", "UI-3", "UI-4" })
        { e.Marcar(id, true); e.DefinirAspectos(id, ["Colores"]); e.Observar(id, "Diferente"); }
        e.ConfirmarGrupo("G1"); e.ConfirmarGrupo("G2");
        var r = e.Resultado()!;
        Assert.Equal((4, 4, 0m), (r.A, r.B, r.X)); // cero es un resultado, no N/A
        Assert.True(r.Aplica);
    }

    [Fact]
    public void Mover_borra_la_marca_y_desconfirma_eliminar_y_nueva_evaluacion()
    {
        var e = Agrupada();
        e.Marcar("UI-1", true);
        e.ConfirmarGrupo("G2");
        e.Reordenar("UI-4", 0);
        Assert.Equal(["UI-4", "UI-3"], e.Grupo("G2").Pantallas);
        Assert.True(e.Grupo("G2").Confirmado); // reordenar no altera la revisión
        e.Mover("UI-1", "G2", "UI-3");
        Assert.Equal(["UI-4", "UI-1", "UI-3"], e.Grupo("G2").Pantallas);
        Assert.Null(e.Marca("UI-1"));
        Assert.False(e.Grupo("G2").Confirmado);
        e.Marcar("UI-4", true);
        e.EliminarGrupo("G2");
        Assert.Null(e.Marca("UI-4"));
        Assert.Equal(["UI-1", "UI-3", "UI-4"], e.SinAgrupar().Select(p => p.Id));
        Assert.Equal(["UI-2"], e.Grupo("G1").Pantallas);
        e.DefinirEvaluador("Evaluador");
        e.NuevaEvaluacion();
        Assert.Equal((0, 0, "", 4), (e.Estado.Grupos.Count, e.Estado.Marcas.Count, e.Estado.Evaluador, e.Estado.Pantallas.Count));
    }
}
