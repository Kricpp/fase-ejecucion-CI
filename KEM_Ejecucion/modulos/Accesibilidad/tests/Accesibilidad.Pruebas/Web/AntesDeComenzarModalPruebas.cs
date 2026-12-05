extern alias web;

using System.Net;
using System.Text;
using Accesibilidad.Aplicacion.Evaluaciones;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using web::Accesibilidad.Web.Components.Compartidos;
using web::Accesibilidad.Web.Components.Pages;
using WebSrv = web::Accesibilidad.Web.Servicios;

namespace Accesibilidad.Pruebas.Web;

/// <summary>
/// Modal "Antes de comenzar" (bUnit). La API se simula con un HttpMessageHandler detrás del cliente tipado real y
/// localStorage con el JSInterop de bUnit (interfazAcc.leer / interfazAcc.guardar). Datos sintéticos.
/// </summary>
public class AntesDeComenzarModalPruebas : BunitContext
{
    private static readonly Guid IdEval = Guid.Parse("7d4f2c1a-0000-4000-8000-000000000001");

    private const string TiempoVisualCognitivaAA = """
        {
          "segundos": 900, "texto": "15 min", "fuente": "Prueba piloto de accesibilidad, noviembre 2026",
          "desglose": [
            { "perfil": "Visual", "segundosTotal": 570, "textoTotal": "9 min 30 seg", "tramos": [
                { "nivel": "A", "segundosIncremental": 330, "segundosAcumulado": 330, "textoIncremental": "5 min 30 seg" },
                { "nivel": "AA", "segundosIncremental": 240, "segundosAcumulado": 570, "textoIncremental": "4 min" } ] },
            { "perfil": "Cognitiva", "segundosTotal": 330, "textoTotal": "5 min 30 seg", "tramos": [
                { "nivel": "A", "segundosIncremental": 180, "segundosAcumulado": 180, "textoIncremental": "3 min" },
                { "nivel": "AA", "segundosIncremental": 150, "segundosAcumulado": 330, "textoIncremental": "2 min 30 seg" } ] }
          ]
        }
        """;

    private const string TiempoVisualAAA = """
        {
          "segundos": 690, "texto": "11 min 30 seg", "fuente": "Prueba piloto de accesibilidad, noviembre 2026",
          "desglose": [
            { "perfil": "Visual", "segundosTotal": 690, "textoTotal": "11 min 30 seg", "tramos": [
                { "nivel": "A", "segundosIncremental": 330, "segundosAcumulado": 330, "textoIncremental": "5 min 30 seg" },
                { "nivel": "AA", "segundosIncremental": 240, "segundosAcumulado": 570, "textoIncremental": "4 min" },
                { "nivel": "AAA", "segundosIncremental": 120, "segundosAcumulado": 690, "textoIncremental": "2 min" } ] }
          ]
        }
        """;

    /// <summary>API falsa: responde por ruta relativa ("evaluaciones/{id}/tiempo-estimado") y registra las llamadas.</summary>
    private sealed class ApiFalsa : HttpMessageHandler
    {
        public readonly Dictionary<string, (HttpStatusCode Codigo, string Json)> Rutas = new();
        public readonly List<string> Llamadas = new();
        public bool Lanzar { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.PathAndQuery.TrimStart('/');
            Llamadas.Add(ruta);
            if (Lanzar) throw new InvalidOperationException("Fallo sintético del cliente.");
            var (codigo, json) = Rutas.TryGetValue(ruta, out var r)
                ? r
                : (HttpStatusCode.NotFound, """{"title":"No encontrado (sintético)","status":404}""");
            var tipo = (int)codigo >= 400 ? "application/problem+json" : "application/json";
            return Task.FromResult(new HttpResponseMessage(codigo) { Content = new StringContent(json, Encoding.UTF8, tipo) });
        }
    }

    private readonly ApiFalsa _api = new();

