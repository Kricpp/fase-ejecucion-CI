using System.Net;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.ValoresPredeterminados;

namespace KEM.Pruebas.Integracion;

/// <summary>ULe-2-S (L_M2) por la API sobre PostgreSQL temporal: flujo, B = 0, aislamiento, recuperación, recursos y ficha.</summary>
public sealed class ValoresPredeterminadosApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string M = "ULe-2-S";
    private const string Ule1 = "ULe-1-G";

    public ValoresPredeterminadosApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica) => EscribirAlcance("[Sintético] Sistema A");

    private void EscribirAlcance(string sistema)
    {
        Fabrica.EscribirImagen(M, "cap-a.png");
        Fabrica.EscribirJson(M, "alcance.json", new
        {
            metrica = M, etiqueta = "Fixture sintético ULe-2-S", ilustrativo = false, sintetico = true, sistema, ejemplo = true,
            pantallas = new object[]
            {
                new
                {
                    id = "a", nombre = "[Sintético] Registrar", tarea = "Registrar", frecuencia = "Alta", criticidad = "Alta",
                    capturas = new[] { new { id = "cap-a", nombre = "Principal", imagen = "cap-a.png" } },
                    campos = new[]
                    {
                        new { id = "a-1", nombre = "Fecha", seccion = "Datos", captura = "cap-a", ubicacion = (double[]?)new double[] { 1, 2, 30, 5 } },
                        new { id = "a-2", nombre = "Sede", seccion = "Datos", captura = "cap-a", ubicacion = (double[]?)null },
                    }
                },
                new
                {
                    id = "fuera", nombre = "[Sintético] Fuera de alcance", tarea = "Consultar", frecuencia = "Baja", criticidad = "Alta",
                    capturas = Array.Empty<object>(), campos = Array.Empty<object>()
                }
            }
        });
        Fabrica.EscribirJson(M, "deteccion-simulada.json", new
        {
            metrica = M,
            capturas = new Dictionary<string, object[]> { ["cap-a"] = [new { nombre = "Fecha", seccion = "Datos" }, new { nombre = "Moneda", seccion = "Datos" }] }
        });
    }

    private Task<Guid> NuevaAsync() =>
        CrearEjecucionAsync([CodigoSubcaracteristica.Learnability], [Ule1, M]);

    private Task<EvaluacionValoresPredeterminadosDto> A(Guid id, AccionValoresPredeterminados a) =>
        AccionAsync<EvaluacionValoresPredeterminadosDto, AccionValoresPredeterminados>(id, M, a);

    private async Task<EvaluacionValoresPredeterminadosDto> ConfirmarInventarioAsync(Guid id)
    {
        await A(id, new VpIndicacionesVistas());
        return await A(id, new VpConfirmarCaptura("a", "cap-a"));
    }

    [Fact]
    public async Task Flujo_completo_deteccion_simulada_verificacion_resultado_y_ficha()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionValoresPredeterminadosDto>(id, M);
        Assert.Equal((0, false, EstadoMetricaEjecucion.Pendiente), (e.Paso, e.IndicacionesVistas, e.Encabezado.Estado));
        Assert.Equal(["a"], e.Pantallas.Select(p => p.Id)); // filtro de alcance del prototipo
        Assert.Equal([true, false, false, false], e.PasosPermitidos);
        Assert.True(e.DeteccionSimulada);
        Assert.Equal("Fixture sintético ULe-2-S", e.Encabezado.Alcance!.Etiqueta);

        // Detección SIMULADA: omite el duplicado «Fecha · Datos» y añade «Moneda».
        e = await A(id, new VpDetectarEtiquetas("a", "cap-a"));
        Assert.StartsWith("Campos sugeridos: 1. Revisa la lista.", e.Mensaje);
        Assert.Contains("simulada", e.Mensaje);
        Assert.Equal(3, e.CamposTotales);
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, await EstadoPanelAsync(id, M));

        e = await ConfirmarInventarioAsync(id);
        Assert.True(e.PasosPermitidos[2]);
        var campos = e.Pantallas[0].Campos;
        await A(id, new VpVerificar(campos[1].Id, RespuestaLlenado.No));
        e = await A(id, new VpVerificar(campos[2].Id, RespuestaLlenado.NoAplica));
        Assert.Equal([true, false, true, false], e.PasosPermitidos);
        Assert.Equal((3, 2, 1), (e.CamposTotales, e.CamposVerificados, e.CamposNoAplican));
        Assert.Null(e.Resultado);

        e = await A(id, new VpNavegar(2, campos[0].Id));
        e = await A(id, new VpVerificar(campos[0].Id, RespuestaLlenado.Si));
        e = await A(id, new VpObservar(campos[0].Id, "Aparece la fecha de hoy"));
        e = await AccionConImagenAsync<EvaluacionValoresPredeterminadosDto, AccionValoresPredeterminados>(id, M, new VpAdjuntarEvidencia(campos[0].Id, null), nombre: "evidencia.png");
        Assert.NotNull(e.Pantallas[0].Campos[0].Evidencia);

        Assert.Equal((1, 2, 0.5m, true, "50 %"), (e.Resultado!.A, e.Resultado.B, e.Resultado.X, e.Resultado.Aplica, e.Resultado.Valor));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, M));

        // Recuperación: un GET nuevo devuelve el mismo estado persistido.
        var leido = await ObtenerAsync<EvaluacionValoresPredeterminadosDto>(id, M);
        Assert.Equal(e.Resultado, leido.Resultado);
        Assert.Equal("Aparece la fecha de hoy", leido.Pantallas[0].Campos[0].Observacion);

        var ficha = await FichaAsync(id, M);
        ficha.EnsureSuccessStatusCode();
        Assert.Equal("KEM_Ficha_Valores_Predeterminados.html", ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var html = await ficha.Content.ReadAsStringAsync(Ct);
        Assert.Contains("Detalle por campo", html);
        Assert.Contains("data:image/png;base64,", html); // evidencia incrustada como en el prototipo

        var img = await Cliente.GetAsync(R(id, M, "/imagenes/Demostracion/cap-a.png"), Ct);
        Assert.Equal(("image/png", "nosniff"), (img.Content.Headers.ContentType?.MediaType, img.Headers.GetValues("X-Content-Type-Options").Single()));
    }

    [Fact]
    public async Task B_cero_marca_no_aplicable_con_justificacion_y_resultado_no_aplica()
    {
        var id = await NuevaAsync();
        var e = await ConfirmarInventarioAsync(id);
        foreach (var c in e.Pantallas[0].Campos) e = await A(id, new VpVerificar(c.Id, RespuestaLlenado.NoAplica));
        Assert.Equal((0, 0, null, false, "No aplica"), (e.Resultado!.A, e.Resultado.B, e.Resultado.X, e.Resultado.Aplica, e.Resultado.Valor));
        Assert.Equal("Ningún campo requiere un valor predeterminado", e.Resultado.Detalle);
        Assert.Equal(EstadoMetricaEjecucion.NoAplicable, await EstadoPanelAsync(id, M));
    }

    [Fact]
    public async Task Validaciones_etapas_bloqueadas_ficha_incompleta_e_imagen_no_valida()
    {
        var id = await NuevaAsync();
        var (estado, detalle) = await AccionFallidaAsync<AccionValoresPredeterminados>(id, M, new VpNavegar(2, null));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "Completa la etapa anterior para continuar."), (estado, detalle));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await FichaAsync(id, M)).StatusCode);
        Assert.Equal("Revisa el formato JSON.", (await AccionFallidaAsync<AccionValoresPredeterminados>(id, M, new VpImportarCampos("a", "cap-a", "{x"))).Detalle);

        var r = await AccionConImagenCrudaAsync<AccionValoresPredeterminados>(id, M, new VpAgregarCaptura("a", null), Encoding.UTF8.GetBytes("<svg onload=alert(1)>"), "x.svg");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        // Nada quedó registrado: la métrica sigue pendiente.
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id, M));
    }

    [Fact]
    public async Task Aislamiento_entre_metricas_y_ejecuciones()
    {
        var id1 = await NuevaAsync();
        var id2 = await NuevaAsync();
        await ConfirmarInventarioAsync(id1);
        await A(id1, new VpVerificar("a-2", RespuestaLlenado.NoAplica));
        var e1 = await A(id1, new VpVerificar("a-1", RespuestaLlenado.Si));

        // ULe-1-G de la misma ejecución y ULe-2-S de otra ejecución no cambian.
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id1, Ule1));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id2, M));
        var e2 = await ObtenerAsync<EvaluacionValoresPredeterminadosDto>(id2, M);
        Assert.All(e2.Pantallas[0].Campos, c => Assert.Null(c.Respuesta));
        Assert.Equal(RespuestaLlenado.Si, e1.Pantallas[0].Campos[0].Respuesta);

        // Una evidencia de otra ejecución no se sirve.
        var conEvid = await A(id1, new VpNavegar(2, "a-1"));
        conEvid = await AccionConImagenAsync<EvaluacionValoresPredeterminadosDto, AccionValoresPredeterminados>(id1, M, new VpAdjuntarEvidencia("a-1", null));
        var clave = conEvid.Pantallas[0].Campos.Single(c => c.Id == "a-1").Evidencia!.Id;
        Assert.Equal(HttpStatusCode.OK, (await Cliente.GetAsync(R(id1, M, $"/imagenes/Evidencia/{clave}"), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Cliente.GetAsync(R(id2, M, $"/imagenes/Evidencia/{clave}"), Ct)).StatusCode);
    }

    [Fact]
    public async Task Reemplazo_del_recurso_requiere_actualizacion_explicita()
    {
        var id = await NuevaAsync();
        var e = await ConfirmarInventarioAsync(id);
        await A(id, new VpVerificar("a-1", RespuestaLlenado.Si));
        try
        {
            EscribirAlcance("[Sintético] Sistema B");
            e = await ObtenerAsync<EvaluacionValoresPredeterminadosDto>(id, M);
            Assert.True(e.Encabezado.Alcance!.ActualizacionDisponible);
            Assert.Equal("[Sintético] Sistema A", e.Sistema); // sin cambios silenciosos
            Assert.Equal(RespuestaLlenado.Si, e.Pantallas[0].Campos[0].Respuesta);

            e = await A(id, new VpCargarAlcance()); // reinicio controlado
            Assert.Equal("[Sintético] Sistema B", e.Sistema);
            Assert.False(e.Encabezado.Alcance!.ActualizacionDisponible);
            Assert.All(e.Pantallas[0].Campos, c => Assert.Null(c.Respuesta));
            Assert.True(e.IndicacionesVistas); // las indicaciones ya vistas no se vuelven a imponer
        }
        finally { EscribirAlcance("[Sintético] Sistema A"); }
    }

    [Fact]
    public async Task Discriminador_tipo_en_cualquier_posicion_y_ausente_da_400()
    {
        var id = await NuevaAsync();
        await ConfirmarInventarioAsync(id);
        var ok = await Cliente.PostAsync(R(id, M, "/acciones"),
            new StringContent("{\"campoId\":\"a-1\",\"respuesta\":\"Si\",\"tipo\":\"verificar\"}", Encoding.UTF8, "application/json"), Ct);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var sinTipo = await Cliente.PostAsync(R(id, M, "/acciones"), new StringContent("{\"campoId\":\"a-1\"}", Encoding.UTF8, "application/json"), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, sinTipo.StatusCode);
        var desconocido = await Cliente.PostAsync(R(id, M, "/acciones"), new StringContent("{\"tipo\":\"borrar-todo\"}", Encoding.UTF8, "application/json"), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, desconocido.StatusCode);
    }

    [Fact]
    public async Task Reiniciar_conserva_inventario_y_vuelve_a_pendiente()
    {
        var id = await NuevaAsync();
        await ConfirmarInventarioAsync(id);
        await A(id, new VpVerificar("a-1", RespuestaLlenado.Si));
        var e = await A(id, new VpReiniciar());
        Assert.Equal(2, e.CamposTotales);
        Assert.Equal(0, e.CamposVerificados);
        Assert.Equal(0, e.Paso);
        // Indicaciones vistas ⇒ hay datos del evaluador: queda En progreso (no se pierde el inicio).
        Assert.NotEqual(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, M));
    }

    [Fact]
    public async Task Alcance_sin_pantallas_evaluables_se_informa_y_no_muestra_un_inventario_vacio_en_silencio()
    {
        try
        {
            Fabrica.EscribirJson(M, "alcance.json", new
            {
                metrica = M, etiqueta = "Fixture sintético", sintetico = true, sistema = "[Sintético]",
                pantallas = new[] { new { id = "m", nombre = "[Sintético] Media", tarea = "T", frecuencia = "Media", criticidad = "Media", capturas = Array.Empty<object>(), campos = Array.Empty<object>() } }
            });
            var id = await CrearEjecucionAsync([KEM.Dominio.Catalogo.CodigoSubcaracteristica.Learnability], [M]);
            var e = await ObtenerAsync<EvaluacionValoresPredeterminadosDto>(id, M);
            Assert.Contains("frecuencia y criticidad altas", e.Mensaje);
            var (estado, detalle) = await AccionFallidaAsync<AccionValoresPredeterminados>(id, M, new VpCargarAlcance());
            Assert.Equal(System.Net.HttpStatusCode.UnprocessableEntity, estado);
            Assert.Contains("No se importó ninguna pantalla", detalle);
        }
        finally { EscribirAlcance("[Sintético] Sistema A"); }
    }
}
