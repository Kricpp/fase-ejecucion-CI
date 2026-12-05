using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>Pruebas obligatorias 4, 12, 13 y 14 por HTTP, más el caso 1 de extremo a extremo.</summary>
public class ApiPruebas : IClassFixture<FabricaApi>
{
    private readonly FabricaApi _fabrica;
    private readonly HttpClient _c;

    public ApiPruebas(FabricaApi fabrica)
    {
        _fabrica = fabrica;
        _c = fabrica.CreateClient();
    }

    // ---------- GET /evaluaciones (listado resumido para el frontend) ----------

    [Fact]
    public async Task Listar_evaluaciones_devuelve_el_resumen_sin_detalle()
    {
        var a = await _c.CrearEvaluacionAsync("A", "Visual");
        var b = await _c.CrearEvaluacionAsync("AA", "Fisica", "Cognitiva");

        var r = await _c.GetAsync("/evaluaciones");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var lista = (await r.Content.ReadFromJsonAsync<JsonArray>())!;
        var fa = lista.Single(x => x!["id"]!.GetValue<Guid>() == a)!.AsObject();
        var fb = lista.Single(x => x!["id"]!.GetValue<Guid>() == b)!.AsObject();

        Assert.Equal(new[] { "id", "sistema", "nivelObjetivo", "perfilesEvaluados", "evaluador", "fecha" },
            fa.Select(p => p.Key));
        Assert.Equal("Sistema sintético", fa["sistema"]!.GetValue<string>());
        Assert.Equal("Anónimo", fa["evaluador"]!.GetValue<string>());
        Assert.Equal("A", fa["nivelObjetivo"]!.GetValue<string>());
        Assert.Equal(new[] { "Visual" }, fa["perfilesEvaluados"]!.AsArray().Select(x => x!.GetValue<string>()));
        Assert.Equal("AA", fb["nivelObjetivo"]!.GetValue<string>());
        Assert.Equal(new[] { "Fisica", "Cognitiva" }, fb["perfilesEvaluados"]!.AsArray().Select(x => x!.GetValue<string>()));
        Assert.False(fa.ContainsKey("funciones"));

        // Más recientes primero.
        var fechas = lista.Select(x => x!["fecha"]!.GetValue<DateTime>()).ToList();
        Assert.Equal(fechas.OrderByDescending(f => f), fechas);
    }

    // ---------- Importación con [FromBody] ----------

