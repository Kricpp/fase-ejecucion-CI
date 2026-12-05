using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>GET /catalogo/criterios-por-perfil: criterios que se aplicarán por perfil según el nivel objetivo.</summary>
public class CriteriosPorPerfilPruebas : IClassFixture<FabricaApi>
{
    private readonly HttpClient _c;

    public CriteriosPorPerfilPruebas(FabricaApi fabrica) => _c = fabrica.CreateClient();

    private async Task<JsonArray> ConteoAsync() => (await _c.GetFromJsonAsync<JsonArray>("/catalogo/criterios-por-perfil"))!;

    private static int Contar(JsonArray conteo, string objetivo, string perfil) =>
        conteo.Single(o => o!["objetivo"]!.GetValue<string>() == objetivo)!["perfiles"]!.AsArray()
            .Single(p => p!["perfil"]!.GetValue<string>() == perfil)!["criterios"]!.GetValue<int>();

    [Fact]
    public async Task Devuelve_las_cuatro_etiquetas_con_su_nivel_y_los_cuatro_perfiles()
    {
        var conteo = await ConteoAsync();

        Assert.Equal(["MuyAlto", "Alto", "Medio", "Basico"], conteo.Select(o => o!["objetivo"]!.GetValue<string>()));
        Assert.Equal(["AAA", "AA", "A", "A"], conteo.Select(o => o!["nivelWcag"]!.GetValue<string>()));
        Assert.All(conteo, o => Assert.Equal(["Visual", "Fisica", "AuditivaHabla", "Cognitiva"],
            o!["perfiles"]!.AsArray().Select(p => p!["perfil"]!.GetValue<string>())));
    }

    [Theory]
    [InlineData("Visual")]
    [InlineData("Fisica")]
    [InlineData("AuditivaHabla")]
    [InlineData("Cognitiva")]
    public async Task Coincide_con_el_catalogo_filtrado_por_perfil_y_nivel_acumulado(string perfil)
    {
        var conteo = await ConteoAsync();
        var a = (await _c.CriteriosAsync("A", perfil)).Count;
        var aa = (await _c.CriteriosAsync("AA", perfil)).Count;
        var aaa = (await _c.CriteriosAsync("AAA", perfil)).Count;

        Assert.Equal(a, Contar(conteo, "Basico", perfil));
        Assert.Equal(a, Contar(conteo, "Medio", perfil));
        Assert.Equal(a + aa, Contar(conteo, "Alto", perfil));
        Assert.Equal(a + aa + aaa, Contar(conteo, "MuyAlto", perfil));
        Assert.True(a > 0);
    }

    [Fact]
    public async Task La_matriz_pide_exactamente_los_criterios_del_conteo_para_los_perfiles_elegidos()
    {
        var conteo = await ConteoAsync();
        var id = await _c.CrearEvaluacionAsync("AA", "Visual", "Cognitiva"); // Alto
        await _c.AgregarFuncionAsync(id, "F-01");

        var pendientes = await _c.GetFromJsonAsync<JsonObject>($"/evaluaciones/{id}/pendientes");

        // Un criterio de los dos perfiles cuenta una vez: la matriz es la unión, no la suma.
        var visual = (await _c.CriteriosAsync("A", "Visual")).Concat(await _c.CriteriosAsync("AA", "Visual"));
        var cognitiva = (await _c.CriteriosAsync("A", "Cognitiva")).Concat(await _c.CriteriosAsync("AA", "Cognitiva"));
        Assert.Equal(visual.Count(), Contar(conteo, "Alto", "Visual"));
        Assert.Equal(visual.Union(cognitiva).Count(), pendientes!["total"]!.GetValue<int>());
        Assert.DoesNotContain(pendientes["pendientes"]!.AsArray(),
            p => p!["perfilesEvaluadosDelCriterio"]!.AsArray().Any(x => x!.GetValue<string>() is "Fisica" or "AuditivaHabla"));
    }
}
