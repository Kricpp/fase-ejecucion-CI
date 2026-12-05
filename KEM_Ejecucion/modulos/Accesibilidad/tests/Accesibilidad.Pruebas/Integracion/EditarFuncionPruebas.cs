using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>
/// Solo las funciones confirmadas generan pares (F, sección 8); editar nombre o descripción no toca el estado ni las
/// respuestas; descartar saca los pares del cálculo sin borrar respuestas. Datos sintéticos.
/// </summary>
public class EditarFuncionPruebas : IClassFixture<FabricaApi>
{
    private readonly HttpClient _c;

    public EditarFuncionPruebas(FabricaApi fabrica) => _c = fabrica.CreateClient();

    private async Task<JsonObject> PendientesAsync(Guid id) => (await _c.GetFromJsonAsync<JsonObject>($"/evaluaciones/{id}/pendientes"))!;

    private async Task<JsonObject> EvaluacionAsync(Guid id) => (await _c.GetFromJsonAsync<JsonObject>($"/evaluaciones/{id}"))!;

    private Task<HttpResponseMessage> EditarAsync(Guid id, string fid, object cuerpo) =>
        _c.PatchAsJsonAsync($"/evaluaciones/{id}/funciones/{fid}", cuerpo);

    [Fact]
    public async Task Los_pares_son_solo_funciones_confirmadas_por_perfiles_y_nivel()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual", "Cognitiva");
        await _c.AgregarFuncionAsync(id, "F-01");                    // confirmada
        await _c.AgregarFuncionAsync(id, "F-02", confirmar: false);  // Agregada: no genera pares
        var criterios = (await _c.CriteriosAsync("A", "Visual")).Union(await _c.CriteriosAsync("A", "Cognitiva")).ToList();

        var p = await PendientesAsync(id);

        Assert.Equal(criterios.Count, p["total"]!.GetValue<int>());
        Assert.All(p["pendientes"]!.AsArray(), x => Assert.Equal("F-01", x!["funcionId"]!.GetValue<string>()));
        Assert.Equal(criterios.OrderBy(c => c), p["pendientes"]!.AsArray().Select(x => x!["criterioId"]!.GetValue<string>()).OrderBy(c => c));
    }

    [Fact]
    public async Task Editar_el_nombre_de_una_funcion_confirmada_conserva_sus_respuestas_y_los_pares()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");
        var criterios = await _c.CriteriosAsync("A", "Visual");
        (await _c.ResponderAsync(id, criterios.Take(3).Select(c => (object)new { funcionId = "F-01", criterioId = c, valor = "Cumple" }).ToArray()))
            .EnsureSuccessStatusCode();
        var pendientesAntes = (await PendientesAsync(id))["total"]!.GetValue<int>();

        var r = await EditarAsync(id, "F-01", new { accion = "Editar", nombre = "Iniciar sesión con correo", descripcion = "Acceso sintético." });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var e = await EvaluacionAsync(id);
        var f = e["funciones"]!.AsArray().Single()!;
        Assert.Equal(("F-01", "Confirmada", "Iniciar sesión con correo"),
            (f["id"]!.GetValue<string>(), f["estado"]!.GetValue<string>(), f["nombre"]!.GetValue<string>()));
        Assert.Equal(3, e["respuestas"]!.AsArray().Count);
        Assert.Equal(pendientesAntes, (await PendientesAsync(id))["total"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Nombre_vacio_o_solo_espacios_responde_400_en_nombre(string nombre)
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");

        var r = await EditarAsync(id, "F-01", new { accion = "Editar", nombre });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Contains("obligatorio", (await r.LeerObjetoAsync())["errors"]!["nombre"]![0]!.GetValue<string>());
        Assert.Equal("Función sintética F-01", (await EvaluacionAsync(id))["funciones"]![0]!["nombre"]!.GetValue<string>());
    }

    [Fact]
    public async Task Nombre_de_mas_de_80_o_descripcion_de_mas_de_300_responden_400()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");

        var r = await EditarAsync(id, "F-01", new { accion = "Editar", nombre = new string('n', 81), descripcion = new string('d', 301) });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errores = (await r.LeerObjetoAsync())["errors"]!.AsObject();
        Assert.True(errores.ContainsKey("nombre") && errores.ContainsKey("descripcion"));
    }

    [Fact]
    public async Task Descartar_una_confirmada_saca_sus_pares_sin_borrar_respuestas_y_al_reconfirmar_vuelven()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");
        await _c.AgregarFuncionAsync(id, "F-01");
        var criterios = await _c.CriteriosAsync("A", "Visual");
        (await _c.ResponderAsync(id, new { funcionId = "F-01", criterioId = criterios[0], valor = "NoCumple" })).EnsureSuccessStatusCode();
        var pendientes = (await PendientesAsync(id))["total"]!.GetValue<int>();

        (await EditarAsync(id, "F-01", new { accion = "Descartar" })).EnsureSuccessStatusCode();
        Assert.Equal(0, (await PendientesAsync(id))["total"]!.GetValue<int>());
        Assert.Single((await EvaluacionAsync(id))["respuestas"]!.AsArray());

        // Una descartada también se puede editar; sigue descartada.
        var editada = await (await EditarAsync(id, "F-01", new { accion = "Editar", nombre = "Nombre corregido" })).LeerObjetoAsync();
        Assert.Equal("Descartada", editada["estado"]!.GetValue<string>());

        (await EditarAsync(id, "F-01", new { accion = "Confirmar" })).EnsureSuccessStatusCode();
        Assert.Equal(pendientes, (await PendientesAsync(id))["total"]!.GetValue<int>());
        Assert.Equal("NoCumple", (await EvaluacionAsync(id))["respuestas"]![0]!["valor"]!.GetValue<string>());
    }
}
