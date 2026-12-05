extern alias web;

using System.Net;
using AngleSharp.Dom;
using System.Text;
using System.Text.Json.Nodes;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using web::Accesibilidad.Web.Components.Compartidos;
using web::Accesibilidad.Web.Components.Pages;
using WebSrv = web::Accesibilidad.Web.Servicios;

namespace Accesibilidad.Pruebas.Web;

/// <summary>
/// Pantalla "Agregar funciones" (bUnit): selector de modo, formulario manual y tabla de la propuesta del extractor.
/// La API se simula detrás del cliente tipado real. Datos sintéticos.
/// </summary>
public class AgregarFuncionesPruebas : BunitContext
{
    private static readonly Guid IdEval = Guid.Parse("7d4f2c1a-0000-4000-8000-000000000003");

    private const string TextoAyudaIa =
        "Sube el SRS o el manual de usuario (.docx o .pdf, máx. 10 MB). Un modelo de lenguaje propone la lista de funciones y tú la validas.";

    /// <summary>Propuesta del extractor con página fuente en los dos formatos que podría devolver un LLM.</summary>
    private const string PropuestaConPagina = """
        {
          "importacion": {
            "evaluacionId": "7d4f2c1a-0000-4000-8000-000000000003",
            "funciones": [
              { "id": "F-01", "nombre": "Iniciar sesión (sintético)", "descripcion": "Permite al usuario acceder con su correo y contraseña desde la pantalla de inicio, recordar la sesión en el mismo equipo y recuperar la contraseña olvidada por correo.", "paginaFuente": "pág. 7", "pagina_fuente": "7", "estado": "Propuesta" },
              { "id": "F-02", "nombre": "Buscar libro (sintético)", "pagina_fuente": "pág. 9", "estado": "Propuesta" }
            ],
            "idiomasRequeridos": ["es", "en"]
          },
          "fuente": "ExtraidoDeDocumento", "reglasDeNegocio": [], "notas": "", "advertencias": [],
          "proveedor": "Groq", "modelo": "modelo-sintetico", "nombreArchivo": "srs_sintetico.docx",
          "caracteresDocumento": 100, "caracteresEnviados": 100, "truncado": false
        }
        """;

    private sealed class ApiFalsa : HttpMessageHandler
    {
        public readonly Dictionary<string, string> Cuerpos = new();
        public bool RechazarId { get; set; }

        /// <summary>Respuesta de /extraer; por defecto, dos funciones con página fuente.</summary>
        public string Propuesta { get; set; } = PropuestaConPagina;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.PathAndQuery.TrimStart('/');
            var b = $"evaluaciones/{IdEval}";
            if (request.Method == HttpMethod.Post && request.Content is not null && ruta != $"{b}/funciones/extraer")
                Cuerpos[ruta] = await request.Content.ReadAsStringAsync(ct);

            return (request.Method.Method, ruta) switch
            {
                ("GET", var r) when r == b => Json(HttpStatusCode.OK, $$"""
                    { "id": "{{IdEval}}", "sistema": "Sistema sintético", "nivelObjetivo": "A", "objetivoDeclarado": "Medio",
                      "perfilesEvaluados": ["Visual"], "funciones": [], "idiomas": [], "respuestas": [] }
                    """),
                ("GET", var r) when r == $"{b}/pendientes" =>
                    Json(HttpStatusCode.OK, $$"""{ "evaluacionId": "{{IdEval}}", "nivelObjetivo": "A", "total": 0, "pendientes": [] }"""),
                ("POST", var r) when r == $"{b}/funciones" && RechazarId => Json(HttpStatusCode.BadRequest,
                    """{ "title": "La función no es válida.", "status": 400, "errors": { "id": ["El id es obligatorio: 1 a 50 caracteres entre letras, dígitos, '.', '-' o '_'."] } }"""),
                ("POST", var r) when r == $"{b}/funciones" => Json(HttpStatusCode.Created,
                    """{ "id": "F-01", "nombre": "Función sintética", "descripcion": "", "estado": "Agregada", "origen": "Manual" }"""),
                ("POST", var r) when r == $"{b}/funciones/extraer" => Json(HttpStatusCode.OK, Propuesta),
                ("POST", var r) when r == $"{b}/funciones/importar" =>
                    Json(HttpStatusCode.OK, """{ "funcionesCreadas": 2, "idiomasRegistrados": 1, "funciones": [] }"""),
                _ => Json(HttpStatusCode.NotFound, """{ "title": "No encontrado (sintético)", "status": 404 }"""),
            };
        }

