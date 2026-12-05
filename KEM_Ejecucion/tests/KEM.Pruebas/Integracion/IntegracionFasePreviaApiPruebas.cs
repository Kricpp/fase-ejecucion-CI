using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Puertos;
using KEM.Dominio.Integracion;
using KEM.Dominio.Catalogo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KEM.Pruebas.Integracion;

/// <summary>Incremento 9: la fase previa (Framework) envía la evaluación y consulta los resultados.</summary>
public sealed class IntegracionFasePreviaApiPruebas(FabricaApiIntegracion fabrica) : IClassFixture<FabricaApiIntegracion>
{
    private static readonly JsonSerializerOptions Json = OpcionesJsonKem.Crear();
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Cliente(string? clave = FabricaApiIntegracion.Clave)
    {
        var c = fabrica.CreateClient();
        if (clave is not null) c.DefaultRequestHeaders.Add("X-Kem-Clave", clave);
        return c;
    }

    private static IniciarEvaluacionExternaSolicitud Solicitud(string id, params string[] metricas) =>
        new("Framework", id, "SIGES (sintético)", "Proyecto de prueba", "Evaluadora", metricas);

    private async Task<EvaluacionExternaDto> IniciarAsync(IniciarEvaluacionExternaSolicitud s, HttpStatusCode esperado)
    {
        var r = await Cliente().PostAsJsonAsync("/api/v1/integracion/evaluaciones", s, Json, Ct);
        Assert.Equal(esperado, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<EvaluacionExternaDto>(Json, Ct))!;
    }

    [Fact]
    public async Task Sin_clave_o_con_clave_incorrecta_responde_401()
    {
        var sinClave = await Cliente(null).PostAsJsonAsync("/api/v1/integracion/evaluaciones", Solicitud("p-401", "ULe-1-G"), Json, Ct);
        var malaClave = await Cliente("otra").GetAsync("/api/v1/integracion/evaluaciones/Framework/p-401", Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, sinClave.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, malaClave.StatusCode);
    }

    [Fact]
    public async Task Crea_la_ejecucion_con_origen_fase_previa_y_es_idempotente()
    {
        fabrica.Restablecer();
        var s = Solicitud("p-crear", "ULe-1-G", "UOp-8-S", "UAc-1-G", "UEp-1-G", "UEp-2-S", "UXx-9-Z");

        var (accAntes, peAntes) = (fabrica.Accesibilidad.Creadas, fabrica.Proteccion.Creadas);
        var primera = await IniciarAsync(s, HttpStatusCode.Created);
        var segunda = await IniciarAsync(s, HttpStatusCode.OK);

        Assert.True(primera.Creada);
        Assert.False(segunda.Creada);
        Assert.Equal(primera.EjecucionId, segunda.EjecucionId);
        Assert.Equal($"http://kem-web.prueba/ejecuciones/{primera.EjecucionId}/panel", primera.UrlEvaluacion);
        Assert.Equal(["ULe-1-G", "UOp-8-S"], primera.MetricasKem);
        Assert.Equal(["UXx-9-Z"], primera.MetricasIgnoradas);
        Assert.Collection(primera.Modulos,
            a => { Assert.Equal("Accesibilidad", a.Modulo); Assert.Equal("Vinculado", a.Estado); Assert.Equal($"http://acc.prueba/evaluaciones/acc-{accAntes + 1}", a.Url); },
            p => { Assert.Equal("ProteccionErrores", p.Modulo); Assert.Equal(["UEp-1-G", "UEp-2-S"], p.Metricas); Assert.Equal("Vinculado", p.Estado); });
        // Repetir el pedido no crea otra evaluación en los módulos.
        Assert.Equal(accAntes + 1, fabrica.Accesibilidad.Creadas);
        Assert.Equal(peAntes + 1, fabrica.Proteccion.Creadas);

        var ejecucion = await Cliente().GetFromJsonAsync<EjecucionDto>($"/api/v1/ejecuciones/{primera.EjecucionId}", Json, Ct);
        Assert.Equal("SIGES (sintético)", ejecucion!.Contexto.ProductoSoftware);
        Assert.Equal(KEM.Dominio.Ejecuciones.OrigenContexto.FasePrevia, ejecucion.Contexto.Origen);
    }

