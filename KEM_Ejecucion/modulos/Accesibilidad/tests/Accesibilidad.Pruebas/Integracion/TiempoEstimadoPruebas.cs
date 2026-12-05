using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>GET /evaluaciones/{id}/tiempo-estimado (prueba piloto de accesibilidad, noviembre 2026).</summary>
public class TiempoEstimadoPruebas : IClassFixture<FabricaApi>
{
    private readonly FabricaApi _fabrica;
    private readonly HttpClient _c;

    public TiempoEstimadoPruebas(FabricaApi fabrica)
    {
        _fabrica = fabrica;
        _c = fabrica.CreateClient();
    }

    [Fact]
    public async Task Evaluacion_con_Visual_y_Cognitiva_AA_devuelve_total_y_desglose_por_tramos()
    {
        var id = await _c.CrearEvaluacionAsync("AA", "Visual", "Cognitiva");

        var r = await _c.GetAsync($"/evaluaciones/{id}/tiempo-estimado");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var esperado = JsonNode.Parse("""
            {
              "segundos": 900,
              "texto": "15 min",
              "fuente": "Prueba piloto de accesibilidad, noviembre 2026",
              "desglose": [
                { "perfil": "Visual", "segundosTotal": 570, "textoTotal": "9 min 30 seg",
                  "tramos": [ { "nivel": "A", "segundosIncremental": 330, "segundosAcumulado": 330, "textoIncremental": "5 min 30 seg" },
                              { "nivel": "AA", "segundosIncremental": 240, "segundosAcumulado": 570, "textoIncremental": "4 min" } ] },
                { "perfil": "Cognitiva", "segundosTotal": 330, "textoTotal": "5 min 30 seg",
                  "tramos": [ { "nivel": "A", "segundosIncremental": 180, "segundosAcumulado": 180, "textoIncremental": "3 min" },
                              { "nivel": "AA", "segundosIncremental": 150, "segundosAcumulado": 330, "textoIncremental": "2 min 30 seg" } ] }
              ]
            }
            """);
        Assert.True(JsonNode.DeepEquals(esperado, await r.LeerObjetoAsync()), await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AuditivaHabla_AA_informa_el_tramo_corto_exacto_y_sin_claves_en_minutos()
    {
        var id = await _c.CrearEvaluacionAsync("AA", "AuditivaHabla");

        var cuerpo = await (await _c.GetAsync($"/evaluaciones/{id}/tiempo-estimado")).Content.ReadAsStringAsync();
        var json = JsonNode.Parse(cuerpo)!;

        Assert.Equal(75, json["segundos"]!.GetValue<int>());
        Assert.Equal("1 min 15 seg", json["texto"]!.GetValue<string>());
        var tramos = json["desglose"]![0]!["tramos"]!.AsArray();
        Assert.Equal(["1 min", "15 seg"], tramos.Select(t => t!["textoIncremental"]!.GetValue<string>()));
        Assert.DoesNotContain("minutos", cuerpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Evaluacion_inexistente_responde_404()
    {
        var r = await _c.GetAsync($"/evaluaciones/{Guid.NewGuid()}/tiempo-estimado");

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Swagger_documenta_el_endpoint_con_200_y_404()
    {
        var swagger = _fabrica.WithWebHostBuilder(b => b.UseEnvironment("Development")).CreateClient(); // Swagger solo en Development
        var doc = await swagger.GetFromJsonAsync<JsonObject>("/swagger/v1/swagger.json");
        var op = doc!["paths"]!["/evaluaciones/{id}/tiempo-estimado"]!["get"]!.AsObject();

        Assert.True(op["responses"]!.AsObject().ContainsKey("200"));
        Assert.True(op["responses"]!.AsObject().ContainsKey("404"));
    }
}
