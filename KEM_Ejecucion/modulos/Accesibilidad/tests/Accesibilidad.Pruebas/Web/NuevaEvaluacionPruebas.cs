extern alias web;

using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using web::Accesibilidad.Web.Components.Pages;
using WebSrv = web::Accesibilidad.Web.Servicios;

namespace Accesibilidad.Pruebas.Web;

/// <summary>Formulario "Crear evaluación" (bUnit). La API se simula detrás del cliente tipado real. Datos sintéticos.</summary>
public class NuevaEvaluacionPruebas : BunitContext
{
    /// <summary>Conteo sintético (no son los números reales del catálogo): muestra que la Web solo repite lo que dice la API.</summary>
    private const string ConteoSintetico = """
        [
          { "objetivo": "MuyAlto", "nivelWcag": "AAA", "perfiles": [ { "perfil": "Visual", "criterios": 60 }, { "perfil": "Fisica", "criterios": 40 }, { "perfil": "AuditivaHabla", "criterios": 15 }, { "perfil": "Cognitiva", "criterios": 30 } ] },
          { "objetivo": "Alto", "nivelWcag": "AA", "perfiles": [ { "perfil": "Visual", "criterios": 45 }, { "perfil": "Fisica", "criterios": 30 }, { "perfil": "AuditivaHabla", "criterios": 10 }, { "perfil": "Cognitiva", "criterios": 20 } ] },
          { "objetivo": "Medio", "nivelWcag": "A", "perfiles": [ { "perfil": "Visual", "criterios": 31 }, { "perfil": "Fisica", "criterios": 20 }, { "perfil": "AuditivaHabla", "criterios": 8 }, { "perfil": "Cognitiva", "criterios": 12 } ] },
          { "objetivo": "Basico", "nivelWcag": "A", "perfiles": [ { "perfil": "Visual", "criterios": 31 }, { "perfil": "Fisica", "criterios": 20 }, { "perfil": "AuditivaHabla", "criterios": 8 }, { "perfil": "Cognitiva", "criterios": 12 } ] }
        ]
        """;

    /// <summary>Responde el catálogo y la creación; guarda el cuerpo del POST /evaluaciones.</summary>
    private sealed class ApiFalsa : HttpMessageHandler
    {
        public string? CuerpoCreacion { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.PathAndQuery.TrimStart('/');
            if (request.Method == HttpMethod.Post && ruta == "evaluaciones")
            {
                CuerpoCreacion = await request.Content!.ReadAsStringAsync(ct);
                return Json(HttpStatusCode.Created, """{ "id": "7d4f2c1a-0000-4000-8000-000000000002", "sistema": "S" }""");
            }
            return ruta == "catalogo/criterios-por-perfil"
                ? Json(HttpStatusCode.OK, ConteoSintetico)
                : Json(HttpStatusCode.NotFound, """{"title":"No encontrado (sintético)","status":404}""");
        }

        private static HttpResponseMessage Json(HttpStatusCode codigo, string json) =>
            new(codigo) { Content = new StringContent(json, Encoding.UTF8, (int)codigo >= 400 ? "application/problem+json" : "application/json") };
    }

    private readonly ApiFalsa _api = new();