    public AntesDeComenzarModalPruebas()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cliente = new WebSrv.AccesibilidadClient(new HttpClient(_api) { BaseAddress = new Uri("http://api.sintetica.invalid/") });
        Services.AddSingleton(cliente);
        Services.AddScoped<WebSrv.EstadoEvaluacion>();
    }

    private static string RutaTiempo => $"evaluaciones/{IdEval}/tiempo-estimado";

    private static WebSrv.EvaluacionDto Evaluacion(string[] perfiles, params string[] idiomasRequeridos) => new()
    {
        Id = IdEval,
        Sistema = "Sistema sintético",
        NivelObjetivo = "AA",
        PerfilesEvaluados = perfiles.ToList(),
        Idiomas = idiomasRequeridos.Select(c => new WebSrv.IdiomaDto { Codigo = c, Requerido = true }).ToList(),
    };

    private IRenderedComponent<AntesDeComenzarModal> Modal(
        WebSrv.EvaluacionDto evaluacion, List<bool>? cambios = null, Action? alAceptar = null) =>
        Render<AntesDeComenzarModal>(p => p
            .Add(x => x.EvaluacionId, IdEval)
            .Add(x => x.Evaluacion, evaluacion)
            .Add(x => x.Visible, true)
            .Add(x => x.VisibleChanged, (bool v) => cambios?.Add(v))
            .Add(x => x.OnAceptar, () => alAceptar?.Invoke()));

    private void EsperarLlamadaATiempo(IRenderedComponent<AntesDeComenzarModal> cut) =>
        cut.WaitForAssertion(() => Assert.Contains(RutaTiempo, _api.Llamadas));

    // ---------- Cabecera según las métricas que usa la evaluación ----------

    [Fact]
    public void P28_AntesDeComenzar_renderiza_breadcrumb_UAc1G_cuando_la_evaluacion_usa_solo_UAc1G()
    {
        var cut = Modal(Evaluacion(["Visual"]));

        Assert.Equal("ACCESIBILIDAD · UAc-1-G", cut.Find(".migas-dialogo").TextContent.Trim());
        Assert.Equal("Accesibilidad para usuarios con discapacidades", cut.Find("h2").TextContent.Trim());
        Assert.StartsWith("Evalúa qué proporción de funciones", cut.Find($"#{cut.Find("dialog").GetAttribute("aria-describedby")}").TextContent);
    }

    [Fact]
    public void P29_AntesDeComenzar_renderiza_breadcrumb_EvaluacionWCAG22_cuando_usa_ambas()
    {
        var cut = Modal(Evaluacion(["Visual", "Cognitiva"], "es"));

        Assert.Equal("ACCESIBILIDAD · EVALUACIÓN WCAG 2.2", cut.Find(".migas-dialogo").TextContent.Trim());
        Assert.Equal("Evaluación de accesibilidad WCAG 2.2", cut.Find("h2").TextContent.Trim());
        Assert.StartsWith("Evalúa qué proporción de funciones", cut.Find("h2 + p").TextContent);
    }

    [Fact]
    public void Solo_UAc2S_muestra_idiomas_soportados()
    {
        var cut = Modal(Evaluacion([], "es", "en"));

        Assert.Equal("ACCESIBILIDAD · UAc-2-S", cut.Find(".migas-dialogo").TextContent.Trim());
        Assert.Equal("Idiomas soportados", cut.Find("h2").TextContent.Trim());
        Assert.Equal("Evalúa qué proporción de los idiomas necesarios está soportada.", cut.Find("h2 + p").TextContent.Trim());
    }

    [Fact]
    public void Contenido_fijo_y_atributos_de_accesibilidad()
    {
        var cut = Modal(Evaluacion(["Visual"]));
        var dialogo = cut.Find("dialog");

        Assert.Equal("dialog", dialogo.GetAttribute("role"));
        Assert.Equal("true", dialogo.GetAttribute("aria-modal"));
        Assert.Equal("H2", cut.Find($"#{dialogo.GetAttribute("aria-labelledby")}").TagName);
        Assert.Contains("¿Quién debe realizar la evaluación?", cut.Find(".caja-destacada").TextContent);
        Assert.Contains("Un usuario que conozca el sistema y pueda responder la ficha WCAG 2.2.", cut.Find(".caja-destacada").TextContent);
        Assert.Equal("Antes de comenzar", cut.Find("h3").TextContent.Trim());
        Assert.Equal(3, cut.FindAll("ol.pasos-dialogo > li").Count);
        var aceptar = cut.Find(".dialogo-acciones button");
        Assert.Equal("Aceptar", aceptar.TextContent.Trim());
        Assert.True(aceptar.HasAttribute("autofocus")); // showModal() pone el foco en Aceptar
        Assert.Equal("Cerrar", cut.Find("button.boton-cerrar").GetAttribute("aria-label"));
        JSInterop.VerifyInvoke("interfazAcc.abrirDialogo");
        JSInterop.VerifyInvoke("interfazAcc.atraparTab");
    }

    // ---------- Tarjeta de tiempo estimado ----------

    [Fact]
    public void P30_Con_tiempoEstimado_200_muestra_la_tarjeta_con_texto_correcto()
    {
        _api.Rutas[RutaTiempo] = (HttpStatusCode.OK, TiempoVisualCognitivaAA);

        var cut = Modal(Evaluacion(["Visual", "Cognitiva"]));

        var tarjeta = cut.WaitForElement("[data-tiempo-estimado]");
        Assert.Equal("Tiempo estimado: 15 min", tarjeta.QuerySelector(".tiempo-principal")!.TextContent.Trim());
        Assert.Contains("Según la prueba piloto de accesibilidad, noviembre de 2026.", tarjeta.TextContent);
        Assert.NotNull(tarjeta.QuerySelector("svg")); // ícono de reloj
        // La tarjeta va entre los tres pasos y el botón Aceptar.
        Assert.Equal("dialogo-acciones", tarjeta.NextElementSibling!.ClassName);
        Assert.Equal("OL", tarjeta.PreviousElementSibling!.TagName);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public void P31_Con_tiempoEstimado_500_no_muestra_la_tarjeta_pero_si_el_resto_del_modal(HttpStatusCode codigo)
    {
        _api.Rutas[RutaTiempo] = (codigo, """{"title":"Error sintético","status":500}""");

        var cut = Modal(Evaluacion(["Visual"]));
        EsperarLlamadaATiempo(cut);

        Assert.Empty(cut.FindAll("[data-tiempo-estimado]"));
        Assert.Empty(cut.FindAll(".panel-peligro, [role=alert]")); // no muestra error
        Assert.Equal("ACCESIBILIDAD · UAc-1-G", cut.Find(".migas-dialogo").TextContent.Trim());
        Assert.Equal(3, cut.FindAll("ol.pasos-dialogo > li").Count);
        Assert.Equal("Aceptar", cut.Find(".dialogo-acciones button").TextContent.Trim());
    }

    [Fact]
    public void Excepcion_del_cliente_tampoco_muestra_la_tarjeta()
    {
        _api.Lanzar = true;

        var cut = Modal(Evaluacion(["Visual"]));
        EsperarLlamadaATiempo(cut);

        Assert.Empty(cut.FindAll("[data-tiempo-estimado]"));
        Assert.Equal("Aceptar", cut.Find(".dialogo-acciones button").TextContent.Trim());
    }

    [Fact]
    public void P32_Desglose_abre_y_muestra_incremental_con_mas_en_AA_y_AAA()
    {
        _api.Rutas[RutaTiempo] = (HttpStatusCode.OK, TiempoVisualCognitivaAA);
        var cut = Modal(Evaluacion(["Visual", "Cognitiva"]));
        var detalles = cut.WaitForElement("details.desglose-tiempo");

        Assert.False(detalles.HasAttribute("open")); // colapsado al abrir el modal
        Assert.Equal("Ver desglose por perfil", detalles.QuerySelector("summary")!.TextContent.Trim());
        var perfiles = detalles.QuerySelectorAll(":scope > ul > li");
        Assert.Equal(2, perfiles.Length);
        Assert.StartsWith("Visual: 9 min 30 seg", Normalizar(perfiles[0].TextContent));
        Assert.Equal(["Nivel A: 5 min 30 seg", "Nivel AA: 4 min más"], perfiles[0].QuerySelectorAll("li").Select(x => Normalizar(x.TextContent)));
        Assert.StartsWith("Cognitiva: 5 min 30 seg", Normalizar(perfiles[1].TextContent));
        Assert.Equal(["Nivel A: 3 min", "Nivel AA: 2 min 30 seg más"], perfiles[1].QuerySelectorAll("li").Select(x => Normalizar(x.TextContent)));

        // Con nivel AAA aparece el tercer tramo, también con "más".
        _api.Rutas[RutaTiempo] = (HttpStatusCode.OK, TiempoVisualAAA);
        var cut2 = Modal(Evaluacion(["Visual"]));
        var tramos = cut2.WaitForElements("details.desglose-tiempo li li");
        Assert.Equal(["Nivel A: 5 min 30 seg", "Nivel AA: 4 min más", "Nivel AAA: 2 min más"], tramos.Select(x => Normalizar(x.TextContent)));
    }

    // ---------- Cierre ----------

    [Fact]
    public void P33_Boton_Aceptar_dispara_OnAceptar_y_cierra()
    {
        var orden = new List<string>();
        var cambios = new List<bool>();
        var cut = Render<AntesDeComenzarModal>(p => p
            .Add(x => x.EvaluacionId, IdEval)
            .Add(x => x.Evaluacion, Evaluacion(["Visual"]))
            .Add(x => x.Visible, true)
            .Add(x => x.VisibleChanged, (bool v) => { cambios.Add(v); orden.Add($"VisibleChanged({v})"); })
            .Add(x => x.OnAceptar, () => orden.Add("OnAceptar")));

        cut.Find(".dialogo-acciones button").Click();

        Assert.Equal(["OnAceptar", "VisibleChanged(False)"], orden);
        Assert.Equal([false], cambios);
        Assert.Contains(JSInterop.Invocations, i => i.Identifier == "interfazAcc.cerrarDialogo" && Equals(i.Arguments[1], "aceptar"));
    }

    [Fact]
    public void P34_Cerrar_con_X_cierra_sin_disparar_OnAceptar()
    {
        var aceptado = false;
        var cambios = new List<bool>();
        var cut = Modal(Evaluacion(["Visual"]), cambios, () => aceptado = true);

        cut.Find("button.boton-cerrar").Click();

        Assert.False(aceptado);
        Assert.Equal([false], cambios);
    }

    [Fact]
    public async Task Esc_cierra_como_la_X_sin_disparar_OnAceptar()
    {
        var aceptado = false;
        var cambios = new List<bool>();
        var cut = Modal(Evaluacion(["Visual"]), cambios, () => aceptado = true);

        // Esc cierra el <dialog> nativo; el navegador avisa con el evento close → AlCerrarDialogo("cancelar").
        await cut.InvokeAsync(() => cut.Instance.AlCerrarDialogo("cancelar"));

        Assert.False(aceptado);
        Assert.Equal([false], cambios);
    }

    // ---------- Integración en la matriz de respuestas (localStorage) ----------

    private void ApiDeLaMatriz()
    {
        _api.Rutas[$"evaluaciones/{IdEval}"] = (HttpStatusCode.OK, $$"""
            { "id": "{{IdEval}}", "sistema": "Sistema sintético", "nivelObjetivo": "AA",
              "perfilesEvaluados": ["Visual"], "funciones": [], "idiomas": [], "respuestas": [] }
            """);
        _api.Rutas[$"evaluaciones/{IdEval}/pendientes"] = (HttpStatusCode.OK, """{ "total": 0, "pendientes": [] }""");
        _api.Rutas["catalogo/criterios"] = (HttpStatusCode.OK, "[]");
        _api.Rutas[RutaTiempo] = (HttpStatusCode.OK, TiempoVisualAAA);
    }

    private static string Clave => $"antesDeComenzar_{IdEval}";

    private bool SeGuardoVisto() => JSInterop.Invocations.Any(i =>
        i.Identifier == "interfazAcc.guardar" && Equals(i.Arguments[0], Clave) && Equals(i.Arguments[1], "visto"));

    [Fact]
    public void P35_LocalStorage_guarda_visto_al_aceptar_no_al_cerrar()
    {
        ApiDeLaMatriz();
        JSInterop.Setup<string?>("interfazAcc.leer", Clave).SetResult(null);

        // Cerrar con X: no se guarda nada.
        var pagina = Render<Respuestas>(p => p.Add(x => x.Id, IdEval));
        pagina.WaitForElement("button.boton-cerrar").Click();
        Assert.False(SeGuardoVisto());

        // Aceptar (nueva visita a la página): se guarda "visto".
        var otra = Render<Respuestas>(p => p.Add(x => x.Id, IdEval));
        otra.WaitForElement(".dialogo-acciones button").Click();
        Assert.True(SeGuardoVisto());
    }

    [Fact]
    public void Con_visto_en_localStorage_la_matriz_no_abre_el_modal()
    {
        ApiDeLaMatriz();
        JSInterop.Setup<string?>("interfazAcc.leer", Clave).SetResult("visto");

        var pagina = Render<Respuestas>(p => p.Add(x => x.Id, IdEval));
        pagina.WaitForElement(".migas-dialogo");

        Assert.DoesNotContain(JSInterop.Invocations, i => i.Identifier == "interfazAcc.abrirDialogo");
        Assert.DoesNotContain(RutaTiempo, _api.Llamadas);
    }

    [Fact]
    public void El_modal_muestra_los_textos_de_la_API_sin_recalcular()
    {
        // Textos deliberadamente distintos de lo que daría el estimador: la Web no reinterpreta los segundos.
        _api.Rutas[RutaTiempo] = (HttpStatusCode.OK, """
            { "segundos": 75, "texto": "TEXTO-API", "fuente": "f",
              "desglose": [ { "perfil": "AuditivaHabla", "segundosTotal": 75, "textoTotal": "TOTAL-API",
                "tramos": [ { "nivel": "A", "segundosIncremental": 60, "segundosAcumulado": 60, "textoIncremental": "A-API" },
                            { "nivel": "AA", "segundosIncremental": 15, "segundosAcumulado": 75, "textoIncremental": "15 seg" } ] } ] }
            """);

        var cut = Modal(Evaluacion(["AuditivaHabla"]));
        var tarjeta = cut.WaitForElement("[data-tiempo-estimado]");

        Assert.Equal("Tiempo estimado: TEXTO-API", tarjeta.QuerySelector(".tiempo-principal")!.TextContent.Trim());
        Assert.StartsWith("Auditiva-habla: TOTAL-API", Normalizar(tarjeta.QuerySelector("details li")!.TextContent));
        Assert.Equal(["Nivel A: A-API", "Nivel AA: 15 seg más"], tarjeta.QuerySelectorAll("details li li").Select(x => Normalizar(x.TextContent)));
    }

    private static string Normalizar(string texto) => string.Join(' ', texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
