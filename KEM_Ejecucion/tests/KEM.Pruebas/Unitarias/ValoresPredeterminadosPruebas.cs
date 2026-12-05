using KEM.Aplicacion.Metricas.ValoresPredeterminados;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.ValoresPredeterminados;

namespace KEM.Pruebas.Unitarias;

/// <summary>ULe-2-S (L_M2): filtro de alcance, etapas, confirmación, A/B/X, B = 0, edición y reinicio. Fixtures sintéticos.</summary>
public sealed class ValoresPredeterminadosPruebas
{
    private static CapturaPantalla Cap(string id) => new(id, "Principal", ImagenRef.DeDemostracion(id + ".png"), true);

    private static PantallaAlcance Pantalla(string id, int campos, string frecuencia = "Alta", string criticidad = "Alta",
        bool priorizada = true, bool entrada = true) =>
        new(id, "[Sintético] " + id, "Tarea " + id, frecuencia, criticidad, priorizada, entrada, [Cap("c-" + id)],
            Enumerable.Range(1, campos).Select(i => new CampoAlcance($"{id}-f{i}", null, $"Campo {i}", "", null)).ToList());

    private static EvaluacionValoresPredeterminados Crear(params PantallaAlcance[] p) =>
        EvaluacionValoresPredeterminados.Crear(Guid.NewGuid(), "ULe-2-S", "[Sintético] Sistema", true, null, p);

    private static EvaluacionValoresPredeterminados Confirmada(params PantallaAlcance[] p)
    {
        var e = Crear(p);
        foreach (var s in e.Pantallas) foreach (var c in s.Capturas) e.ConfirmarCaptura(s.Id, c.Id);
        return e;
    }

    [Fact]
    public void Crear_aplica_el_filtro_del_prototipo_y_desconfirma_las_capturas()
    {
        var e = Crear(Pantalla("a", 2), Pantalla("b", 1, frecuencia: "Media"), Pantalla("c", 1, criticidad: "Crítica"),
            Pantalla("d", 1, priorizada: false), Pantalla("e", 1, entrada: false), Pantalla("f", 1, frecuencia: "muy alta", criticidad: "critical"));
        Assert.Equal(["a", "c", "f"], e.Pantallas.Select(p => p.Id));
        Assert.All(e.Pantallas.SelectMany(p => p.Capturas), c => Assert.False(c.Revisada));
        Assert.False(e.Permitido(2));
    }

    [Fact]
    public void Crear_rechaza_ids_repetidos_y_campos_de_otra_captura()
    {
        Assert.Throws<ErrorDominio>(() => Crear(Pantalla("a", 1), Pantalla("a", 1)));
        var mala = Pantalla("x", 0) with { Campos = [new CampoAlcance("x-1", "otra", "Campo", null, null)] };
        Assert.Throws<ErrorDominio>(() => Crear(mala));
    }

    [Fact]
    public void Ultima_captura_sin_campos_no_se_confirma()
    {
        var e = Crear(Pantalla("a", 0));
        var ex = Assert.Throws<ErrorDominio>(() => e.ConfirmarCaptura("a", "c-a"));
        Assert.Equal("Detecta las etiquetas o añade los campos.", ex.Message);
    }

    [Fact]
    public void Formula_A_entre_B_y_no_aplica_no_cuenta()
    {
        var e = Confirmada(Pantalla("a", 4));
        Assert.True(e.Permitido(2));
        Assert.False(e.Permitido(1)); // la etapa de clasificación ya no existe
        e.Responder("a-f1", RespuestaLlenado.Si);
        e.Responder("a-f2", RespuestaLlenado.No);
        e.Responder("a-f3", RespuestaLlenado.No);
        Assert.False(e.Permitido(3));
        Assert.Null(e.Resultado());
        e.Responder("a-f4", RespuestaLlenado.NoAplica);
        var r = e.Resultado()!;
        Assert.Equal((1, 3, true), (r.A, r.B, r.Aplica));
        Assert.Equal(1m / 3m, r.X);
        Assert.True(e.Completa);
    }