    [Fact]
    public async Task Vinculo_visible_para_la_web_y_204_para_ejecuciones_propias()
    {
        fabrica.Restablecer();
        var dto = await IniciarAsync(Solicitud("p-vinculo", "ULe-1-G", "UAc-2-S"), HttpStatusCode.Created);
        var propia = await Cliente(null).PostAsJsonAsync("/api/v1/ejecuciones",
            new CrearEjecucionSolicitud("Producto propio", null, null), Json, Ct);
        var idPropia = (await propia.Content.ReadFromJsonAsync<EjecucionDto>(Json, Ct))!.Id;

        var vinculo = await Cliente(null).GetFromJsonAsync<VinculoEjecucionDto>($"/api/v1/ejecuciones/{dto.EjecucionId}/vinculo", Json, Ct);
        var sinVinculo = await Cliente(null).GetAsync($"/api/v1/ejecuciones/{idPropia}/vinculo", Ct);

        Assert.Equal("Framework", vinculo!.SistemaOrigen);
        Assert.Equal("p-vinculo", vinculo.EvaluacionExternaId);
        Assert.Single(vinculo.Modulos);
        Assert.Equal(HttpStatusCode.NoContent, sinVinculo.StatusCode);
    }

    [Fact]
    public async Task Modulo_caido_queda_pendiente_y_se_reintenta_en_el_siguiente_pedido()
    {
        fabrica.Restablecer();
        fabrica.Proteccion.Caido = true;
        var s = Solicitud("p-reintento", "UEp-3-S");

        var primera = await IniciarAsync(s, HttpStatusCode.Created);
        Assert.Equal("Pendiente", Assert.Single(primera.Modulos).Estado);
        Assert.Contains(primera.Advertencias, a => a.Contains("Protección contra errores", StringComparison.Ordinal));

        fabrica.Proteccion.Caido = false;
        var segunda = await IniciarAsync(s, HttpStatusCode.OK);
        Assert.Equal("Vinculado", Assert.Single(segunda.Modulos).Estado);
        Assert.Empty(segunda.MetricasKem);
    }

    [Fact]
    public async Task Resultados_combinan_kem_y_modulos_sin_contar_pendientes()
    {
        fabrica.Restablecer();
        await IniciarAsync(Solicitud("p-resultados", "ULe-1-G", "UAc-1-G", "UAc-2-S", "UEp-1-G", "UEp-2-S"), HttpStatusCode.Created);
        fabrica.Accesibilidad.Resultado = new ResultadoModuloAccesibilidad(0.75, 1, 2, 0.5, "Promedio de los perfiles evaluados");
        fabrica.Proteccion.Resultado = new ResultadoModuloProteccion(
            [new MedidaModuloProteccion("UEp-1-G", 3, 4, 0.75), new MedidaModuloProteccion("UEp-2-S", 0, 0, null),
             new MedidaModuloProteccion("UEp-3-S", 1, 1, 1)], "Alto");

        var r = await Cliente().GetFromJsonAsync<ResultadosEvaluacionExternaDto>(
            "/api/v1/integracion/evaluaciones/Framework/p-resultados/resultados", Json, Ct);

        Assert.NotNull(r);
        Assert.False(r.Completa); // ULe-1-G sigue pendiente en KEM.
        Assert.Equal(["ULe-1-G", "UEp-1-G", "UEp-2-S", "UAc-1-G", "UAc-2-S"], r.Metricas.Select(m => m.MetricaId));
        var ule = r.Metricas.Single(m => m.MetricaId == "ULe-1-G");
        Assert.Equal(("Kem", "Pendiente"), (ule.Fuente, ule.Estado));
        var uep2 = r.Metricas.Single(m => m.MetricaId == "UEp-2-S");
        Assert.Equal("NoAplicable", uep2.Estado);
        var uac2 = r.Metricas.Single(m => m.MetricaId == "UAc-2-S");
        Assert.Equal((1m, 2m, 0.5m), (uac2.A, uac2.B, uac2.X));

        var uac = r.Subcaracteristicas.Single(s => s.Subcaracteristica == "UAc");
        Assert.Equal((2, 2, 0.625m), (uac.Seleccionadas, uac.Evaluadas, uac.Promedio));
        var uep = r.Subcaracteristicas.Single(s => s.Subcaracteristica == "UEp");
        Assert.Equal((2, 1, 0.75m), (uep.Seleccionadas, uep.Evaluadas, uep.Promedio)); // la no aplicable no cuenta como cero
        var ulearn = r.Subcaracteristicas.Single(s => s.Subcaracteristica == "ULe");
        Assert.Null(ulearn.Promedio);
    }

