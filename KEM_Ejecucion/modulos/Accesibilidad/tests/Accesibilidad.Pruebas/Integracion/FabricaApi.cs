using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>API en memoria con una base SQLite temporal propia (se borra al terminar).</summary>
public sealed class FabricaApi : WebApplicationFactory<Program>
{
    private readonly string _rutaBd = Path.Combine(Path.GetTempPath(), $"accesibilidad_pruebas_{Guid.NewGuid():N}.db");

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Accesibilidad", $"Data Source={_rutaBd}");
        builder.UseSetting("BaseDatos:Proveedor", "Sqlite");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        try { File.Delete(_rutaBd); } catch (IOException) { /* el SO lo limpiará */ }
    }
}

/// <summary>Atajos HTTP para las pruebas. Todos los datos que envían son sintéticos.</summary>
public static class ClienteApi
{
    /// <summary>
    /// Etiqueta del selector que evalúa cada nivel WCAG. Las pruebas razonan en A/AA/AAA; la API recibe la etiqueta
    /// (A → Medio, AA → Alto, AAA → MuyAlto). Una etiqueta (p. ej. "Basico") se envía tal cual.
    /// </summary>
    public static string ObjetivoDe(string nivel) => nivel switch
    {
        "A" => "Medio",
        "AA" => "Alto",
        "AAA" => "MuyAlto",
        _ => nivel,
    };

    public static async Task<Guid> CrearEvaluacionAsync(this HttpClient c, string nivel, params string[] perfiles)
    {
        var r = await c.PostAsJsonAsync("/evaluaciones", new
        {
            sistema = "Sistema sintético",
            urlAmbiente = "https://sintetico.invalid",
            nivelObjetivo = ObjetivoDe(nivel),
            perfilesEvaluados = perfiles,
        });
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<JsonObject>())!["id"]!.GetValue<Guid>();
    }

    /// <summary>Agrega y confirma una función: solo las confirmadas entran en la matriz y en el cálculo (F).</summary>
    public static async Task AgregarFuncionAsync(this HttpClient c, Guid id, string funcionId, bool confirmar = true)
    {
        var r = await c.PostAsJsonAsync($"/evaluaciones/{id}/funciones", new { id = funcionId, nombre = $"Función sintética {funcionId}" });
        r.EnsureSuccessStatusCode();
        if (confirmar)
            (await c.PatchAsJsonAsync($"/evaluaciones/{id}/funciones/{funcionId}", new { accion = "Confirmar" })).EnsureSuccessStatusCode();
    }

    public static Task<HttpResponseMessage> ResponderAsync(this HttpClient c, Guid id, params object[] respuestas) =>
        c.PutAsJsonAsync($"/evaluaciones/{id}/respuestas", new { respuestas });

    public static async Task<List<string>> CriteriosAsync(this HttpClient c, string nivel, string perfil)
    {
        var lista = await c.GetFromJsonAsync<JsonArray>($"/catalogo/criterios?nivel={nivel}&perfil={perfil}");
        return lista!.Select(x => x!["id"]!.GetValue<string>()).ToList();
    }

    public static async Task<JsonObject> LeerObjetoAsync(this HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonObject>())!;
}
