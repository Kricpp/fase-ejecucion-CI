using Accesibilidad.Web.Servicios;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>
/// Verifica el cliente tipado y los DTOs del frontend contra la API real (en memoria).
/// Reproduce los criterios de aceptación de la Web: evaluación sintética, F-01, perfil Visual, nivel A.
/// </summary>
public class ClienteWebPruebas : IClassFixture<FabricaApi>
{
    private readonly AccesibilidadClient _api;

    public ClienteWebPruebas(FabricaApi fabrica) => _api = new AccesibilidadClient(fabrica.CreateClient());

    [Fact]
    public async Task Aceptacion_F01_Visual_nivel_A()
    {
        var ev = await _api.CrearEvaluacionAsync(new CrearEvaluacionSolicitud
        {
            Sistema = "Sistema sintético",
            NivelObjetivo = "Medio",
            PerfilesEvaluados = new() { "Visual" },
        });
        Assert.True(ev.Exito, ev.Problema?.Title);
        var id = ev.Valor!.Id;
        Assert.Equal("A", ev.Valor.NivelObjetivo);

        var f = await _api.AgregarFuncionAsync(id, new AgregarFuncionSolicitud { Id = "F-01", Nombre = "Función sintética" });
        Assert.Equal("Agregada", f.Valor!.Estado);
        Assert.Equal("Manual", f.Valor.Origen);

        // Sin confirmar no genera pares: solo las confirmadas entran en la matriz y en el cálculo.
        Assert.Equal(0, (await _api.ObtenerPendientesAsync(id)).Valor!.Total);
        Assert.Equal("Confirmada", (await _api.ConfirmarFuncionAsync(id, "F-01")).Valor!.Estado);

        // Antes de responder: /resultados devuelve 422 con la lista de pendientes, no un error fatal.
        var antes = await _api.ObtenerResultadosAsync(id);
        Assert.True(antes.TienePendientes);
        Assert.Equal(24, antes.Problema!.Total);
        Assert.Equal(24, antes.Problema.Pendientes!.Count);
        Assert.All(antes.Problema.Pendientes, p => Assert.Equal("F-01", p.FuncionId));

        // La matriz se arma con los pendientes de la API: 24 pares para F-01.
        var pendientes = await _api.ObtenerPendientesAsync(id);
        Assert.Equal(24, pendientes.Valor!.Total);
        var lote = new LoteRespuestasSolicitud
        {
            Respuestas = pendientes.Valor.Pendientes.Select(p => new RespuestaSolicitud
            {
                FuncionId = p.FuncionId,
                CriterioId = p.CriterioId,
                Valor = p.CriterioId == "2.1.1" ? "NoCumple" : "Cumple",
                Observacion = p.CriterioId == "2.1.1" ? "Observación sintética" : null,
            }).ToList(),
        };
        var guardado = await _api.RegistrarRespuestasAsync(id, lote);
        Assert.Equal((24, 0), (guardado.Valor!.Registradas, guardado.Valor.Actualizadas));

        var idiomas = await _api.ActualizarIdiomasAsync(id, new LoteIdiomasSolicitud
        {
            Idiomas = new()
            {
                new IdiomaSolicitud { Codigo = "es", Requerido = true, Implementado = true },
                new IdiomaSolicitud { Codigo = "en", Requerido = true, Implementado = false },
            },
        });
        Assert.True(idiomas.Exito);

        // Con 2.1.1 NoCumple: x21 = 0, Básico, X22 = 0,5, índice 25 %.
        var r1 = (await _api.ObtenerResultadosAsync(id)).Valor!;
        var visual = Assert.Single(r1.Perfiles);
        Assert.Equal("Visual", visual.Perfil);
        Assert.Equal(0.0, visual.X21);
        Assert.Equal("Básico", visual.RangoEtiqueta);
        Assert.Equal(0.5, r1.Idiomas.X22);
        Assert.Equal(25.0, r1.IndiceGeneralPorcentaje);
        Assert.Equal("2.1.1", Assert.Single(visual.Incumplimientos).CriterioId);
        Assert.Equal("Observación sintética", visual.Incumplimientos[0].Observacion);
        Assert.Equal(new[] { "A" }, visual.Niveles.Select(n => n.Nivel));
        Assert.Equal("NoCumple", visual.Niveles[0].Estado);
        Assert.Null(visual.Umbral);
        Assert.Null(visual.AlcanzaUmbral);
        Assert.Equal("Umbral pendiente de definir", Formato.Umbral(visual.Umbral, visual.AlcanzaUmbral));
        Assert.Equal(24, visual.Funciones.Single().CriteriosContados);
        Assert.False(visual.Funciones.Single().Usable);

        // Cambiar 2.1.1 a Cumple: x21 = 1, índice 75 %, Medio (máximo para nivel A).
        var cambio = await _api.RegistrarRespuestasAsync(id, new LoteRespuestasSolicitud
        {
            Respuestas = new() { new RespuestaSolicitud { FuncionId = "F-01", CriterioId = "2.1.1", Valor = "Cumple" } },
        });
        Assert.Equal((0, 1), (cambio.Valor!.Registradas, cambio.Valor.Actualizadas));

        var r2 = (await _api.ObtenerResultadosAsync(id)).Valor!;
        Assert.Equal(1.0, r2.Perfiles[0].X21);
        Assert.Equal("Medio", r2.Perfiles[0].RangoEtiqueta);
        Assert.Equal(75.0, r2.IndiceGeneralPorcentaje);
        Assert.Equal("75 %", Formato.Porcentaje(r2.IndiceGeneralPorcentaje));
        Assert.Equal("0,5", Formato.Numero(r2.Idiomas.X22));

        // Reporte: contadores de funciones y pendientes abiertos del modelo.
        var rep = (await _api.ObtenerReporteAsync(id)).Valor!;
        Assert.Equal(1, rep.Evaluacion.FuncionesEvaluadas);
        Assert.Equal(0, rep.Evaluacion.FuncionesDescartadas);
        Assert.Contains(rep.PendientesAbiertos, p => p.Codigo == "P1");
        Assert.Equal("Medio", rep.Perfiles[0].RangoEtiqueta);
        Assert.NotNull(_api.UrlReporteCsv(id));
    }

