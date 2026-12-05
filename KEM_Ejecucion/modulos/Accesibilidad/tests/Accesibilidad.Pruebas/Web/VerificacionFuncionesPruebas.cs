extern alias web;

using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using web::Accesibilidad.Web.Components.Pages;
using WebSrv = web::Accesibilidad.Web.Servicios;

namespace Accesibilidad.Pruebas.Web;

/// <summary>
/// Tabla de verificación de funciones, edición en la fila y botón "Ir a la matriz →" (bUnit). La API se simula con
/// estado: /importar agrega funciones y PATCH confirma o descarta, como la API real. Datos sintéticos.
/// </summary>
public class VerificacionFuncionesPruebas : BunitContext
{
    private static readonly Guid IdEval = Guid.Parse("7d4f2c1a-0000-4000-8000-000000000004");
    private const string Motivo = "Confirma al menos una función para continuar";

    private const string PropuestaTresFunciones = """
        {
          "importacion": {
            "evaluacionId": "7d4f2c1a-0000-4000-8000-000000000004",
            "funciones": [
              { "id": "F01", "nombre": "Iniciar sesión (sintético)", "descripcion": "Acceder al sistema.", "pagina_fuente": "pág. 2", "estado": "Propuesta" },
              { "id": "F02", "nombre": "Buscar libro (sintético)", "estado": "Propuesta" },
              { "id": "F03", "nombre": "Reservar ejemplar (sintético)", "estado": "Propuesta" }
            ],
            "idiomasRequeridos": []
          },
          "fuente": "ExtraidoDeDocumento", "reglasDeNegocio": [], "notas": "", "advertencias": [],
          "proveedor": "Groq", "modelo": "modelo-sintetico", "nombreArchivo": "srs_sintetico.docx",
          "caracteresDocumento": 100, "caracteresEnviados": 100, "truncado": false
        }
        """;

    /// <summary>API falsa con estado: la lista de funciones cambia con /importar y con PATCH confirmar/descartar.</summary>
    private sealed class ApiFalsa : HttpMessageHandler
    {
        public readonly List<JsonObject> Funciones = new();
        public readonly List<JsonObject> Respuestas = new();
        public readonly List<string> Ediciones = new();

        public void Responder(string funcionId, string criterioId, string valor) => Respuestas.Add(new JsonObject
        {
            ["funcionId"] = funcionId, ["criterioId"] = criterioId, ["valor"] = valor, ["fechaRegistro"] = "2026-11-26T00:00:00Z",
        });

        public void Sembrar(string id, string estado, string? paginaFuente = null, string descripcion = "") => Funciones.Add(new JsonObject
        {
            ["id"] = id, ["nombre"] = $"Función sintética {id}", ["descripcion"] = descripcion, ["paginaFuente"] = paginaFuente,
            ["estado"] = estado, ["origen"] = "ImportadoJson",
        });

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.PathAndQuery.TrimStart('/');
            var b = $"evaluaciones/{IdEval}";
            var cuerpo = request.Content is null || request.Content is MultipartFormDataContent ? null : await request.Content.ReadAsStringAsync(ct);