    [Fact]
    public async Task Importar_fixture_funciones_ejemplo_responde_200_o_201()
    {
        var id = await _c.CrearEvaluacionAsync("AA", "Visual");
        // El fixture trae un GUID de relleno: se sustituye solo evaluacionId, el resto se envía tal cual.
        var texto = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "funciones_ejemplo.json"))
            .Replace("00000000-0000-0000-0000-000000000000", id.ToString());

        var r = await _c.PostAsync($"/evaluaciones/{id}/funciones/importar",
            new StringContent(texto, Encoding.UTF8, "application/json"));

        Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created,
            $"Se esperaba 200 o 201 y llegó {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        var cuerpo = await r.LeerObjetoAsync();
        Assert.Equal(10, cuerpo["funcionesCreadas"]!.GetValue<int>());
        Assert.Equal(3, cuerpo["idiomasRegistrados"]!.GetValue<int>());
    }

    [Fact]
    public async Task Importar_con_cuerpo_vacio_responde_400_ProblemDetails()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        var r = await _c.PostAsync($"/evaluaciones/{id}/funciones/importar",
            new StringContent("", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Swagger_muestra_el_request_body_de_importar_con_el_esquema_del_contrato()
    {
        using var dev = _fabrica.WithWebHostBuilder(b => b.UseEnvironment("Development"));
        var doc = await dev.CreateClient().GetFromJsonAsync<JsonObject>("/swagger/v1/swagger.json");

        var post = doc!["paths"]!["/evaluaciones/{id}/funciones/importar"]!["post"]!;
        var cuerpo = post["requestBody"];
        Assert.NotNull(cuerpo);
        Assert.True(cuerpo!["required"]?.GetValue<bool>() ?? false, "El request body debe ser obligatorio.");
        var esquema = cuerpo["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>();
        Assert.EndsWith("/ImportacionFuncionesSolicitud", esquema);

        var propiedades = doc["components"]!["schemas"]!["ImportacionFuncionesSolicitud"]!["properties"]!.AsObject();
        Assert.True(propiedades.ContainsKey("evaluacionId"));
        Assert.True(propiedades.ContainsKey("funciones"));
        Assert.True(propiedades.ContainsKey("idiomasRequeridos"));
    }

    // ---------- Prueba 4 ----------

    [Fact]
    public async Task P04_Par_Pendiente_dentro_del_nivel_responde_422_con_la_lista()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");
        var criterios = await _c.CriteriosAsync("A", "Visual");
        // Se responden todos menos el primero.
        var r = await _c.ResponderAsync(id, criterios.Skip(1)
            .Select(c => (object)new { funcionId = "F-01", criterioId = c, valor = "Cumple" }).ToArray());
        r.EnsureSuccessStatusCode();

        var resultados = await _c.GetAsync($"/evaluaciones/{id}/resultados");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resultados.StatusCode);
        Assert.Equal("application/problem+json", resultados.Content.Headers.ContentType!.MediaType);
        var cuerpo = await resultados.LeerObjetoAsync();
        Assert.Equal(1, cuerpo["total"]!.GetValue<int>());
        var pendiente = cuerpo["pendientes"]!.AsArray().Single()!;
        Assert.Equal("F-01", pendiente["funcionId"]!.GetValue<string>());
        Assert.Equal(criterios[0], pendiente["criterioId"]!.GetValue<string>());

        var reporte = await _c.GetAsync($"/evaluaciones/{id}/reporte");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, reporte.StatusCode);

        var pendientes = await (await _c.GetAsync($"/evaluaciones/{id}/pendientes")).LeerObjetoAsync();
        Assert.Equal(1, pendientes["total"]!.GetValue<int>());
    }

    // ---------- Prueba 12 ----------

    [Fact]
    public async Task P12_Respuesta_sobre_criterio_fuera_del_nivel_objetivo_responde_400()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");
        var criterioAA = (await _c.CriteriosAsync("AA", "Visual")).First();

        var r = await _c.ResponderAsync(id, new { funcionId = "F-01", criterioId = criterioAA, valor = "NoCumple" });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var cuerpo = await r.LeerObjetoAsync();
        Assert.Contains("nivel objetivo", cuerpo["errors"]!["respuestas[0].criterioId"]![0]!.GetValue<string>());
        // Nada se guardó.
        var e = await _c.GetFromJsonAsync<JsonObject>($"/evaluaciones/{id}");
        Assert.Empty(e!["respuestas"]!.AsArray());
    }

    // ---------- Prueba 13 ----------

    [Fact]
    public async Task P13_Respuesta_sobre_criterio_sin_perfil_evaluado_responde_400()
    {
        var id = await _c.CrearEvaluacionAsync("AAA", "AuditivaHabla");
        await _c.AgregarFuncionAsync(id, "F-01");
        var auditiva = await _c.CriteriosAsync("A", "AuditivaHabla");
        var soloOtros = (await _c.CriteriosAsync("A", "Visual")).First(c => !auditiva.Contains(c));

        var r = await _c.ResponderAsync(id, new { funcionId = "F-01", criterioId = soloOtros, valor = "Cumple" });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var cuerpo = await r.LeerObjetoAsync();
        Assert.Contains("ningún perfil evaluado", cuerpo["errors"]!["respuestas[0].criterioId"]![0]!.GetValue<string>());
    }

    // ---------- Prueba 14 ----------

    [Fact]
    public async Task P14_Importar_el_JSON_de_ejemplo_crea_las_funciones_con_sus_estados()
    {
        var id = await _c.CrearEvaluacionAsync("AA", "Visual", "Cognitiva");
        var contrato = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "funciones_ejemplo.json")))!;
        contrato["evaluacionId"] = id.ToString();

        var r = await _c.PostAsync($"/evaluaciones/{id}/funciones/importar",
            new StringContent(contrato.ToJsonString(), Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var e = await _c.GetFromJsonAsync<JsonObject>($"/evaluaciones/{id}");
        var funciones = e!["funciones"]!.AsArray();
        Assert.Equal(10, funciones.Count);
        var esperado = contrato["funciones"]!.AsArray().ToDictionary(f => f!["id"]!.GetValue<string>(), f => f!["estado"]!.GetValue<string>());
        foreach (var f in funciones)
        {
            Assert.Equal(esperado[f!["id"]!.GetValue<string>()], f["estado"]!.GetValue<string>());
            Assert.Equal("ImportadoJson", f["origen"]!.GetValue<string>());
        }
        var idiomas = e["idiomas"]!.AsArray();
        Assert.Equal(new[] { "en", "es", "pt" }, idiomas.Select(i => i!["codigo"]!.GetValue<string>()));
        Assert.All(idiomas, i => Assert.True(i!["requerido"]!.GetValue<bool>()));

        // Reimportar las mismas funciones es un conflicto.
        var otra = await _c.PostAsync($"/evaluaciones/{id}/funciones/importar",
            new StringContent(contrato.ToJsonString(), Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Conflict, otra.StatusCode);
    }

    [Fact]
    public async Task Importar_contrato_invalido_responde_400_con_los_errores()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        var r = await _c.PostAsync($"/evaluaciones/{id}/funciones/importar",
            new StringContent("""{"evaluacionId":"x","funciones":[]}""", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errores = (await r.LeerObjetoAsync())["errors"]!["contrato"]!.AsArray().Select(x => x!.GetValue<string>()).ToList();
        Assert.Contains(errores, e => e.StartsWith("$.evaluacionId"));
        Assert.Contains(errores, e => e.StartsWith("$.funciones"));
        Assert.Contains(errores, e => e.StartsWith("$.idiomasRequeridos"));
    }

    [Fact]
    public async Task Importar_contrato_de_otra_evaluacion_responde_400()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        var json = $$"""{"evaluacionId":"{{Guid.NewGuid()}}","funciones":[{"id":"F-01","nombre":"X"}],"idiomasRequeridos":[]}""";
        var r = await _c.PostAsync($"/evaluaciones/{id}/funciones/importar", new StringContent(json, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    // ---------- Caso 1 de extremo a extremo ----------

    [Fact]
    public async Task P01_Extremo_a_extremo_X21_075_X22_06667_indice_7083()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        var funciones = Enumerable.Range(1, 10).Select(i => $"F-{i:00}").ToList();
        var contrato = new
        {
            evaluacionId = id,
            funciones = funciones.Select(f => new { id = f, nombre = $"Función sintética {f}", estado = "Confirmada" }),
            idiomasRequeridos = new[] { "es", "en", "pt" },
        };
        (await _c.PostAsJsonAsync($"/evaluaciones/{id}/funciones/importar", contrato)).EnsureSuccessStatusCode();

        var criterios = await _c.CriteriosAsync("A", "Visual");
        string Valor(string f, string c)
        {
            var n = int.Parse(f[2..]);
            if (c == criterios[0] && n <= 8) return "Cumple";          // F-01..F-08 entran en B
            if (c == criterios[1] && n is 7 or 8) return "NoCumple";   // F-07, F-08 no son usables
            return "NoAplica";                                          // F-09, F-10 quedan fuera de B
        }
        var lote = funciones.SelectMany(f => criterios.Select(c => (object)new
        {
            funcionId = f,
            criterioId = c,
            valor = Valor(f, c),
            observacion = Valor(f, c) == "NoCumple" ? "Observación sintética" : null,
            evidencia = Valor(f, c) == "NoCumple" ? $"evidencias/{f}/{c}.png" : null,
        })).ToArray();
        (await _c.ResponderAsync(id, lote)).EnsureSuccessStatusCode();

        (await _c.PutAsJsonAsync($"/evaluaciones/{id}/idiomas", new
        {
            idiomas = new[]
            {
                new { codigo = "es", requerido = true, implementado = true },
                new { codigo = "en", requerido = true, implementado = true },
                new { codigo = "pt", requerido = true, implementado = false },
            },
        })).EnsureSuccessStatusCode();

        var res = await _c.GetAsync($"/evaluaciones/{id}/resultados");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var m = await res.LeerObjetoAsync();
        var visual = m["perfiles"]!.AsArray().Single()!;
        Assert.Equal(8, visual["b"]!.GetValue<int>());
        Assert.Equal(6, visual["a"]!.GetValue<int>());
        Assert.Equal(0.75, m["x21"]!.GetValue<double>(), 4);
        Assert.Equal(0.6667, m["idiomas"]!["x22"]!.GetValue<double>(), 4);
        Assert.Equal(0.7083, m["indiceGeneral"]!.GetValue<double>(), 4);

        var reporte = await (await _c.GetAsync($"/evaluaciones/{id}/reporte?formato=json")).LeerObjetoAsync();
        Assert.Equal("A", reporte["evaluacion"]!["nivelObjetivo"]!.GetValue<string>());
        Assert.Equal(70.83, reporte["indiceGeneralPorcentaje"]!.GetValue<double>(), 2);
        var perfil = reporte["perfiles"]!.AsArray().Single()!;
        Assert.Equal("Basico", perfil["rango"]!.GetValue<string>());
        Assert.Equal(2, perfil["noCumple"]!.AsArray().Count);
        Assert.Equal(new[] { "pt" }, reporte["idiomas"]!["faltantes"]!.AsArray().Select(x => x!.GetValue<string>()));
        Assert.Equal(new[] { "P1", "P2", "P3", "P4", "P5" },
            reporte["pendientesAbiertos"]!.AsArray().Select(p => p!["codigo"]!.GetValue<string>()));

        var csv = await _c.GetAsync($"/evaluaciones/{id}/reporte?formato=csv");
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
        var texto = await csv.Content.ReadAsStringAsync();
        Assert.Contains("global,,X21,0.75,", texto);
        Assert.Contains("idiomas,,X22,0.6667,", texto);
        Assert.Contains("global,,indice_general_porcentaje,70.83,", texto);
        Assert.Contains("perfil,Visual,rango,Basico,Básico", texto);
    }

    // ---------- Prueba 17 por HTTP ----------

    [Fact]
    public async Task P17_Resultados_con_todos_los_perfiles_SinDatos_devuelve_nulos_y_aviso()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");
        var criterios = await _c.CriteriosAsync("A", "Visual");
        (await _c.ResponderAsync(id, criterios
            .Select(c => (object)new { funcionId = "F-01", criterioId = c, valor = "NoAplica" }).ToArray())).EnsureSuccessStatusCode();
        (await _c.PutAsJsonAsync($"/evaluaciones/{id}/idiomas", new
        {
            idiomas = new[] { new { codigo = "es", requerido = true, implementado = true } },
        })).EnsureSuccessStatusCode();

        var r = await _c.GetAsync($"/evaluaciones/{id}/resultados");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var m = await r.LeerObjetoAsync();
        Assert.Null(m["x21"]);
        Assert.Null(m["indiceGeneral"]);
        Assert.Equal("SinDatos", m["perfiles"]!.AsArray().Single()!["rango"]!.GetValue<string>());
        var avisos = m["avisos"]!.AsArray().Select(a => a!.GetValue<string>()).ToList();
        Assert.Contains(avisos, a => a.Contains("X21 es nulo"));
        Assert.Contains(avisos, a => a.Contains("índice general es nulo"));
    }

    // ---------- Pruebas 18, 19 y 21: salida por nivel por HTTP ----------

    /// <summary>
    /// Crea una evaluación del perfil Visual con una función y la responde completa: todo Cumple, todo NoAplica,
    /// o todo Cumple con un NoCumple en el primer criterio A.
    /// </summary>
    private async Task<Guid> EvaluacionVisualAsync(string nivel, string modo)
    {
        var id = await _c.CrearEvaluacionAsync(nivel, "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");
        var niveles = new[] { "A", "AA", "AAA" }.TakeWhile((_, i) => i < nivel.Length).ToList();
        var criterios = new List<string>();
        foreach (var n in niveles) criterios.AddRange(await _c.CriteriosAsync(n, "Visual"));
        var primeroA = criterios[0];
        (await _c.ResponderAsync(id, criterios.Select(c => (object)new
        {
            funcionId = "F-01",
            criterioId = c,
            valor = modo == "NoAplica" ? "NoAplica" : modo == "FalloA" && c == primeroA ? "NoCumple" : "Cumple",
        }).ToArray())).EnsureSuccessStatusCode();
        return id;
    }

    [Theory]
    [InlineData("AAA", "Cumple", "MuyAlto", "Muy alto", new[] { "A", "AA", "AAA" })]
    [InlineData("AA", "Cumple", "Alto", "Alto", new[] { "A", "AA" })]
    [InlineData("A", "Cumple", "Medio", "Medio", new[] { "A" })]
    [InlineData("A", "FalloA", "Basico", "Básico", new[] { "A" })]
    [InlineData("AA", "NoAplica", "SinDatos", "Sin datos", new[] { "A", "AA" })]
    public async Task P18_P19_Resultados_incluyen_rangoEtiqueta_y_niveles_en_orden(
        string nivelObjetivo, string modo, string rango, string etiqueta, string[] niveles)
    {
        var id = await EvaluacionVisualAsync(nivelObjetivo, modo);

        var m = await (await _c.GetAsync($"/evaluaciones/{id}/resultados")).LeerObjetoAsync();
        var p = m["perfiles"]!.AsArray().Single()!;

        Assert.Equal(rango, p["rango"]!.GetValue<string>());
        Assert.Equal(etiqueta, p["rangoEtiqueta"]!.GetValue<string>());
        var lista = p["niveles"]!.AsArray();
        Assert.Equal(niveles, lista.Select(n => n!["nivel"]!.GetValue<string>()));
        foreach (var n in lista)
        {
            var estado = n!["estado"]!.GetValue<string>();
            Assert.Contains(estado, new[] { "Cumple", "NoCumple", "SinDatos" });
            Assert.True(n["criteriosNoCumplidos"]!.GetValue<int>() >= 0);
        }
        if (modo == "FalloA")
            Assert.Equal(1, lista[0]!["criteriosNoCumplidos"]!.GetValue<int>());

        // El reporte JSON expone los mismos campos.
        var reporte = await (await _c.GetAsync($"/evaluaciones/{id}/reporte")).LeerObjetoAsync();
        var pr = reporte["perfiles"]!.AsArray().Single()!;
        Assert.Equal(etiqueta, pr["rangoEtiqueta"]!.GetValue<string>());
        Assert.Equal(niveles, pr["niveles"]!.AsArray().Select(n => n!["nivel"]!.GetValue<string>()));
    }

    [Fact]
    public async Task P21_Reporte_CSV_tiene_una_fila_por_perfil_y_nivel_con_el_estado()
    {
        var id = await _c.CrearEvaluacionAsync("AA", "Visual", "Cognitiva");
        await _c.AgregarFuncionAsync(id, "F-01");
        var criterios = new HashSet<string>();
        foreach (var n in new[] { "A", "AA" })
            foreach (var perfil in new[] { "Visual", "Cognitiva" })
                criterios.UnionWith(await _c.CriteriosAsync(n, perfil));
        var falloAA = (await _c.CriteriosAsync("AA", "Visual")).First();
        (await _c.ResponderAsync(id, criterios.Select(c => (object)new
        {
            funcionId = "F-01",
            criterioId = c,
            valor = c == falloAA ? "NoCumple" : "Cumple",
        }).ToArray())).EnsureSuccessStatusCode();

        var texto = await (await _c.GetAsync($"/evaluaciones/{id}/reporte?formato=csv")).Content.ReadAsStringAsync();
        var filasNivel = texto.Split("\r\n").Where(l => l.StartsWith("nivel,")).ToList();

        Assert.Equal(4, filasNivel.Count);
        Assert.Contains("nivel,Visual,A,Cumple,criterios_no_cumplidos=0", filasNivel);
        Assert.Contains("nivel,Visual,AA,NoCumple,criterios_no_cumplidos=1", filasNivel);
        Assert.Contains("nivel,Cognitiva,A,Cumple,criterios_no_cumplidos=0", filasNivel);
        Assert.Contains(filasNivel, l => l.StartsWith("nivel,Cognitiva,AA,"));
        Assert.Contains("perfil,Visual,rango,Medio,Medio", texto);
    }

    // ---------- Otras reglas de la API ----------

    [Fact]
    public async Task Crear_evaluacion_sin_nivel_objetivo_responde_400()
    {
        var r = await _c.PostAsJsonAsync("/evaluaciones", new { sistema = "S", perfilesEvaluados = new[] { "Visual" } });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await r.LeerObjetoAsync())["errors"]!.AsObject().ContainsKey("nivelObjetivo"));
    }

    [Fact]
    public async Task Evaluacion_inexistente_responde_404_ProblemDetails()
    {
        var r = await _c.GetAsync($"/evaluaciones/{Guid.NewGuid()}/resultados");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Patch_descartar_saca_la_funcion_de_los_pendientes()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");
        await _c.AgregarFuncionAsync(id, "F-02");
        var antes = await (await _c.GetAsync($"/evaluaciones/{id}/pendientes")).LeerObjetoAsync();

        var r = await _c.PatchAsJsonAsync($"/evaluaciones/{id}/funciones/F-02", new { accion = "Descartar" });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("Descartada", (await r.LeerObjetoAsync())["estado"]!.GetValue<string>());
        var despues = await (await _c.GetAsync($"/evaluaciones/{id}/pendientes")).LeerObjetoAsync();
        Assert.Equal(antes["total"]!.GetValue<int>() / 2, despues["total"]!.GetValue<int>());
    }

    [Fact]
    public async Task Patch_editar_cambia_nombre_sin_cambiar_id_ni_estado_y_registra_la_fecha()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01"); // confirmada
        var antes = DateTime.UtcNow.AddMinutes(-1);
        var r = await _c.PatchAsJsonAsync($"/evaluaciones/{id}/funciones/F-01", new { accion = "Editar", nombre = "Nuevo nombre sintético" });
        var f = await r.LeerObjetoAsync();
        Assert.Equal("F-01", f["id"]!.GetValue<string>());
        Assert.Equal("Confirmada", f["estado"]!.GetValue<string>());
        Assert.Equal("Nuevo nombre sintético", f["nombre"]!.GetValue<string>());
        Assert.True(f["fechaUltimaEdicion"]!.GetValue<DateTime>().ToUniversalTime() >= antes);
    }

    [Fact]
    public async Task Respuesta_con_evidencia_invalida_responde_400()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");
        var c = (await _c.CriteriosAsync("A", "Visual")).First();
        var r = await _c.ResponderAsync(id, new { funcionId = "F-01", criterioId = c, valor = "NoCumple", evidencia = "../../secreto.png" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Respuesta_se_actualiza_sin_duplicarse()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");
        var c = (await _c.CriteriosAsync("A", "Visual")).First();
        (await _c.ResponderAsync(id, new { funcionId = "F-01", criterioId = c, valor = "Cumple" })).EnsureSuccessStatusCode();
        var r = await _c.ResponderAsync(id, new { funcionId = "F-01", criterioId = c, valor = "NoCumple" });

        Assert.Equal(1, (await r.LeerObjetoAsync())["actualizadas"]!.GetValue<int>());
        var e = await _c.GetFromJsonAsync<JsonObject>($"/evaluaciones/{id}");
        var unica = e!["respuestas"]!.AsArray().Single()!;
        Assert.Equal("NoCumple", unica["valor"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("A", null, 31)]
    [InlineData("AA", null, 24)]
    [InlineData("AAA", null, 31)]
    [InlineData(null, null, 86)]
    public async Task Catalogo_filtra_por_nivel(string? nivel, string? perfil, int esperado)
    {
        var url = "/catalogo/criterios" + (nivel is null ? "" : $"?nivel={nivel}") + (perfil is null ? "" : $"&perfil={perfil}");
        var lista = await _c.GetFromJsonAsync<JsonArray>(url);
        Assert.Equal(esperado, lista!.Count);
    }

    [Fact]
    public async Task Catalogo_con_filtro_invalido_responde_400()
    {
        var r = await _c.GetAsync("/catalogo/criterios?nivel=B");
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }
}