    [Fact]
    public async Task Descartar_envia_accion_descartar_y_la_funcion_queda_Descartada()
    {
        var id = (await _api.CrearEvaluacionAsync(new CrearEvaluacionSolicitud
        {
            Sistema = "Sistema sintético", NivelObjetivo = "Medio", PerfilesEvaluados = new() { "Visual" },
        })).Valor!.Id;
        await _api.AgregarFuncionAsync(id, new AgregarFuncionSolicitud { Id = "F-01", Nombre = "Función sintética" });

        var r = await _api.DescartarFuncionAsync(id, "F-01");

        Assert.Equal("Descartada", r.Valor!.Estado);
        var ev = (await _api.ObtenerEvaluacionAsync(id)).Valor!;
        Assert.Equal("Descartada", ev.Funciones.Single().Estado);
    }

    [Fact]
    public async Task Listar_evaluaciones_devuelve_el_resumen_para_las_tarjetas()
    {
        var id = (await _api.CrearEvaluacionAsync(new CrearEvaluacionSolicitud
        {
            Sistema = "Sistema sintético de lista",
            NivelObjetivo = "Alto", PerfilesEvaluados = new() { "Fisica", "Cognitiva" },
        })).Valor!.Id;

        var r = await _api.ListarEvaluacionesAsync();

        var fila = Assert.Single(r.Valor!, e => e.Id == id);
        Assert.Equal("Sistema sintético de lista", fila.Sistema);
        Assert.Equal("Anónimo", fila.Evaluador);
        Assert.Equal("AA", fila.NivelObjetivo);
        Assert.Equal(new[] { "Fisica", "Cognitiva" }, fila.PerfilesEvaluados);
        Assert.Equal(new[] { "Física", "Cognitiva" }, fila.PerfilesEvaluados.Select(Formato.Perfil));
    }

    [Fact]
    public async Task Confirmar_envia_accion_confirmar_y_la_funcion_queda_Confirmada()
    {
        var id = (await _api.CrearEvaluacionAsync(new CrearEvaluacionSolicitud
        {
            Sistema = "Sistema sintético", NivelObjetivo = "Medio", PerfilesEvaluados = new() { "Visual" },
        })).Valor!.Id;
        await _api.AgregarFuncionAsync(id, new AgregarFuncionSolicitud { Id = "F-01", Nombre = "Función sintética" });

        var r = await _api.ConfirmarFuncionAsync(id, "F-01");

        Assert.Equal("Confirmada", r.Valor!.Estado);
    }

    [Fact]
    public async Task Errores_de_validacion_llegan_como_ProblemDetails_con_errores_por_campo()
    {
        var r = await _api.CrearEvaluacionAsync(new CrearEvaluacionSolicitud { Sistema = "" });

        Assert.False(r.Exito);
        Assert.False(r.TienePendientes);
        Assert.Equal(400, r.CodigoEstado);
        Assert.Equal(400, r.Problema!.Status);
        Assert.False(string.IsNullOrWhiteSpace(r.Problema.Title));
        Assert.Contains("nivelObjetivo", r.Problema.Errors!.Keys);
    }

    [Fact]
    public async Task Catalogo_filtrado_trae_nombreEs_pregunta_y_comoVerificar()
    {
        var r = await _api.ListarCriteriosAsync("A", "Visual");
        Assert.Equal(24, r.Valor!.Count);
        Assert.All(r.Valor, c =>
        {
            Assert.False(string.IsNullOrWhiteSpace(c.NombreEs));
            Assert.False(string.IsNullOrWhiteSpace(c.Pregunta));
            Assert.NotNull(c.ComoVerificar);
        });
    }

    [Fact]
    public async Task Sin_conexion_devuelve_un_problema_legible()
    {
        var cliente = new AccesibilidadClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:9/") });
        var r = await cliente.ObtenerEvaluacionAsync(Guid.NewGuid());
        Assert.False(r.Exito);
        Assert.Equal("No se pudo conectar con la API.", r.Problema!.Title);
    }

    [Theory]
    [InlineData("Basico", "Básico", "Básico")]
    [InlineData("MuyAlto", "Muy alto", "Muy alto")]
    [InlineData("SinDatos", "Sin datos", "Sin datos")]
    [InlineData("SinDatos", null, "Sin datos")]
    [InlineData("Medio", null, "Sin datos")]
    [InlineData("Alto", "SinDatos", "Sin datos")]
    public void Rango_muestra_la_etiqueta_tal_cual_o_Sin_datos(string rango, string? etiqueta, string esperado) =>
        Assert.Equal(esperado, Formato.Rango(rango, etiqueta));
}