    [Fact]
    public void B_cero_es_no_aplica_y_no_cero()
    {
        var e = Confirmada(Pantalla("a", 2));
        e.Responder("a-f1", RespuestaLlenado.NoAplica);
        e.Responder("a-f2", RespuestaLlenado.NoAplica);
        Assert.True(e.Permitido(3));
        var r = e.Resultado()!;
        Assert.Equal((0, 0, false), (r.A, r.B, r.Aplica));
        Assert.Null(r.X);
    }

    [Fact]
    public void Todos_si_dan_cien_por_ciento_y_todos_no_cero()
    {
        var e = Confirmada(Pantalla("a", 2));
        e.Responder("a-f1", RespuestaLlenado.Si);
        e.Responder("a-f2", RespuestaLlenado.Si);
        Assert.Equal(1m, e.Resultado()!.X);
        e.Responder("a-f1", RespuestaLlenado.No);
        e.Responder("a-f2", RespuestaLlenado.No);
        Assert.Equal(0m, e.Resultado()!.X);
    }

    [Fact]
    public void No_se_responde_sin_inventario_confirmado_ni_se_navega_a_etapas_bloqueadas()
    {
        var e = Crear(Pantalla("a", 1));
        Assert.Throws<ErrorDominio>(() => e.Responder("a-f1", RespuestaLlenado.Si));
        Assert.Throws<ErrorDominio>(() => e.Navegar(2, null));
    }

    [Fact]
    public void Registro_anterior_conserva_resultado_y_el_paso_de_clasificacion_pasa_a_verificacion()
    {
        var e = Confirmada(Pantalla("a", 3));
        var s = e.Estado.Pantallas[0];
        var antiguo = e.Estado with
        {
            Paso = 1,
            Pantallas = [s with { Campos = [
                s.Campos[0] with { Clasificacion = ClasificacionCampo.Tiene, Automatico = true },
                s.Campos[1] with { Clasificacion = ClasificacionCampo.FaltaPeroDeberia },
                s.Campos[2] with { Clasificacion = ClasificacionCampo.NoAplica }] }]
        };
        var r = EvaluacionValoresPredeterminados.Rehidratar(antiguo);
        Assert.Equal(EvaluacionValoresPredeterminados.PasoVerificacion, r.Estado.Paso);
        Assert.Equal((1, 2), r.Conteos());
        Assert.True(r.Completa);
    }

    [Fact]
    public void Editar_nombre_reinicia_respuestas_y_marca_la_captura_para_revision()
    {
        var e = Confirmada(Pantalla("a", 1));
        e.Responder("a-f1", RespuestaLlenado.Si);
                var evid = Guid.NewGuid();
        e.AdjuntarEvidencia("a-f1", new EvidenciaCampo(evid, "e.png"));
        var liberadas = e.EditarCampo("a-f1", "Campo renombrado", "", null);
        Assert.Equal([evid], liberadas);
        var f = e.Pantallas[0].Campos[0];
        Assert.Equal((null, null), (f.Respuesta, f.Evidencia));
        Assert.False(e.Pantallas[0].Confirmada);
        Assert.False(e.Permitido(2));
    }

    [Fact]
    public void Solo_ubicacion_conserva_respuestas_pero_pide_revisar()
    {
        var e = Confirmada(Pantalla("a", 1));
        e.Responder("a-f1", RespuestaLlenado.NoAplica);
        e.EditarCampo("a-f1", "Campo 1", "", Ubicacion.Crear(1, 2, 10, 5));
        Assert.Equal(ClasificacionCampo.NoAplica, e.Pantallas[0].Campos[0].Clasificacion);
        Assert.False(e.Pantallas[0].Confirmada);
    }