    [Fact]
    public async Task Accesibilidad_recien_creada_no_marca_UAc_2_S_como_no_aplicable()
    {
        fabrica.Restablecer();
        await IniciarAsync(Solicitud("p-acc-nueva", "UAc-1-G", "UAc-2-S"), HttpStatusCode.Created);
        fabrica.Accesibilidad.Resultado = new ResultadoModuloAccesibilidad(null, 0, 0, null, null);

        var r = await Cliente().GetFromJsonAsync<ResultadosEvaluacionExternaDto>(
            "/api/v1/integracion/evaluaciones/Framework/p-acc-nueva/resultados", Json, Ct);

        Assert.All(r!.Metricas, m => Assert.Equal("Pendiente", m.Estado));
    }

    [Fact]
    public async Task Modulo_sin_respuesta_al_consultar_marca_no_disponible()
    {
        fabrica.Restablecer();
        await IniciarAsync(Solicitud("p-nodisp", "UAc-1-G"), HttpStatusCode.Created);
        fabrica.Accesibilidad.Caido = true;

        var r = await Cliente().GetFromJsonAsync<ResultadosEvaluacionExternaDto>(
            "/api/v1/integracion/evaluaciones/Framework/p-nodisp/resultados", Json, Ct);

        Assert.Equal("NoDisponible", Assert.Single(r!.Metricas).Estado);
        Assert.NotEmpty(r.Advertencias);
    }

