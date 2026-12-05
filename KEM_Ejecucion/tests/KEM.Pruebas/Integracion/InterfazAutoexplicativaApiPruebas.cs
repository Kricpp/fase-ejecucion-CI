using System.Net;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.InterfazAutoexplicativa;

namespace KEM.Pruebas.Integracion;

/// <summary>ULe-4-S (L_M4) por la API sobre PostgreSQL temporal: flujo, ficha, aislamiento, recursos y errores.</summary>
public sealed class InterfazAutoexplicativaApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string M = "ULe-4-S";
    private const string Ule1 = "ULe-1-G";

    public InterfazAutoexplicativaApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica) => EscribirAlcance("[Sintético] Sistema A");

    private void EscribirAlcance(string sistema)
    {
        Fabrica.EscribirImagen(M, "t1.png");
        Fabrica.EscribirJson(M, "alcance.json", new
        {
            metrica = M, etiqueta = "Fixture sintético ULe-4-S", ilustrativo = false, sintetico = true, sistema, fuente = "Fixture",
            sistemaUrl = "https://sistema.example.test/", soporteUrl = "https://soporte.example.test/",
            modulos = new[] { new { id = "m", nombre = "[Sintético] Módulo" } },
            tareas = new object[]
            {
                new { id = "t1", modulo = "m", nombre = "[Sintético] Tarea 1", criticidad = "Alta", frecuencia = "Alta", priorizada = true,
                      pasos = new[] { "Paso 1", "Paso 2", "Paso 3" }, dato = "Dato sintético", captura = "t1.png",
                      ayuda = "https://soporte.example.test/t1" },
                new { id = "t2", modulo = "m", nombre = "[Sintético] Tarea 2", criticidad = "Media", frecuencia = "Baja", priorizada = true,
                      pasos = new[] { "Paso único" }, dato = (string?)null, captura = (string?)null, ayuda = "javascript:alert(1)" },
                new { id = "t3", modulo = "m", nombre = "[Sintético] No priorizada", criticidad = "Baja", frecuencia = "Baja", priorizada = false,
                      pasos = new[] { "Paso" }, dato = (string?)null, captura = (string?)null },
            }
        });
    }

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync([CodigoSubcaracteristica.Learnability], [Ule1, M]);

    private Task<EvaluacionInterfazAutoexplicativaDto> A(Guid id, AccionInterfazAutoexplicativa a) =>
        AccionAsync<EvaluacionInterfazAutoexplicativaDto, AccionInterfazAutoexplicativa>(id, M, a);

    [Fact]
    public async Task Flujo_completo_ayuda_resultado_recuperacion_y_ficha()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionInterfazAutoexplicativaDto>(id, M);
        Assert.Equal((0, false, EstadoMetricaEjecucion.Pendiente), (e.Paso, e.IndicacionesVistas, e.Encabezado.Estado));
        Assert.Equal(["t1", "t2"], e.Seleccionadas);
        Assert.Equal((4, 4), (e.PasosTotales, e.Pendientes));
        Assert.Equal([true, true, false], e.PasosPermitidos);
        // Enlaces de ayuda y del sistema del alcance (solo http/https; otros esquemas se descartan).
        Assert.Equal(("https://sistema.example.test/", "https://soporte.example.test/"), (e.SistemaUrl, e.SoporteUrl));
        Assert.Equal("https://soporte.example.test/t1", e.Tareas[0].Ayuda);
        Assert.Null(e.Tareas[1].Ayuda);

        await A(id, new IaIndicacionesVistas());
        e = await A(id, new IaDatos("P-01", "Evaluador sintético", "2026-12-04"));
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, await EstadoPanelAsync(id, M));
        e = await A(id, new IaNavegar(1, 0));
        Assert.Equal(1, e.Paso);

        e = await A(id, new IaSolicitarAyuda("t1"));
        Assert.Equal(0, e.AyudaRevelada);
        Assert.True(e.Registros[0].AyudaConsultada[0]);
        Assert.Null(e.Registros[0].Resultados[0]); // se registra el uso; el paso aún no está observado
        await A(id, new IaResponder("t1", 0, ResultadoPaso.ConAyuda));
        await A(id, new IaResponder("t1", 1, ResultadoPaso.SinAyuda));
        await A(id, new IaResponder("t1", 2, ResultadoPaso.NoCompletado));
        e = await A(id, new IaObservar("t1", "Dudó en el paso 1"));
        Assert.Null(e.Resultado);
        e = await A(id, new IaSolicitarAyuda("t1"));
        Assert.Equal("El evaluador revisará contigo el punto donde necesitas ayuda.", e.Mensaje);
        e = await A(id, new IaResponder("t2", 0, ResultadoPaso.SinAyuda));

        Assert.Equal((2, 1, 1, 0, 4), (e.SinAyuda, e.ConAyuda, e.NoCompletados, e.Pendientes, e.PasosTotales));
        Assert.Equal((2, 4, 0.5m, true, "0.50", "2 / 4"),
            (e.Resultado!.A, e.Resultado.B, e.Resultado.X, e.Resultado.Aplica, e.Resultado.Valor, e.Resultado.Detalle));
        e = await A(id, new IaNavegar(2, null));
        Assert.Equal(2, e.Paso);
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, M));

        var leido = await ObtenerAsync<EvaluacionInterfazAutoexplicativaDto>(id, M);
        Assert.Equal(e.Resultado, leido.Resultado);
        Assert.Equal("Dudó en el paso 1", leido.Registros[0].Observacion);

        var ficha = await FichaAsync(id, M);
        ficha.EnsureSuccessStatusCode();
        Assert.Equal("KEM_Interfaz_Autoexplicativa_Ficha.html",
            ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var html = await ficha.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Interfaz autoexplicativa", html);
        Assert.Contains(System.Net.WebUtility.HtmlEncode("Dudó en el paso 1"), html);
        Assert.Contains("P-01", html);

        var img = await Cliente.GetAsync(R(id, M, "/imagenes/Demostracion/t1.png"), Ct);
        Assert.Equal("image/png", img.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Validaciones_errores_y_ficha_incompleta()
    {
        var id = await NuevaAsync();
        Assert.Equal((HttpStatusCode.UnprocessableEntity, EvaluacionInterfazAutoexplicativa.MensajeCalculo),
            await AccionFallidaAsync<AccionInterfazAutoexplicativa>(id, M, new IaNavegar(2, null)));
        await A(id, new IaPrimeraExperiencia(false));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, EvaluacionInterfazAutoexplicativa.MensajeInicio),
            await AccionFallidaAsync<AccionInterfazAutoexplicativa>(id, M, new IaNavegar(1, 0)));
        await A(id, new IaMostrarAyuda("t2", 0));
        Assert.Equal(EvaluacionInterfazAutoexplicativa.MensajeAyudaConsultada,
            (await AccionFallidaAsync<AccionInterfazAutoexplicativa>(id, M, new IaResponder("t2", 0, ResultadoPaso.SinAyuda))).Detalle);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await FichaAsync(id, M)).StatusCode);
        // Esta métrica no admite capturas del evaluador.
        var r = await AccionConImagenCrudaAsync<AccionInterfazAutoexplicativa>(id, M, new IaObservar("t1", "x"), FabricaApiKemProcedimientos.Png, "x.png");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        var sinTipo = await Cliente.PostAsync(R(id, M, "/acciones"),
            new StringContent("{\"tareaId\":\"t1\"}", System.Text.Encoding.UTF8, "application/json"), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, sinTipo.StatusCode);
    }

    [Fact]
    public async Task Aislamiento_entre_metricas_y_ejecuciones()
    {
        var id1 = await NuevaAsync();
        var id2 = await NuevaAsync();
        await A(id1, new IaResponder("t2", 0, ResultadoPaso.SinAyuda));
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, await EstadoPanelAsync(id1, M));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id1, Ule1));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id2, M));
        var e2 = await ObtenerAsync<EvaluacionInterfazAutoexplicativaDto>(id2, M);
        Assert.All(e2.Registros, r => Assert.All(r.Resultados, x => Assert.Null(x)));
    }

    [Fact]
    public async Task Reemplazo_del_recurso_y_nueva_evaluacion()
    {
        var id = await NuevaAsync();
        await A(id, new IaIndicacionesVistas());
        await A(id, new IaResponder("t2", 0, ResultadoPaso.SinAyuda));
        try
        {
            EscribirAlcance("[Sintético] Sistema B");
            var e = await ObtenerAsync<EvaluacionInterfazAutoexplicativaDto>(id, M);
            Assert.True(e.Encabezado.Alcance!.ActualizacionDisponible);
            Assert.Equal("[Sintético] Sistema A", e.Sistema);
            e = await A(id, new IaCargarAlcance());
            Assert.Equal("[Sintético] Sistema B", e.Sistema);
            Assert.True(e.IndicacionesVistas);
            Assert.Equal(4, e.Pendientes);
        }
        finally { EscribirAlcance("[Sintético] Sistema A"); }

        await A(id, new IaSeleccionar("t1", false));
        var n = await A(id, new IaNuevaEvaluacion());
        Assert.Equal(["t1", "t2", "t3"], n.Seleccionadas); // «Nueva evaluación» selecciona todas (confirm-reset del prototipo)
        Assert.Equal(0, n.Paso);
    }
}