    [Fact]
    public void Candidatos_omiten_duplicados_normalizados()
    {
        var e = Crear(Pantalla("a", 1));
        var n = 0;
        var agregados = e.AgregarCandidatos("a", "c-a", [("CAMPO  1", "", null), ("Placa", "Datos", null), ("placa", "datos", null)], () => $"n{++n}");
        Assert.Equal(1, agregados);
        Assert.Equal(2, e.Pantallas[0].Campos.Count);
    }

    [Fact]
    public void Ubicacion_invalida_se_rechaza()
    {
        Assert.Throws<ErrorDominio>(() => Ubicacion.Crear(95, 0, 10, 5));
        Assert.Throws<ErrorDominio>(() => Ubicacion.Crear(0, 0, 0, 5));
        Assert.Throws<ErrorDominio>(() => Ubicacion.Crear(double.NaN, 0, 1, 1));
    }

    [Fact]
    public void Reemplazar_imagen_quita_campos_y_libera_evidencias()
    {
        var e = Confirmada(Pantalla("a", 2));
        e.Responder("a-f1", RespuestaLlenado.Si);
        e.Responder("a-f2", RespuestaLlenado.Si);
        var evid = Guid.NewGuid();
        e.AdjuntarEvidencia("a-f1", new EvidenciaCampo(evid, "e.png"));
        var nueva = Guid.NewGuid();
        var liberadas = e.EditarCaptura("a", "c-a", "Nueva", ImagenRef.DeEvidencia(nueva));
        Assert.Equal([evid], liberadas);
        Assert.Empty(e.Pantallas[0].Campos);
        Assert.False(e.Pantallas[0].Capturas[0].Revisada);
        Assert.Contains(nueva, e.Evidencias());
    }

    [Fact]
    public void Reiniciar_conserva_inventario_y_borra_respuestas()
    {
        var e = Confirmada(Pantalla("a", 2));
        e.Responder("a-f1", RespuestaLlenado.Si);
        e.Observar("a-f1", "Apareció «Lima»");
        e.Reiniciar();
        Assert.Equal(2, e.Pantallas[0].Campos.Count);
        Assert.All(e.Pantallas[0].Campos, f => Assert.Equal((null, ""), (f.Clasificacion, f.Observacion)));
        Assert.False(e.Pantallas[0].Confirmada);
        Assert.Equal(EvaluacionValoresPredeterminados.PasoInventario, e.Estado.Paso);
    }

    [Fact]
    public void Rehidratar_reproduce_el_mismo_estado()
    {
        var e = Confirmada(Pantalla("a", 2));
        e.Responder("a-f1", RespuestaLlenado.No);
        var r = EvaluacionValoresPredeterminados.Rehidratar(e.Estado);
        Assert.Equal(e.Conteos(), r.Conteos());
        Assert.Equal(e.Permitido(2), r.Permitido(2));
    }

    [Theory]
    [InlineData("[{\"name\":\"Placa\",\"group\":\"Datos\",\"box\":[1,2,3,4]}]", 1)]
    [InlineData("```json\n{\"fields\":[{\"name\":\"Placa\"},{\"name\":\"Marca\",\"box\":null}]}\n```", 2)]
    public void Importar_json_admite_arreglo_objeto_y_bloque(string json, int esperados)
    {
        Assert.Equal(esperados, ProcedimientoValoresPredeterminados.LeerCandidatos(json).Count);
    }

    [Theory]
    [InlineData("no es json", "Revisa el formato JSON.")]
    [InlineData("{\"x\":1}", "Se esperaba una lista JSON de campos.")]
    [InlineData("[{\"group\":\"sin nombre\"}]", "Cada campo requiere un nombre y, si se indica, una ubicación válida.")]
    [InlineData("[{\"name\":\"A\",\"box\":[90,0,20,5]}]", "Cada campo requiere un nombre y, si se indica, una ubicación válida.")]
    public void Importar_json_invalido_da_el_mensaje_del_prototipo(string json, string mensaje)
    {
        var ex = Assert.Throws<ErrorDominio>(() => ProcedimientoValoresPredeterminados.LeerCandidatos(json));
        Assert.Equal(mensaje, ex.Message);
    }
}