    [Fact]
    public async Task Validaciones_de_la_solicitud()
    {
        fabrica.Restablecer();
        var vacia = await Cliente().PostAsJsonAsync("/api/v1/integracion/evaluaciones", Solicitud("p-v1"), Json, Ct);
        var desconocidas = await Cliente().PostAsJsonAsync("/api/v1/integracion/evaluaciones", Solicitud("p-v2", "ABC", "UXx-1-G"), Json, Ct);
        var nivelMalo = await Cliente().PostAsJsonAsync("/api/v1/integracion/evaluaciones",
            Solicitud("p-v3", "UAc-1-G") with { Accesibilidad = new OpcionesAccesibilidadSolicitud("Altisimo", null) }, Json, Ct);
        var inexistente = await Cliente().GetAsync("/api/v1/integracion/evaluaciones/Framework/no-existe/resultados", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, vacia.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, desconocidas.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, nivelMalo.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task Con_creacion_manual_forzada_el_modo_lo_indica_y_la_seleccion_recibida_sigue_bloqueada()
    {
        var modo = await Cliente(null).GetFromJsonAsync<ModoKemDto>("/api/v1/configuracion/modo", Json, Ct);
        var dto = await IniciarAsync(Solicitud("p-manual", "ULe-1-G"), HttpStatusCode.Created);
        var put = await Cliente(null).PutAsJsonAsync($"/api/v1/ejecuciones/{dto.EjecucionId}/seleccion",
            new GuardarSeleccionSolicitud([CodigoSubcaracteristica.Operability], ["UOp-8-S"]), Json, Ct);

        Assert.True(modo!.CreacionManual);
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
    }

    [Fact]
    public void Clasificador_reparte_las_medidas_por_destino()
    {
        Assert.Equal(DestinoMedida.Kem, ClasificadorMedidas.Destino("ULe-1-G", existeEnCatalogoKem: true));
        Assert.Equal(DestinoMedida.ModuloAccesibilidad, ClasificadorMedidas.Destino("UAc-2-S", false));
        Assert.Equal(DestinoMedida.ModuloProteccionErrores, ClasificadorMedidas.Destino("UEp-3-S", false));
        Assert.Equal(DestinoMedida.Desconocido, ClasificadorMedidas.Destino("UAc-9-S", false));
        Assert.Null(ClasificadorMedidas.Prefijo("ABC"));
    }
}

/// <summary>Host de pruebas con clave de integración y módulos falsos (no se llama a las aplicaciones reales).</summary>
public sealed class FabricaApiIntegracion : FabricaApiKem
{
    public const string Clave = "clave-de-prueba-integracion";

    public AccesibilidadFalsa Accesibilidad { get; } = new();
    public ProteccionFalsa Proteccion { get; } = new();

    public void Restablecer()
    {
        Accesibilidad.Caido = false; Accesibilidad.Resultado = null;
        Proteccion.Caido = false; Proteccion.Resultado = null;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Kem:Integracion:Clave", Clave);
        builder.UseSetting("Kem:Integracion:UrlWeb", "http://kem-web.prueba/");
    }

    protected override void RegistrarServiciosDePrueba(IServiceCollection services)
    {
        services.RemoveAll<IModuloAccesibilidad>();
        services.RemoveAll<IModuloProteccionErrores>();
        services.AddSingleton<IModuloAccesibilidad>(Accesibilidad);
        services.AddSingleton<IModuloProteccionErrores>(Proteccion);
    }

    public sealed class AccesibilidadFalsa : IModuloAccesibilidad
    {
        public bool Caido { get; set; }
        public int Creadas { get; private set; }
        public ResultadoModuloAccesibilidad? Resultado { get; set; }
        public bool Configurado => true;

        public Task<string> CrearEvaluacionAsync(string sistema, string nivelObjetivo, IReadOnlyList<string> perfiles, CancellationToken ct)
        {
            if (Caido) throw new ModuloNoDisponible("Accesibilidad", "caído (prueba).");
            return Task.FromResult($"acc-{++Creadas}");
        }

        public Task<ResultadoModuloAccesibilidad?> ObtenerResultadoAsync(string evaluacionId, CancellationToken ct) =>
            Caido ? throw new ModuloNoDisponible("Accesibilidad", "caído (prueba).") : Task.FromResult(Resultado);

        public string? UrlEvaluacion(string evaluacionId) => $"http://acc.prueba/evaluaciones/{evaluacionId}";
    }

    public sealed class ProteccionFalsa : IModuloProteccionErrores
    {
        public bool Caido { get; set; }
        public int Creadas { get; private set; }
        public ResultadoModuloProteccion? Resultado { get; set; }
        public bool Configurado => true;

        public Task<string> CrearEvaluacionAsync(string nombre, string? evaluador, CancellationToken ct)
        {
            if (Caido) throw new ModuloNoDisponible("Protección contra errores", "caído (prueba).");
            return Task.FromResult((++Creadas).ToString());
        }

        public Task<ResultadoModuloProteccion?> ObtenerResultadoAsync(string evaluacionId, CancellationToken ct) =>
            Caido ? throw new ModuloNoDisponible("Protección contra errores", "caído (prueba).") : Task.FromResult(Resultado);

        public string? UrlEvaluacion(string evaluacionId) => $"http://pe.prueba/#/eval/{evaluacionId}";
    }
}

/// <summary>KEM conectado: con clave y sin «Kem:CreacionManual», no se crea ni se selecciona a mano.</summary>
public sealed class FabricaApiConectada : FabricaApiKem
{
    protected override string CreacionManual => "";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Kem:Integracion:Clave", FabricaApiIntegracion.Clave);
        builder.UseSetting("Kem:Integracion:UrlRetornoPredeterminada", "http://framework.prueba/proyectos");
    }

    protected override void RegistrarServiciosDePrueba(IServiceCollection services)
    {
        services.RemoveAll<IModuloAccesibilidad>();
        services.RemoveAll<IModuloProteccionErrores>();
        services.AddSingleton<IModuloAccesibilidad>(new FabricaApiIntegracion.AccesibilidadFalsa());
        services.AddSingleton<IModuloProteccionErrores>(new FabricaApiIntegracion.ProteccionFalsa());
    }
}

/// <summary>Modo conectado: KEM solo ejecuta; proyecto y medidas vienen de la fase previa.</summary>
public sealed class ModoConectadoApiPruebas(FabricaApiConectada fabrica) : IClassFixture<FabricaApiConectada>
{
    private static readonly JsonSerializerOptions Json = OpcionesJsonKem.Crear();
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Cliente(bool conClave = true)
    {
        var c = fabrica.CreateClient();
        if (conClave) c.DefaultRequestHeaders.Add("X-Kem-Clave", FabricaApiIntegracion.Clave);
        return c;
    }

