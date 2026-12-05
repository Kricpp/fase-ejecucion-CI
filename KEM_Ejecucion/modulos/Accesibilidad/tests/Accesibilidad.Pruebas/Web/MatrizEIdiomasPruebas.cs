extern alias web;

using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using web::Accesibilidad.Web.Components.Pages;
using WebSrv = web::Accesibilidad.Web.Servicios;

namespace Accesibilidad.Pruebas.Web;

/// <summary>
/// Matriz por perfil (pestañas, funciones expandibles, niveles, progreso y filtros) y selector de idiomas con nombre
/// completo (bUnit). Datos sintéticos: Visual y Cognitiva con nivel AA; 1.1.1 es compartido por los dos perfiles.
/// </summary>
public class MatrizEIdiomasPruebas : BunitContext
{
    private static readonly Guid IdEval = Guid.Parse("7d4f2c1a-0000-4000-8000-000000000005");

    private const string Catalogo = """
        [
          { "id": "1.1.1", "nombreEs": "Contenido no textual", "nivel": "A", "perfiles": ["Visual", "Cognitiva"], "pregunta": "¿Texto alternativo?", "comoVerificar": "", "recomendacion": "" },
          { "id": "1.4.3", "nombreEs": "Contraste mínimo", "nivel": "AA", "perfiles": ["Visual"], "pregunta": "¿Contraste 4,5:1?", "comoVerificar": "Medir", "recomendacion": "" },
          { "id": "3.3.2", "nombreEs": "Etiquetas o instrucciones", "nivel": "A", "perfiles": ["Cognitiva"], "pregunta": "¿Etiquetas claras?", "comoVerificar": "", "recomendacion": "" },
          { "id": "2.1.1", "nombreEs": "Teclado", "nivel": "A", "perfiles": ["Fisica"], "pregunta": "¿Teclado?", "comoVerificar": "", "recomendacion": "" }
        ]
        """;

    private sealed class ApiFalsa : HttpMessageHandler
    {
        public string Idiomas = "[]";
        public string? CuerpoIdiomas;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.PathAndQuery.TrimStart('/');
            var b = $"evaluaciones/{IdEval}";
            if (request.Method == HttpMethod.Put && ruta == $"{b}/idiomas")
            {
                CuerpoIdiomas = await request.Content!.ReadAsStringAsync(ct);
                return Json(HttpStatusCode.OK, "[]");
            }
            return ruta switch
            {
                _ when ruta == b => Json(HttpStatusCode.OK, $$"""
                    { "id": "{{IdEval}}", "sistema": "Sistema sintético", "nivelObjetivo": "AA", "objetivoDeclarado": "Alto",
                      "perfilesEvaluados": ["Visual", "Cognitiva"],
                      "funciones": [
                        { "id": "F-01", "nombre": "Iniciar sesión", "descripcion": "", "estado": "Confirmada", "origen": "Manual" },
                        { "id": "F-02", "nombre": "Buscar libro", "descripcion": "", "estado": "Confirmada", "origen": "Manual" } ],
                      "idiomas": {{Idiomas}},
                      "respuestas": [ { "funcionId": "F-01", "criterioId": "1.1.1", "valor": "Cumple", "fechaRegistro": "2026-11-26T00:00:00Z" } ] }
                    """),
                _ when ruta == $"{b}/pendientes" => Json(HttpStatusCode.OK, $$"""
                    { "evaluacionId": "{{IdEval}}", "nivelObjetivo": "AA", "total": 5, "pendientes": [
                      { "funcionId": "F-01", "criterioId": "1.4.3", "nivel": "AA", "perfilesEvaluadosDelCriterio": ["Visual"] },
                      { "funcionId": "F-01", "criterioId": "3.3.2", "nivel": "A", "perfilesEvaluadosDelCriterio": ["Cognitiva"] },
                      { "funcionId": "F-02", "criterioId": "1.1.1", "nivel": "A", "perfilesEvaluadosDelCriterio": ["Visual", "Cognitiva"] },
                      { "funcionId": "F-02", "criterioId": "1.4.3", "nivel": "AA", "perfilesEvaluadosDelCriterio": ["Visual"] },
                      { "funcionId": "F-02", "criterioId": "3.3.2", "nivel": "A", "perfilesEvaluadosDelCriterio": ["Cognitiva"] } ] }
                    """),
                "catalogo/criterios" => Json(HttpStatusCode.OK, Catalogo),
                _ => Json(HttpStatusCode.NotFound, """{ "title": "No encontrado (sintético)", "status": 404 }"""),
            };
        }