            if (request.Method == HttpMethod.Get && ruta == b)
                return Json(HttpStatusCode.OK, new JsonObject
                {
                    ["id"] = IdEval.ToString(), ["sistema"] = "Sistema sintético", ["nivelObjetivo"] = "A", ["objetivoDeclarado"] = "Medio",
                    ["perfilesEvaluados"] = new JsonArray("Visual"), ["idiomas"] = new JsonArray(), ["respuestas"] = new JsonArray(Respuestas.Select(r => (JsonNode)r.DeepClone()).ToArray()),
                    ["funciones"] = new JsonArray(Funciones.Select(f => (JsonNode)f.DeepClone()).ToArray()),
                }.ToJsonString());
            if (request.Method == HttpMethod.Get && ruta == $"{b}/pendientes")
                return Json(HttpStatusCode.OK, $$"""{ "evaluacionId": "{{IdEval}}", "nivelObjetivo": "A", "total": 0, "pendientes": [] }""");
            if (request.Method == HttpMethod.Post && ruta == $"{b}/funciones/extraer")
                return Json(HttpStatusCode.OK, PropuestaTresFunciones);
            if (request.Method == HttpMethod.Post && ruta == $"{b}/funciones/importar")
            {
                var nuevas = JsonNode.Parse(cuerpo!)!["funciones"]!.AsArray();
                foreach (var f in nuevas) Sembrar(f!["id"]!.GetValue<string>(), f["estado"]?.GetValue<string>() ?? "Propuesta");
                return Json(HttpStatusCode.OK, $$"""{ "funcionesCreadas": {{nuevas.Count}}, "idiomasRegistrados": 0, "funciones": [] }""");
            }
            if (request.Method == HttpMethod.Patch && ruta.StartsWith($"{b}/funciones/"))
            {
                var f = Funciones.Single(x => x["id"]!.GetValue<string>() == Uri.UnescapeDataString(ruta[($"{b}/funciones/".Length)..]));
                var solicitud = JsonNode.Parse(cuerpo!)!;
                Ediciones.Add(solicitud.ToJsonString());
                switch (solicitud["accion"]!.GetValue<string>())
                {
                    case "confirmar": f["estado"] = "Confirmada"; break;
                    case "descartar": f["estado"] = "Descartada"; break;
                    default:
                        var nombre = solicitud["nombre"]?.GetValue<string>();
                        if (string.IsNullOrWhiteSpace(nombre))
                            return Json(HttpStatusCode.BadRequest, """{ "title": "La función no es válida.", "status": 400, "errors": { "nombre": ["Nombre vacío (servidor)."] } }""");
                        f["nombre"] = nombre;
                        f["descripcion"] = solicitud["descripcion"]?.GetValue<string>() ?? "";
                        f["fechaUltimaEdicion"] = "2026-11-27T12:00:00Z";
                        break;
                }
                return Json(HttpStatusCode.OK, f.ToJsonString());
            }
            return Json(HttpStatusCode.NotFound, """{ "title": "No encontrado (sintético)", "status": 404 }""");
        }