        private static HttpResponseMessage Json(HttpStatusCode codigo, string json) =>
            new(codigo) { Content = new StringContent(json, Encoding.UTF8, (int)codigo >= 400 ? "application/problem+json" : "application/json") };
    }

    private readonly ApiFalsa _api = new();

    public AgregarFuncionesPruebas()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cliente = new WebSrv.AccesibilidadClient(new HttpClient(_api) { BaseAddress = new Uri("http://api.sintetica.invalid/") });
        Services.AddSingleton(cliente);
        Services.AddScoped<WebSrv.EstadoEvaluacion>();
    }

    private IRenderedComponent<Funciones> Pantalla()
    {
        var p = Render<Funciones>(x => x.Add(c => c.Id, IdEval));
        p.WaitForElement("#modo-extraer");
        return p;
    }

    // ---------- Selector de modo ----------

    [Fact]
    public void Al_abrir_el_modo_seleccionado_es_el_automatico()
    {
        var p = Pantalla();

        Assert.True(p.Find("#modo-extraer").HasAttribute("checked"));
        Assert.False(p.Find("#modo-manual").HasAttribute("checked"));
        Assert.False(p.Find("#archivo-srs").Closest("[hidden]") is not null, "el selector de archivo está visible");
        Assert.NotNull(p.Find("#f-id").Closest("[hidden]")); // el formulario manual queda oculto
    }

    [Fact]
    public void El_automatico_aparece_primero_y_el_manual_segundo()
    {
        var radios = Pantalla().FindAll("input[name=modo-carga]").Select(r => r.Id).ToList();

        Assert.Equal(["modo-extraer", "modo-manual"], radios);
    }

    [Fact]
    public void Etiqueta_y_ayuda_del_modo_automatico_coinciden_con_el_texto_pedido()
    {
        var p = Pantalla();

        Assert.Equal("Cargar SRS o manual y extraer con IA", p.Find("label[for=modo-extraer]").TextContent.Trim());
        Assert.Equal(TextoAyudaIa, string.Join(" ", p.Find("#ayuda-modo-extraer").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        Assert.Equal("ayuda-modo-extraer", p.Find("#modo-extraer").GetAttribute("aria-describedby"));
        Assert.DoesNotContain("Extraer desde SRS o manual", p.Markup);
    }

    [Fact]
    public void Se_puede_cambiar_al_modo_manual()
    {
        var p = Pantalla();

        p.Find("#modo-manual").Change(true);

        Assert.Null(p.Find("#f-id").Closest("[hidden]"));
        Assert.NotNull(p.Find("#archivo-srs").Closest("[hidden]"));
    }

    // ---------- Formulario manual ----------

    [Fact]
    public void El_formulario_manual_no_tiene_pagina_fuente()
    {
        var p = Pantalla();
        p.Find("#modo-manual").Change(true);

        var formulario = p.Find("form");
        Assert.Empty(p.FindAll("#f-pag"));
        Assert.DoesNotContain("Página fuente", formulario.TextContent);
        Assert.Equal(["f-id", "f-nombre", "f-desc"], formulario.QuerySelectorAll("input").Select(i => i.Id));
    }

    [Fact]
    public void Enviar_id_y_nombre_crea_la_funcion_sin_paginaFuente()
    {
        var p = Pantalla();
        p.Find("#modo-manual").Change(true);
        p.Find("#f-id").Change("F-01");
        p.Find("#f-nombre").Change("Función sintética");

        p.Find("form").Submit();
        p.WaitForAssertion(() => Assert.Contains("Función F-01 agregada", p.Markup));

        var cuerpo = JsonNode.Parse(_api.Cuerpos[$"evaluaciones/{IdEval}/funciones"])!.AsObject();
        Assert.Equal("F-01", cuerpo["id"]!.GetValue<string>());
        Assert.Equal("Función sintética", cuerpo["nombre"]!.GetValue<string>());
        Assert.False(cuerpo.ContainsKey("paginaFuente"));
    }

    [Fact]
    public void La_validacion_del_id_se_muestra_junto_al_campo()
    {
        _api.RechazarId = true;
        var p = Pantalla();
        p.Find("#modo-manual").Change(true);
        p.Find("#f-id").Change("F 99 inválido");
        p.Find("#f-nombre").Change("x");

        p.Find("form").Submit();

        p.WaitForAssertion(() => Assert.Equal("true", p.Find("#f-id").GetAttribute("aria-invalid")));
        Assert.Contains("letras, dígitos", p.Find("#err-id").TextContent);
        Assert.Equal("Letras, dígitos, punto, guion o guion bajo.", p.Find("#ayuda-id").TextContent);
    }

    // ---------- Tabla de la propuesta del extractor ----------

    private IRenderedComponent<ExtraccionFunciones> PropuestaCargada()
    {
        var c = Render<ExtraccionFunciones>(x => x.Add(e => e.EvaluacionId, IdEval));
        c.FindComponent<InputFile>().UploadFiles(
            InputFileContent.CreateFromBinary(Encoding.UTF8.GetBytes("SRS sintético"), "srs_sintetico.docx",
                contentType: "application/vnd.openxmlformats-officedocument.wordprocessingml.document"));
        c.WaitForElement("#t-propuesta");
        return c;
    }

    private static IElement Fila(IRenderedComponent<ExtraccionFunciones> c, int i) => c.FindAll(".tabla-propuesta tbody tr")[i];

    private static void Pulsar(IRenderedComponent<ExtraccionFunciones> c, int fila, string texto) =>
        Fila(c, fila).QuerySelectorAll("button").First(b => b.TextContent.Trim().StartsWith(texto)).Click();

    [Fact]
    public void La_propuesta_es_una_tabla_con_ID_Funcion_Descripcion_Estado_Origen_Acciones_sin_actor_ni_pagina()
    {
        var c = PropuestaCargada();

        Assert.Equal(["ID", "Función", "Descripción", "Estado", "Origen", "Acciones"],
            c.FindAll(".tabla-propuesta thead th").Select(th => th.TextContent.Trim()));
        Assert.Equal(2, c.FindAll(".tabla-propuesta tbody tr").Count);
        Assert.Equal("Iniciar sesión (sintético)", Fila(c, 0).QuerySelector("strong[data-nombre]")!.TextContent.Trim());
        Assert.Equal("Propuesta", Fila(c, 0).QuerySelector("[data-estado-propuesta]")!.TextContent.Trim());
        Assert.Equal("Extraída por IA", Fila(c, 0).QuerySelector("[data-origen]")!.TextContent.Trim());
        Assert.DoesNotMatch(new System.Text.RegularExpressions.Regex(@"\bactor\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase), c.Markup);
        Assert.DoesNotContain("Página fuente", c.Markup);
        Assert.DoesNotContain("pág. 7", c.Markup);
        Assert.Empty(c.FindAll(".tarjeta-propuesta"));
    }

    [Fact]
    public void La_descripcion_larga_va_en_una_linea_con_el_texto_completo_en_el_title_y_se_abre_con_clic()
    {
        var c = PropuestaCargada();
        var descripcion = Fila(c, 0).QuerySelector("[data-descripcion]")!;

        Assert.Contains("texto-recortado", descripcion.ClassName);
        Assert.StartsWith("Permite al usuario acceder", descripcion.GetAttribute("title"));
        Assert.EndsWith("por correo.", descripcion.GetAttribute("title"));
        Assert.Equal("false", descripcion.GetAttribute("aria-expanded"));

        descripcion.Click();

        Assert.Equal("true", Fila(c, 0).QuerySelector("[data-descripcion]")!.GetAttribute("aria-expanded"));
        Assert.Contains("abierto", Fila(c, 0).QuerySelector("[data-descripcion]")!.ClassName);
        Assert.Equal("—", Fila(c, 1).QuerySelectorAll("td")[2].TextContent.Trim()); // sin descripción
    }

    [Fact]
    public void Confirmar_y_descartar_cambian_el_estado_y_el_contador()
    {
        var c = PropuestaCargada();
        Assert.Contains("2 funciones · 0 descartadas · las descartadas no cuentan en las métricas",
            c.Find("[data-contador-propuesta]").TextContent.Trim());

        Pulsar(c, 0, "Confirmar");
        Pulsar(c, 1, "Descartar");

        Assert.Equal("Confirmada", Fila(c, 0).QuerySelector("[data-estado-propuesta]")!.TextContent.Trim());
        Assert.Equal("Descartada", Fila(c, 1).QuerySelector("[data-estado-propuesta]")!.TextContent.Trim());
        Assert.Contains("apagada", Fila(c, 1).ClassName);
        Assert.Contains("2 funciones · 1 descartadas", c.Find("[data-contador-propuesta]").TextContent);
        Assert.True(Fila(c, 0).QuerySelectorAll("button").First(b => b.TextContent.Contains("Confirmar")).HasAttribute("disabled"));
    }

    [Fact]
    public void El_lapiz_abre_nombre_y_descripcion_en_la_fila_y_Listo_la_cierra_con_el_cambio()
    {
        var c = PropuestaCargada();
        var lapiz = Fila(c, 1).QuerySelector("button[aria-label='Editar F-02']")!;
        Assert.Contains("icono", lapiz.InnerHtml); // solo ícono; el nombre accesible va en aria-label

        lapiz.Click();
        c.Find("#px-nom-1").Change("Buscar libro por autor");
        Assert.NotNull(c.Find("#px-desc-1"));
        Pulsar(c, 1, "Listo");

        Assert.Equal("Buscar libro por autor", Fila(c, 1).QuerySelector("strong[data-nombre]")!.TextContent.Trim());
        Assert.Empty(c.FindAll("#px-nom-1"));
    }

    [Fact]
    public void Con_mas_de_15_funciones_muestra_15_y_un_boton_Mostrar_mas()
    {
        var funciones = string.Join(",", Enumerable.Range(1, 23).Select(i =>
            $$"""{ "id": "F{{i:00}}", "nombre": "Función sintética {{i}}", "estado": "Propuesta" }"""));
        _api.Propuesta = PropuestaConPagina.Replace(
            PropuestaConPagina[PropuestaConPagina.IndexOf("\"funciones\": [", StringComparison.Ordinal)..(PropuestaConPagina.IndexOf("],", StringComparison.Ordinal) + 1)],
            $"\"funciones\": [{funciones}]");
        var c = PropuestaCargada();

        Assert.Equal(15, c.FindAll(".tabla-propuesta tbody tr").Count);
        Assert.Contains("23 funciones · 0 descartadas", c.Find("[data-contador-propuesta]").TextContent);
        Assert.Contains("Mostrar más (8 de 8 restantes)", c.Find("[data-mostrar-mas]").TextContent);

        c.Find("[data-mostrar-mas]").Click();

        Assert.Equal(23, c.FindAll(".tabla-propuesta tbody tr").Count);
        Assert.Empty(c.FindAll("[data-mostrar-mas]"));
    }

    // ---------- Idiomas de la propuesta ----------

    [Fact]
    public void Los_idiomas_propuestos_se_muestran_como_chips_con_nombre_y_el_codigo_en_el_title()
    {
        var c = PropuestaCargada();

        var chips = c.FindAll(".chip-idioma");
        Assert.Equal(["Español", "Inglés"], chips.Select(x => x.TextContent.Trim()));
        Assert.Equal("Código ISO: es", chips[0].GetAttribute("title"));
        Assert.Equal("Quitar Español", chips[0].QuerySelector("button")!.GetAttribute("aria-label"));
        Assert.Empty(c.FindAll("input[id^=px-idi]")); // ya no hay campos de texto con códigos
    }

    [Fact]
    public void Quitar_todos_los_idiomas_muestra_el_aviso_y_Agregar_no_permite_duplicados()
    {
        var c = PropuestaCargada();

        foreach (var b in c.FindAll(".chip-quitar").ToList()) c.Find(".chip-quitar").Click();
        Assert.Equal("El documento no menciona idiomas. Agrega los que el sistema debe soportar.",
            c.Find("[data-sin-idiomas]").TextContent.Trim());

        c.Find("[data-agregar-idioma]").Click();
        c.Find("#px-idioma-nuevo").Change("pt");
        c.FindAll("button").Single(b => b.TextContent.Trim() == "Agregar").Click();
        Assert.Equal(["Portugués"], c.FindAll(".chip-idioma").Select(x => x.TextContent.Trim()));

        c.Find("[data-agregar-idioma]").Click();
        var opciones = c.FindAll("#px-idioma-nuevo option").Select(o => o.GetAttribute("value")).ToList();
        Assert.DoesNotContain("pt", opciones); // el selector excluye los ya elegidos
        Assert.Contains("es", opciones);
        Assert.Contains("Español", c.Find("#px-idioma-nuevo").TextContent);
        Assert.Empty(c.FindAll("[data-sin-idiomas]"));
    }

    [Fact]
    public void Confirmar_la_importacion_no_envia_paginaFuente()
    {
        var c = PropuestaCargada();

        c.FindAll("button").Single(b => b.TextContent.Contains("Confirmar e importar")).Click();
        c.FindAll("dialog button").Single(b => b.TextContent.Trim() == "Confirmar e importar").Click();
        c.WaitForAssertion(() => Assert.True(_api.Cuerpos.ContainsKey($"evaluaciones/{IdEval}/funciones/importar")));

        var cuerpo = _api.Cuerpos[$"evaluaciones/{IdEval}/funciones/importar"];
        Assert.DoesNotContain("pagina", cuerpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pág", cuerpo);
        var funciones = JsonNode.Parse(cuerpo)!["funciones"]!.AsArray();
        Assert.Equal(["F-01", "F-02"], funciones.Select(f => f!["id"]!.GetValue<string>()));
        string[] permitidos = ["id", "nombre", "descripcion", "estado"];
        Assert.All(funciones, f => Assert.All(f!.AsObject().Select(p => p.Key), k => Assert.Contains(k, permitidos)));
        Assert.StartsWith("Permite al usuario acceder", funciones[0]!["descripcion"]!.GetValue<string>());
        Assert.Equal(["Propuesta", "Propuesta"], funciones.Select(f => f!["estado"]!.GetValue<string>())); // sin revisar
        Assert.Equal(["es", "en"], JsonNode.Parse(cuerpo)!["idiomasRequeridos"]!.AsArray().Select(x => x!.GetValue<string>()));
    }

    [Fact]
    public void Cada_funcion_se_importa_con_el_estado_elegido_en_la_tabla()
    {
        var c = PropuestaCargada();
        Pulsar(c, 0, "Confirmar");
        Pulsar(c, 1, "Descartar");

        c.FindAll("button").Single(b => b.TextContent.Contains("Confirmar e importar") && b.Closest("dialog") is null).Click();
        Assert.Contains(c.FindAll("dialog p"), p => p.TextContent.Contains("1 confirmadas, 0 propuestas y 1 descartadas") && p.TextContent.Contains("Español, Inglés"));
        c.FindAll("dialog button").Single(b => b.TextContent.Trim() == "Confirmar e importar").Click();
        c.WaitForAssertion(() => Assert.True(_api.Cuerpos.ContainsKey($"evaluaciones/{IdEval}/funciones/importar")));

        var estados = JsonNode.Parse(_api.Cuerpos[$"evaluaciones/{IdEval}/funciones/importar"])!["funciones"]!.AsArray()
            .Select(f => f!["estado"]!.GetValue<string>());
        Assert.Equal(["Confirmada", "Descartada"], estados);
    }
}