        private static HttpResponseMessage Json(HttpStatusCode codigo, string json) =>
            new(codigo) { Content = new StringContent(json, Encoding.UTF8, (int)codigo >= 400 ? "application/problem+json" : "application/json") };
    }

    private readonly ApiFalsa _api = new();

    public MatrizEIdiomasPruebas()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.Setup<string?>("interfazAcc.leer", _ => true).SetResult("visto"); // sin modal "Antes de comenzar"
        var cliente = new WebSrv.AccesibilidadClient(new HttpClient(_api) { BaseAddress = new Uri("http://api.sintetica.invalid/") });
        Services.AddSingleton(cliente);
        Services.AddScoped<WebSrv.EstadoEvaluacion>();
    }

    private IRenderedComponent<Respuestas> Matriz()
    {
        var m = Render<Respuestas>(x => x.Add(c => c.Id, IdEval));
        m.WaitForElement("[data-perfil-activo]");
        return m;
    }

    private static IElement Funcion(IRenderedComponent<Respuestas> m, string id) => m.Find($"[data-funcion='{id}']");

    private static List<string> Criterios(IElement funcion) =>
        funcion.QuerySelectorAll("[data-criterio]").Select(c => c.GetAttribute("data-criterio")!).ToList();

    // ---------- Matriz ----------

    [Fact]
    public void Una_pestana_por_perfil_evaluado_y_la_primera_activa()
    {
        var m = Matriz();

        var pestanas = m.FindAll("[data-perfil-tab]");
        Assert.Equal(["Visual", "Cognitiva"], pestanas.Select(p => p.GetAttribute("data-perfil-tab")));
        Assert.Equal("true", pestanas[0].GetAttribute("aria-pressed"));
        Assert.Equal("Visual", m.Find("[data-perfil-activo]").GetAttribute("data-perfil-activo"));
        Assert.Contains("1 / 4", pestanas[0].TextContent);
    }

    [Fact]
    public void Barra_de_progreso_con_respondidos_total_y_pares_pendientes_del_perfil()
    {
        var m = Matriz();

        Assert.Equal("1 / 4", m.Find("[data-respondidos]").TextContent.Trim());
        Assert.Contains("3 pares pendientes", m.Find("[data-pendientes-perfil]").TextContent);
        var barra = m.Find("[data-progreso] progress");
        Assert.Equal(("4", "1"), (barra.GetAttribute("max"), barra.GetAttribute("value")));
    }

    [Fact]
    public void Cada_perfil_muestra_solo_sus_criterios_agrupados_por_nivel()
    {
        var m = Matriz();

        Assert.Equal(["1.1.1", "1.4.3"], Criterios(Funcion(m, "F-01")));
        Assert.Equal(["Nivel A", "Nivel AA"],
            Funcion(m, "F-01").QuerySelectorAll(".nivel-matriz").Select(h => h.TextContent.Split('(')[0].Trim()));

        m.Find("[data-perfil-tab='Cognitiva']").Click();

        Assert.Equal(["1.1.1", "3.3.2"], Criterios(Funcion(m, "F-01")));
        Assert.DoesNotContain("2.1.1", m.Markup); // Física no se evaluó
    }

    [Fact]
    public void La_primera_funcion_esta_abierta_y_las_demas_se_expanden_a_pedido()
    {
        var m = Matriz();
        var boton = Funcion(m, "F-02").QuerySelector("h3 button")!;

        Assert.Equal("true", Funcion(m, "F-01").QuerySelector("h3 button")!.GetAttribute("aria-expanded"));
        Assert.Equal("false", boton.GetAttribute("aria-expanded"));
        Assert.Empty(Criterios(Funcion(m, "F-02")));
        Assert.Contains("F-02", boton.TextContent);
        Assert.Contains("0 / 2 respondidos", boton.TextContent);

        boton.Click();

        Assert.Equal("true", Funcion(m, "F-02").QuerySelector("h3 button")!.GetAttribute("aria-expanded"));
        Assert.Equal(["1.1.1", "1.4.3"], Criterios(Funcion(m, "F-02")));
    }

    [Fact]
    public void Cada_criterio_tiene_tres_botones_con_texto_y_muestra_su_estado()
    {
        var m = Matriz();
        var criterio = Funcion(m, "F-01").QuerySelector("[data-criterio='1.4.3']")!;

        Assert.Equal(["Cumple", "No cumple", "No aplica"], criterio.QuerySelectorAll("fieldset label").Select(l => l.TextContent.Trim()));
        Assert.All(criterio.QuerySelectorAll("fieldset input"), i => Assert.Equal("radio", i.GetAttribute("type")));
        Assert.Equal("Pendiente", criterio.QuerySelector("[data-estado-criterio]")!.TextContent.Trim());
        Assert.Contains("respuesta-botones", criterio.QuerySelector("fieldset")!.ClassName); // grilla de 3 columnas iguales
    }

    [Fact]
    public void Filtros_por_nivel_y_por_estado()
    {
        var m = Matriz();

        m.Find("#fil-nivel").Change("AA");
        Assert.Equal(["1.4.3"], Criterios(Funcion(m, "F-01")));

        m.Find("#fil-nivel").Change("");
        m.Find("#fil-estado").Change("Cumple");
        Assert.Equal(["1.1.1"], Criterios(Funcion(m, "F-01")));

        m.Find("#fil-estado").Change("Pendiente");
        Assert.Equal(["1.4.3"], Criterios(Funcion(m, "F-01")));
        Assert.Equal(["", "Pendiente", "Cumple", "NoCumple", "NoAplica"], m.FindAll("#fil-estado option").Select(o => o.GetAttribute("value")));
    }

    [Fact]
    public void Un_criterio_compartido_se_responde_una_vez_y_cuenta_en_los_dos_perfiles()
    {
        var m = Matriz();
        Funcion(m, "F-02").QuerySelector("h3 button")!.Click();

        Funcion(m, "F-02").QuerySelector("[data-criterio='1.1.1'] input[value=NoCumple]")!.Change(true);

        Assert.Equal("2 / 4", m.Find("[data-respondidos]").TextContent.Trim());
        Assert.Contains("2 / 4", m.Find("[data-perfil-tab='Cognitiva']").TextContent);
        Assert.Contains("Cambios sin guardar: 1", m.Markup);
    }

    // ---------- Idiomas ----------

    private IRenderedComponent<Idiomas> PaginaIdiomas()
    {
        _api.Idiomas = """
            [ { "codigo": "es", "requerido": true, "implementado": true, "fuente": "ImportadoJson" },
              { "codigo": "en", "requerido": true, "implementado": false, "fuente": "Manual" },
              { "codigo": "pt-br", "requerido": false, "implementado": false, "fuente": "Manual" } ]
            """;
        var p = Render<Idiomas>(x => x.Add(c => c.Id, IdEval));
        p.WaitForElement("#cod-0");
        return p;
    }

    [Fact]
    public void La_tabla_de_idiomas_muestra_el_nombre_completo_y_el_codigo_en_el_title()
    {
        var p = PaginaIdiomas();

        var nombres = p.FindAll("tbody th [data-idioma]");
        Assert.Equal(["Español", "Inglés", "Portugués (BR)"], nombres.Select(n => n.TextContent.Trim()));
        Assert.Equal("Código ISO: pt-br", nombres[2].GetAttribute("title"));
    }

    [Fact]
    public void El_editor_usa_selectores_sin_duplicados_y_conserva_los_codigos_guardados()
    {
        var p = PaginaIdiomas();

        Assert.Empty(p.FindAll("input[id^=cod-]"));
        var fila0 = p.FindAll("#cod-0 option").Select(o => o.GetAttribute("value")).ToList();
        var fila1 = p.FindAll("#cod-1 option").Select(o => o.GetAttribute("value")).ToList();
        Assert.Contains("es", fila0);
        Assert.DoesNotContain("en", fila0); // ya elegido en otra fila
        Assert.DoesNotContain("es", fila1);
        Assert.Equal("Portugués (BR)", p.FindAll("#cod-2 option").Single(o => o.GetAttribute("value") == "pt-br").TextContent);
        Assert.Contains(p.FindAll("#cod-0 option"), o => o.TextContent == "Quechua");

        p.FindAll("button").Single(b => b.TextContent.Contains("Guardar idiomas")).Click();
        p.WaitForAssertion(() => Assert.NotNull(_api.CuerpoIdiomas));

        var codigos = JsonNode.Parse(_api.CuerpoIdiomas!)!["idiomas"]!.AsArray().Select(i => i!["codigo"]!.GetValue<string>());
        Assert.Equal(["es", "en", "pt-br"], codigos); // se guardan códigos, no nombres
    }
}
