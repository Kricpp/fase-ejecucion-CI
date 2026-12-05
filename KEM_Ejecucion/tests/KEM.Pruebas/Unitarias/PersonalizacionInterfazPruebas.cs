using KEM.Aplicacion.Metricas.PersonalizacionInterfaz;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.PersonalizacionInterfaz;

namespace KEM.Pruebas.Unitarias;

/// <summary>UOp-4-S (M4): inventario, A/B/X por pantalla, B = 0, edición de capturas y reinicio. Fixtures sintéticos.</summary>
public sealed class PersonalizacionInterfazPruebas
{
    private static (string?, DatosPantalla, ImagenRef?) P(string? id, string crit = "Alta") =>
        (id, new DatosPantalla("[Sintético] " + id, "Módulo", "", crit, "Alta"), ImagenRef.DeDemostracion((id ?? "x") + ".svg"));

    private static EvaluacionPersonalizacionInterfaz Crear(params (string?, DatosPantalla, ImagenRef?)[] p) =>
        EvaluacionPersonalizacionInterfaz.Crear(Guid.NewGuid(), "UOp-4-S", "[Sintético] Sistema", null, p);

    [Fact]
    public void Crear_normaliza_ids_y_niveles_y_abre_en_evaluacion()
    {
        var e = Crear(P(null, "Crítica"), P("UI-09"));
        Assert.Equal(["UI-01", "UI-09"], e.Estado.Pantallas.Select(p => p.Id));
        Assert.Equal("Media", e.Estado.Pantallas[0].Criticidad);
        Assert.Equal(EvaluacionPersonalizacionInterfaz.PasoEvaluacion, e.Estado.Paso);
        Assert.Equal("Cada pantalla debe tener un identificador diferente.",
            Assert.Throws<ErrorDominio>(() => Crear(P("A"), P("A"))).Message);
    }

    [Fact]
    public void A_es_personalizable_B_suma_deberia_y_X_solo_con_todas_revisadas()
    {
        var e = Crear(P("a"), P("b"), P("c"), P("d"));
        e.Responder("a", SituacionPersonalizacion.Personalizable);
        e.Responder("b", SituacionPersonalizacion.DeberiaSerlo);
        e.Responder("c", SituacionPersonalizacion.DeberiaSerlo);
        Assert.Null(e.Resultado());
        e.Responder("d", SituacionPersonalizacion.NoRequiere);
        Assert.Equal((1, 3, 4, 4, 2, 1, 0), e.Conteos());
        var r = ProcedimientoPersonalizacionInterfaz.AResultado(e.Resultado()!);
        Assert.Equal(("33.3%", "X = 1 / 3"), (r.Valor, r.Detalle)); // Intl es-PE: punto decimal
    }

    [Fact]
    public void B_cero_es_no_aplica()
    {
        var e = Crear(P("a"));
        e.Responder("a", SituacionPersonalizacion.NoRequiere);
        var r = ProcedimientoPersonalizacionInterfaz.AResultado(e.Resultado()!);
        Assert.Equal((false, "No aplica", "B = 0 · Sin pantallas que requieran personalización"), (r.Aplica, r.Valor, r.Detalle));
    }

    [Fact]
    public void Reemplazar_captura_borra_respuesta_y_devuelve_la_anterior()
    {
        var e = Crear(P("a"));
        e.Responder("a", SituacionPersonalizacion.Personalizable);
        e.Observar("a", "Nota");
        var datos = new DatosPantalla("Nuevo nombre", "Módulo", "Sub", "Baja", "Baja");
        Assert.Null(e.EditarPantalla("a", datos, null));
        Assert.Equal(SituacionPersonalizacion.Personalizable, e.Pantalla("a").Respuesta);
        var nueva = ImagenRef.DeEvidencia(Guid.NewGuid());
        Assert.Equal("a.svg", e.EditarPantalla("a", datos, nueva)!.Clave);
        Assert.Equal((null, "", "Nuevo nombre"), (e.Pantalla("a").Respuesta, e.Pantalla("a").Observacion, e.Pantalla("a").Nombre));
        Assert.Single(e.Evidencias());
    }

    [Fact]
    public void Agregar_exige_nombre_modulo_y_captura_eliminar_vaciar_y_reiniciar()
    {
        var e = Crear(P("a"), P("b"));
        Assert.Equal("Completa el nombre y el módulo.",
            Assert.Throws<ErrorDominio>(() => e.AgregarPantalla("n", new DatosPantalla("X", " ", null, null, null), ImagenRef.DeEvidencia(Guid.NewGuid()))).Message);
        Assert.Equal("Selecciona una captura de pantalla.",
            Assert.Throws<ErrorDominio>(() => e.AgregarPantalla("n", new DatosPantalla("X", "M", null, null, null), null)).Message);
        e.Responder("a", SituacionPersonalizacion.Personalizable);
        e.Observar("b", "x");
        e.Navegar(0, 1);
        e.Reiniciar();
        Assert.All(e.Estado.Pantallas, p => Assert.True(p.Respuesta is null && p.Observacion == ""));
        Assert.Equal((1, 0), (e.Estado.Paso, e.Estado.Indice));
        e.Navegar(1, 1);
        e.EliminarPantalla("b");
        Assert.Equal(0, e.Estado.Indice);
        Assert.Single(e.Vaciar());
        Assert.False(e.Completa);
    }
}