        private static HttpResponseMessage Json(HttpStatusCode codigo, string json) =>
            new(codigo) { Content = new StringContent(json, Encoding.UTF8, (int)codigo >= 400 ? "application/problem+json" : "application/json") };
    }

    private readonly ApiFalsa _api = new();

    public VerificacionFuncionesPruebas()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cliente = new WebSrv.AccesibilidadClient(new HttpClient(_api) { BaseAddress = new Uri("http://api.sintetica.invalid/") });
        Services.AddSingleton(cliente);
        Services.AddScoped<WebSrv.EstadoEvaluacion>();
    }

    private IRenderedComponent<Funciones> Pantalla()
    {
        var p = Render<Funciones>(x => x.Add(c => c.Id, IdEval));
        p.WaitForElement("[data-continuar-matriz]");
        return p;
    }

    private static IElement TablaFunciones(IRenderedComponent<Funciones> p) => p.FindAll("table.tabla")
        .Single(t => t.ClassList.Contains("tabla-funciones"));

    private static IElement Continuar(IRenderedComponent<Funciones> p) => p.Find("[data-continuar-matriz]");

    /// <summary>Pulsa el botón de la fila y confirma en el diálogo de la página.</summary>
    private static void Accion(IRenderedComponent<Funciones> p, string boton, string funcionId, string confirmar)
    {
        TablaFunciones(p).QuerySelectorAll("tbody button")
            .Single(b => b.TextContent.Contains(boton) && b.TextContent.Contains(funcionId)).Click();
        p.FindAll("dialog button").Single(b => b.TextContent.Trim() == confirmar).Click();
    }

    // ---------- Tabla de funciones ----------

    [Fact]
    public void La_tabla_no_tiene_Pagina_fuente_y_sus_columnas_son_Id_Funcion_Estado_Origen_Acciones()
    {
        _api.Sembrar("F01", "Propuesta", paginaFuente: "pág. 3");
        var p = Pantalla();
        var tabla = TablaFunciones(p);

        Assert.Equal(["ID", "Función", "Estado", "Acciones"], tabla.QuerySelectorAll("thead th").Select(th => th.TextContent.Trim()));
        Assert.DoesNotContain("Origen", tabla.TextContent);
        Assert.DoesNotContain("ImportadoJson", tabla.TextContent); // el dato sigue en la API, no se muestra
        Assert.DoesNotContain("Página fuente", p.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pág. 3", tabla.TextContent);
        Assert.All(tabla.QuerySelectorAll("tbody tr"), tr => Assert.Equal(4, tr.QuerySelectorAll("td").Length));
    }

    // ---------- Botón "Continuar" ----------

    [Fact]
    public void Sin_funciones_confirmadas_el_boton_esta_deshabilitado_con_tooltip_y_motivo()
    {
        _api.Sembrar("F01", "Propuesta");
        var p = Pantalla();
        var boton = Continuar(p);

        Assert.True(boton.HasAttribute("disabled"));
        Assert.Equal(Motivo, boton.GetAttribute("title"));
        Assert.Equal(Motivo, boton.ParentElement!.GetAttribute("title"));
        Assert.Equal(Motivo, p.Find("#motivo-continuar").TextContent);
        Assert.Equal("motivo-continuar", boton.GetAttribute("aria-describedby"));
        Assert.Equal("Ir a la matriz →", boton.TextContent.Trim());
        Assert.Contains("continuar-derecha", boton.ParentElement!.ClassName);
        Assert.Contains("btn-primario", boton.ClassList);
    }

    [Fact]
    public void Sin_ninguna_funcion_el_boton_esta_deshabilitado() =>
        Assert.True(Continuar(Pantalla()).HasAttribute("disabled"));

    [Fact]
    public void Con_una_funcion_confirmada_el_boton_esta_habilitado_y_sin_tooltip()
    {
        _api.Sembrar("F01", "Confirmada");
        _api.Sembrar("F02", "Propuesta");
        var p = Pantalla();
        var boton = Continuar(p);

        Assert.False(boton.HasAttribute("disabled"));
        Assert.False(boton.HasAttribute("title"));
        Assert.Empty(p.FindAll("#motivo-continuar"));
    }

    [Fact]
    public void Clic_con_funcion_confirmada_navega_a_la_matriz()
    {
        _api.Sembrar("F01", "Confirmada");
        var p = Pantalla();

        Continuar(p).Click();

        Assert.EndsWith($"/evaluaciones/{IdEval}/respuestas", Services.GetRequiredService<BunitNavigationManager>().Uri);
    }

    // ---------- Flujo LLM → verificación → continuar ----------

    [Fact]
    public void Flujo_extraccion_verificacion_y_ver_matriz()
    {
        var p = Pantalla();
        Assert.True(Continuar(p).HasAttribute("disabled"));

        // 1) Extracción (modo por defecto) e importación de la propuesta.
        p.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(
            Encoding.UTF8.GetBytes("SRS sintético"), "srs_sintetico.docx",
            contentType: "application/vnd.openxmlformats-officedocument.wordprocessingml.document"));
        p.WaitForElement("#t-propuesta");
        // En la vista previa llegan como Propuesta: se confirma F01 y se descartan F02 y F03.
        foreach (var (fila, boton) in new[] { (0, "Confirmar"), (1, "Descartar"), (2, "Descartar") })
            p.FindAll(".tabla-propuesta tbody tr")[fila].QuerySelectorAll("button").First(b => b.TextContent.Trim().StartsWith(boton)).Click();
        p.FindAll("button").Single(b => b.TextContent.Contains("Confirmar e importar") && b.Closest("dialog") is null).Click();
        p.FindAll("dialog button").Single(b => b.TextContent.Trim() == "Confirmar e importar").Click();

        // 2) Las 3 aparecen en la tabla de verificación con el estado elegido en la vista previa.
        p.WaitForAssertion(() => Assert.Equal(3, TablaFunciones(p).QuerySelectorAll("tbody tr").Length));
        var filas = TablaFunciones(p).QuerySelectorAll("tbody tr");
        Assert.Equal(["Confirmada", "Descartada", "Descartada"], filas.Select(tr => tr.QuerySelectorAll("td")[2].TextContent.Trim()));
        Assert.Contains("3 funciones · 1 confirmadas · solo las confirmadas cuentan en las métricas", TablaFunciones(p).TextContent);

        // 3) Con una confirmada, "Ir a la matriz" ya está habilitado.
        p.WaitForAssertion(() => Assert.False(Continuar(p).HasAttribute("disabled")));

        // 4) Descartar la confirmada lo vuelve a deshabilitar.
        foreach (var id in new[] { "F01" })
        {
            Accion(p, "Descartar", id, "Descartar función");
            p.WaitForAssertion(() => Assert.Contains("Descartada",
                TablaFunciones(p).QuerySelectorAll("tbody tr").Single(tr => tr.TextContent.Contains(id)).TextContent));
        }
        Assert.True(Continuar(p).HasAttribute("disabled"));
        Assert.Equal(Motivo, Continuar(p).GetAttribute("title"));
    }

    // ---------- Orden de pasos y regreso a Funciones ----------

    [Fact]
    public void El_stepper_muestra_Funciones_Matriz_Idiomas_Resultados()
    {
        var pasos = Pantalla().FindAll(".stepper .paso-texto > span:first-child").Select(x => x.TextContent.Replace("Paso", "").Trim());

        Assert.Equal(["1: Funciones", "2: Matriz", "3: Idiomas", "4: Resultados"], pasos);
    }

    [Fact]
    public void Sin_funciones_Agregar_funciones_va_antes_de_la_tabla_y_con_funciones_despues()
    {
        var vacia = Pantalla();
        Assert.True(vacia.Markup.IndexOf("id=\"t-agregar\"", StringComparison.Ordinal) < vacia.Markup.IndexOf("<table", StringComparison.Ordinal));
        Assert.Contains("Cargue un SRS o manual, o agréguelas manualmente.", TablaFunciones(vacia).TextContent);
        Assert.Single(vacia.FindAll("#t-agregar"));

        _api.Sembrar("F01", "Propuesta");
        var con = Pantalla();
        Assert.True(con.Markup.IndexOf("id=\"t-agregar\"", StringComparison.Ordinal) > con.Markup.IndexOf("<table", StringComparison.Ordinal));
        Assert.Single(con.FindAll("#t-agregar"));
    }

    [Fact]
    public void Sin_respuestas_no_hay_aviso_de_matriz() =>
        Assert.Empty(Pantalla().FindAll("[data-aviso-matriz]"));

    [Fact]
    public void Con_respuestas_guardadas_avisa_que_se_regeneran_los_pares_y_el_dialogo_de_descartar_las_menciona()
    {
        _api.Sembrar("F01", "Confirmada");
        _api.Responder("F01", "1.1.1", "Cumple");
        _api.Responder("F01", "1.4.3", "NoCumple");
        var p = Pantalla();

        var aviso = p.Find("[data-aviso-matriz]").TextContent;
        Assert.Contains("2 respuestas guardadas", aviso);
        Assert.Contains("regenera los pares de la matriz", aviso);
        Assert.Contains("no se borran", aviso);

        TablaFunciones(p).QuerySelectorAll("tbody button").Single(b => b.TextContent.Contains("Descartar")).Click();
        Assert.Contains(p.FindAll("dialog p"), x => x.TextContent.Contains("Tiene 2 respuestas guardadas en la matriz: no se borran"));
        Assert.Empty(_api.Funciones.Where(f => f["estado"]!.GetValue<string>() == "Descartada")); // nada cambia sin confirmar
    }

    [Fact]
    public void Una_descripcion_guardada_con_Actor_no_lo_muestra_pero_el_dato_no_cambia()
    {
        _api.Sembrar("F01", "Propuesta", descripcion: "Ingreso con usuario y contraseña. Actor: Lector registrado.");
        var p = Pantalla();

        var texto = TablaFunciones(p).QuerySelector("tbody tr")!.TextContent;
        Assert.Contains("Ingreso con usuario y contraseña.", texto);
        Assert.DoesNotContain("Actor", texto);
        Assert.EndsWith("Actor: Lector registrado.", _api.Funciones[0]["descripcion"]!.GetValue<string>());
    }

    // ---------- Editar en la fila ----------

    private static IElement FilaDe(IRenderedComponent<Funciones> p, string id) => TablaFunciones(p).QuerySelector($"tr[data-funcion='{id}']")!;

    [Fact]
    public void Editar_esta_junto_a_Confirmar_y_Descartar_y_tambien_en_las_descartadas()
    {
        _api.Sembrar("F01", "Propuesta");
        _api.Sembrar("F02", "Descartada");
        var p = Pantalla();

        Assert.Equal(["Confirmar", "Descartar", "Editar"], FilaDe(p, "F01").QuerySelectorAll("button")
            .Select(b => b.TextContent.Replace("F01 Función sintética F01", "").Trim()));
        Assert.Contains(FilaDe(p, "F02").QuerySelectorAll("button"), b => b.TextContent.Contains("Editar"));
        Assert.Contains("icono", FilaDe(p, "F01").QuerySelector("[data-editar]")!.InnerHtml); // con ícono de lápiz
    }

    [Fact]
    public void Guardar_cambia_nombre_y_descripcion_sin_tocar_el_estado()
    {
        _api.Sembrar("F01", "Confirmada");
        var p = Pantalla();

        FilaDe(p, "F01").QuerySelector("[data-editar]")!.Click();
        Assert.Equal("80", p.Find("#ed-nombre").GetAttribute("maxlength"));
        Assert.Equal("300", p.Find("#ed-desc").GetAttribute("maxlength"));
        p.Find("#ed-nombre").Input("Iniciar sesión con correo");
        p.Find("#ed-desc").Input("Acceso con correo y contraseña.");
        FilaDe(p, "F01").QuerySelectorAll("button").First(b => b.TextContent.Contains("Guardar")).Click();

        p.WaitForAssertion(() => Assert.Equal("Iniciar sesión con correo", FilaDe(p, "F01").QuerySelector("[data-nombre]")!.TextContent.Trim()));
        Assert.Equal("Confirmada", FilaDe(p, "F01").QuerySelector("[data-estado]")!.TextContent.Trim());
        Assert.Contains("Editada el", FilaDe(p, "F01").TextContent);
        var cuerpo = JsonNode.Parse(_api.Ediciones.Single())!;
        Assert.Equal(("editar", "Iniciar sesión con correo", "Acceso con correo y contraseña."),
            (cuerpo["accion"]!.GetValue<string>(), cuerpo["nombre"]!.GetValue<string>(), cuerpo["descripcion"]!.GetValue<string>()));
        Assert.False(cuerpo.AsObject().ContainsKey("estado"));
    }

    [Fact]
    public void Cancelar_descarta_los_cambios_y_vuelve_a_la_vista_normal()
    {
        _api.Sembrar("F01", "Propuesta");
        var p = Pantalla();

        FilaDe(p, "F01").QuerySelector("[data-editar]")!.Click();
        p.Find("#ed-nombre").Input("Otro nombre");
        FilaDe(p, "F01").QuerySelectorAll("button").First(b => b.TextContent.Contains("Cancelar")).Click();

        Assert.Empty(p.FindAll("#ed-nombre"));
        Assert.Equal("Función sintética F01", FilaDe(p, "F01").QuerySelector("[data-nombre]")!.TextContent.Trim());
        Assert.Empty(_api.Ediciones);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Nombre_vacio_o_solo_espacios_muestra_el_error_sin_llamar_a_la_API(string nombre)
    {
        _api.Sembrar("F01", "Propuesta");
        var p = Pantalla();

        FilaDe(p, "F01").QuerySelector("[data-editar]")!.Click();
        p.Find("#ed-nombre").Input(nombre);
        FilaDe(p, "F01").QuerySelectorAll("button").First(b => b.TextContent.Contains("Guardar")).Click();

        Assert.Contains("obligatorio", p.Find("#err-ed-nombre").TextContent);
        Assert.Equal("true", p.Find("#ed-nombre").GetAttribute("aria-invalid"));
        Assert.Empty(_api.Ediciones);
    }

    [Fact]
    public void Cambiar_el_nombre_de_una_funcion_con_respuestas_muestra_el_aviso()
    {
        _api.Sembrar("F01", "Confirmada");
        _api.Responder("F01", "1.1.1", "Cumple");
        var p = Pantalla();

        FilaDe(p, "F01").QuerySelector("[data-editar]")!.Click();
        Assert.Empty(p.FindAll("[data-aviso-respuestas]")); // sin cambios todavía

        p.Find("#ed-nombre").Input("Nombre nuevo");

        Assert.Equal("Esta función ya tiene respuestas en la matriz. Los cambios no afectan las respuestas guardadas.",
            p.Find("[data-aviso-respuestas]").TextContent.Trim());
    }

    [Fact]
    public void Sin_confirmadas_Ir_a_la_matriz_esta_deshabilitado_aunque_haya_propuestas_y_agregadas()
    {
        _api.Sembrar("F01", "Propuesta");
        _api.Sembrar("F02", "Agregada");
        var p = Pantalla();

        Assert.True(Continuar(p).HasAttribute("disabled"));
        Assert.Equal("Confirma al menos una función para continuar", p.Find("#motivo-continuar").TextContent);
        Assert.Contains("0", p.FindAll(".estadistica").First().TextContent); // 0 funciones confirmadas en el resumen
    }
}