    private async Task<HttpResponseMessage> EnviarAsync(string id, string? urlRetorno, params string[] metricas) =>
        await Cliente().PostAsJsonAsync("/api/v1/integracion/evaluaciones",
            new IniciarEvaluacionExternaSolicitud("Framework", id, "SIGES (sintético)", null, "Evaluadora", metricas, UrlRetorno: urlRetorno), Json, Ct);

    [Fact]
    public async Task Con_clave_el_modo_es_conectado_y_no_se_crean_ejecuciones_a_mano()
    {
        var modo = await Cliente(false).GetFromJsonAsync<ModoKemDto>("/api/v1/configuracion/modo", Json, Ct);
        var crear = await Cliente(false).PostAsJsonAsync("/api/v1/ejecuciones", new CrearEjecucionSolicitud("Manual", null, null), Json, Ct);

        Assert.False(modo!.CreacionManual);
        Assert.Equal("Framework", modo.NombreFasePrevia);
        Assert.Equal("http://framework.prueba/proyectos", modo.UrlRetornoPredeterminada);
        Assert.Equal(HttpStatusCode.Forbidden, crear.StatusCode);
        Assert.Equal("application/problem+json", crear.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task La_seleccion_de_una_evaluacion_recibida_no_se_modifica_en_KEM()
    {
        var dto = (await (await EnviarAsync("c-seleccion", null, "ULe-1-G", "UOp-8-S")).Content.ReadFromJsonAsync<EvaluacionExternaDto>(Json, Ct))!;

        var put = await Cliente(false).PutAsJsonAsync($"/api/v1/ejecuciones/{dto.EjecucionId}/seleccion",
            new GuardarSeleccionSolicitud([CodigoSubcaracteristica.Learnability], ["ULe-1-G"]), Json, Ct);
        var ejecucion = await Cliente(false).GetFromJsonAsync<EjecucionDto>($"/api/v1/ejecuciones/{dto.EjecucionId}", Json, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        Assert.Equal(["ULe-1-G", "UOp-8-S"], ejecucion!.Metricas); // sin cambios
    }

    [Fact]
    public async Task Url_de_retorno_se_guarda_se_conserva_y_se_reemplaza()
    {
        var primera = await EnviarAsync("c-retorno", "https://framework.prueba/proyectos/7", "ULe-1-G");
        var id = (await primera.Content.ReadFromJsonAsync<EvaluacionExternaDto>(Json, Ct))!.EjecucionId;
        var v1 = await Cliente(false).GetFromJsonAsync<VinculoEjecucionDto>($"/api/v1/ejecuciones/{id}/vinculo", Json, Ct);

        await EnviarAsync("c-retorno", null, "ULe-1-G"); // sin URL: conserva la anterior
        var v2 = await Cliente(false).GetFromJsonAsync<VinculoEjecucionDto>($"/api/v1/ejecuciones/{id}/vinculo", Json, Ct);

        await EnviarAsync("c-retorno", "https://framework.prueba/proyectos/7/resultados", "ULe-1-G");
        var v3 = await Cliente(false).GetFromJsonAsync<VinculoEjecucionDto>($"/api/v1/ejecuciones/{id}/vinculo", Json, Ct);

        Assert.Equal("https://framework.prueba/proyectos/7", v1!.UrlRetorno);
        Assert.Equal("https://framework.prueba/proyectos/7", v2!.UrlRetorno);
        Assert.Equal("https://framework.prueba/proyectos/7/resultados", v3!.UrlRetorno);
    }

    [Fact]
    public async Task Sin_url_de_retorno_se_usa_la_predeterminada()
    {
        var dto = (await (await EnviarAsync("c-predeterminada", null, "ULe-1-G")).Content.ReadFromJsonAsync<EvaluacionExternaDto>(Json, Ct))!;
        var v = await Cliente(false).GetFromJsonAsync<VinculoEjecucionDto>($"/api/v1/ejecuciones/{dto.EjecucionId}/vinculo", Json, Ct);

        Assert.Equal("http://framework.prueba/proyectos", v!.UrlRetorno);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://framework.prueba/x")]
    [InlineData("/proyectos/7")]
    [InlineData("https://usuario:clave@framework.prueba/")]
    public async Task Url_de_retorno_invalida_responde_422(string url)
    {
        var r = await EnviarAsync($"c-invalida-{Guid.NewGuid():N}", url, "ULe-1-G");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
    }

    [Fact]
    public async Task Lista_de_evaluaciones_recibidas_para_la_portada()
    {
        await EnviarAsync("c-lista", "https://framework.prueba/p/9", "ULe-1-G", "UOp-8-S", "UAc-1-G", "UEp-1-G");

        var lista = await Cliente(false).GetFromJsonAsync<IReadOnlyList<EvaluacionRecibidaDto>>("/api/v1/ejecuciones/recibidas", Json, Ct);

        var r = Assert.Single(lista!, x => x.EvaluacionExternaId == "c-lista");
        Assert.Equal(("Framework", "SIGES (sintético)", "Evaluadora"), (r.SistemaOrigen, r.ProductoSoftware, r.Evaluador));
        Assert.Equal((2, 0, 2), (r.MetricasSeleccionadas, r.MetricasCompletadas, r.Modulos));
        Assert.Equal("https://framework.prueba/p/9", r.UrlRetorno);
        Assert.Equal(lista!.OrderByDescending(x => x.ActualizadaEn).Select(x => x.EjecucionId), lista!.Select(x => x.EjecucionId));
    }
}

public sealed class UrlRetornoPruebas
{
    [Fact]
    public void Normaliza_y_valida_la_url_de_retorno()
    {
        Assert.Null(VinculoIntegracion.NormalizarUrlRetorno("  "));
        Assert.Equal("https://framework.prueba/p?id=1", VinculoIntegracion.NormalizarUrlRetorno(" https://framework.prueba/p?id=1 "));
        Assert.Throws<KEM.Dominio.ErrorDominio>(() => VinculoIntegracion.NormalizarUrlRetorno("data:text/html,x"));
        Assert.Throws<KEM.Dominio.ErrorDominio>(() => VinculoIntegracion.NormalizarUrlRetorno("https://f.prueba/" + new string('a', 600)));
        Assert.Null(VinculoIntegracion.NormalizarUrlRetornoSegura("no es url"));
    }
}