    public NuevaEvaluacionPruebas()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cliente = new WebSrv.AccesibilidadClient(new HttpClient(_api) { BaseAddress = new Uri("http://api.sintetica.invalid/") });
        Services.AddSingleton(cliente);
        Services.AddScoped<WebSrv.EstadoEvaluacion>();
    }

    private IRenderedComponent<NuevaEvaluacion> Formulario()
    {
        var f = Render<NuevaEvaluacion>();
        f.WaitForElement("#perfil-Visual");
        return f;
    }

    [Fact]
    public void Selector_muestra_las_cuatro_opciones_en_orden_con_sus_valores()
    {
        var opciones = Formulario().FindAll("#nivel option").Where(o => o.GetAttribute("value") != "").ToList();

        Assert.Equal(["Muy alto", "Alto", "Medio", "Básico"], opciones.Select(o => o.TextContent.Trim()));
        Assert.Equal(["MuyAlto", "Alto", "Medio", "Basico"], opciones.Select(o => o.GetAttribute("value")));
    }

    [Fact]
    public void Ayuda_del_selector_explica_que_evalua_cada_opcion()
    {
        var ayuda = Formulario().Find("#ayuda-nivel").TextContent;

        Assert.Contains("Muy alto evalúa A, AA y AAA. Alto evalúa A y AA. Medio y Básico evalúan A.", ayuda);
        Assert.Contains("Elige Básico", ayuda);
    }

    [Fact]
    public void Usuario_y_contrasena_no_se_renderizan_si_la_URL_esta_vacia()
    {
        var f = Formulario();

        Assert.Empty(f.FindAll("#usuario-ambiente"));
        Assert.Empty(f.FindAll("#contrasena-ambiente"));
        Assert.Empty(f.FindAll("#aviso-credenciales"));
    }

    [Fact]
    public void Al_tipear_la_URL_aparecen_usuario_contrasena_y_el_aviso()
    {
        var f = Formulario();

        f.Find("#url").Input("https://sintetico.invalid");

        Assert.Single(f.FindAll("#usuario-ambiente"));
        Assert.Equal("password", f.Find("#contrasena-ambiente").GetAttribute("type"));
        Assert.Contains("Las credenciales se guardan cifradas", f.Find("#aviso-credenciales").TextContent);

        f.Find("#url").Input("");
        Assert.Empty(f.FindAll("#contrasena-ambiente"));
    }

    [Fact]
    public void Boton_Mostrar_Ocultar_cambia_el_tipo_del_input()
    {
        var f = Formulario();
        f.Find("#url").Input("https://sintetico.invalid");
        var boton = f.Find("[data-alternar-contrasena]");
        Assert.StartsWith("Mostrar", boton.TextContent.Trim());
        Assert.Equal("false", boton.GetAttribute("aria-pressed"));

        boton.Click();
        Assert.Equal("text", f.Find("#contrasena-ambiente").GetAttribute("type"));
        Assert.StartsWith("Ocultar", f.Find("[data-alternar-contrasena]").TextContent.Trim());
        Assert.Equal("true", f.Find("[data-alternar-contrasena]").GetAttribute("aria-pressed"));

        f.Find("[data-alternar-contrasena]").Click();
        Assert.Equal("password", f.Find("#contrasena-ambiente").GetAttribute("type"));
    }

    [Fact]
    public void Fecha_evaluador_y_documento_de_origen_no_estan_en_el_DOM()
    {
        var f = Formulario();
        f.Find("#url").Input("https://sintetico.invalid");

        Assert.Empty(f.FindAll("#fecha, #evaluador, #documento, input[type=date]"));
        Assert.DoesNotContain("Evaluador", f.Markup);
        Assert.DoesNotContain("Documento de origen", f.Markup);
        Assert.DoesNotContain("Fecha de evaluación", f.Markup);
    }

    [Fact]
    public void Enviar_manda_la_etiqueta_Basico_y_las_credenciales_solo_con_URL()
    {
        var f = Formulario();
        f.Find("#sistema").Change("Sistema sintético");
        f.Find("#url").Input("https://sintetico.invalid");
        f.Find("#usuario-ambiente").Change("usuario.sintetico");
        f.Find("#contrasena-ambiente").Change("Clave-Sintetica");
        f.Find("#nivel").Change("Basico");
        f.Find("#perfil-Visual").Change(true);

        f.Find("form").Submit();
        f.WaitForAssertion(() => Assert.NotNull(_api.CuerpoCreacion));

        var cuerpo = JsonNode.Parse(_api.CuerpoCreacion!)!.AsObject();
        Assert.Equal("Basico", cuerpo["nivelObjetivo"]!.GetValue<string>());
        Assert.Equal("usuario.sintetico", cuerpo["usuarioAmbientePrueba"]!.GetValue<string>());
        Assert.Equal("Clave-Sintetica", cuerpo["contrasenaAmbientePrueba"]!.GetValue<string>());
        Assert.False(cuerpo.ContainsKey("fecha"));
        Assert.False(cuerpo.ContainsKey("evaluador"));
        Assert.False(cuerpo.ContainsKey("documentoOrigen"));
    }

    [Fact]
    public void Si_se_vacia_la_URL_no_se_envian_las_credenciales_escritas()
    {
        var f = Formulario();
        f.Find("#sistema").Change("Sistema sintético");
        f.Find("#url").Input("https://sintetico.invalid");
        f.Find("#contrasena-ambiente").Change("Clave-Sintetica");
        f.Find("#url").Input("");
        f.Find("#nivel").Change("Medio");
        f.Find("#perfil-Visual").Change(true);

        f.Find("form").Submit();
        f.WaitForAssertion(() => Assert.NotNull(_api.CuerpoCreacion));

        Assert.DoesNotContain("Clave-Sintetica", _api.CuerpoCreacion);
    }

    // ---------- Perfiles evaluados ----------

    [Fact]
    public void Panel_de_introduccion_antes_de_los_perfiles()
    {
        var f = Formulario();

        var intro = f.Find("#intro-perfiles");
        Assert.StartsWith("Esta evaluación mide la usabilidad desde la accesibilidad", intro.TextContent);
        Assert.EndsWith("Si no lo sabes, selecciona los cuatro.", intro.TextContent.Trim());
        // El panel va antes de la primera tarjeta.
        Assert.True(f.Markup.IndexOf("intro-perfiles", StringComparison.Ordinal) < f.Markup.IndexOf("data-perfil=", StringComparison.Ordinal));
    }

    [Fact]
    public void Cuatro_tarjetas_en_orden_con_casilla_y_los_tres_textos()
    {
        var tarjetas = Formulario().FindAll(".tarjeta-perfil");

        Assert.Equal(["Visual", "Física", "Auditiva-habla", "Cognitiva"],
            tarjetas.Select(t => t.QuerySelector("label")!.TextContent.Trim()));
        Assert.All(tarjetas, t =>
        {
            Assert.Equal("checkbox", t.QuerySelector("input")!.GetAttribute("type"));
            Assert.Equal(["Qué es", "Barreras que revisa", "Cuándo elegirlo"], t.QuerySelectorAll("dt").Select(d => d.TextContent));
        });
        Assert.Contains("lector de pantalla", tarjetas[0].TextContent);
        Assert.Contains("pulsadores", tarjetas[1].TextContent);
        Assert.Contains("Subtítulos", tarjetas[2].TextContent);
        Assert.Contains("TDAH", tarjetas[3].TextContent);
        Assert.Equal("cnt-Visual desc-Visual", tarjetas[0].QuerySelector("input")!.GetAttribute("aria-describedby"));
    }

    [Fact]
    public void El_numero_de_criterios_sale_de_la_API_y_cambia_con_el_nivel()
    {
        var f = Formulario();
        string Conteo(string perfil) => f.Find($"#cnt-{perfil}").TextContent.Trim();

        Assert.Equal("Elige el nivel", Conteo("Visual"));

        f.Find("#nivel").Change("Alto");
        Assert.Equal(["45 criterios", "30 criterios", "10 criterios", "20 criterios"],
            new[] { "Visual", "Fisica", "AuditivaHabla", "Cognitiva" }.Select(Conteo));
        Assert.Contains("niveles A y AA", f.Find("[data-ayuda-criterios]").TextContent);

        f.Find("#nivel").Change("MuyAlto");
        Assert.Equal("60 criterios", Conteo("Visual"));

        f.Find("#nivel").Change("Basico");
        Assert.Equal("31 criterios", Conteo("Visual"));
        Assert.Contains("Básico (nivel A)", f.Find("[data-ayuda-criterios]").TextContent);
    }

    [Fact]
    public void Sin_perfiles_muestra_el_mensaje_y_al_marcar_uno_desaparece()
    {
        var f = Formulario();
        f.Find("#sistema").Change("Sistema sintético");
        f.Find("#nivel").Change("Medio");

        f.Find("form").Submit();

        f.WaitForAssertion(() => Assert.Contains("Selecciona al menos un perfil", f.Find("#err-perfiles-local").TextContent));
        f.Find("#perfil-Fisica").Change(true);
        Assert.Empty(f.FindAll("#err-perfiles-local"));
        Assert.Contains("seleccionada", f.Find("[data-perfil=Fisica]").ClassName);
    }

    [Fact]
    public void Los_perfiles_elegidos_se_envian_en_el_orden_de_las_tarjetas()
    {
        var f = Formulario();
        f.Find("#sistema").Change("Sistema sintético");
        f.Find("#nivel").Change("Alto");
        f.Find("#perfil-Cognitiva").Change(true);
        f.Find("#perfil-Visual").Change(true);

        f.Find("form").Submit();
        f.WaitForAssertion(() => Assert.NotNull(_api.CuerpoCreacion));

        var perfiles = JsonNode.Parse(_api.CuerpoCreacion!)!["perfilesEvaluados"]!.AsArray().Select(x => x!.GetValue<string>());
        Assert.Equal(["Visual", "Cognitiva"], perfiles);
    }
}
