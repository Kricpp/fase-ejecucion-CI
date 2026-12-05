using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Accesibilidad.Api.Configuracion;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>
/// GET /api/diagnostico/extractor-llm. Las claves de estas pruebas son sintéticas (no válidas en Groq) y se inyectan
/// en memoria con la mayor precedencia, así que no dependen de los user-secrets ni de las variables del equipo.
/// </summary>
public class DiagnosticoPruebas : IClassFixture<FabricaApi>
{
    private const string Ruta = "/api/diagnostico/extractor-llm";
    private readonly FabricaApi _fabrica;

    public DiagnosticoPruebas(FabricaApi fabrica) => _fabrica = fabrica;

    private HttpClient Cliente(string entorno, string? clave) =>
        _fabrica.WithWebHostBuilder(b =>
        {
            b.UseEnvironment(entorno);
            b.ConfigureAppConfiguration((_, c) =>
                c.AddInMemoryCollection(new Dictionary<string, string?> { ["GROQ_API_KEY"] = clave }));
        }).CreateClient();

    [Fact]
    public async Task P25_Diagnostico_sin_clave_responde_claveConfigurada_false_en_Development()
    {
        var r = await Cliente("Development", "").GetAsync(Ruta);

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await r.LeerObjetoAsync();
        Assert.False(json["claveConfigurada"]!.GetValue<bool>());
        Assert.Equal(0, json["longitudClave"]!.GetValue<int>());
        Assert.Null(json["prefijoClave"]);
        Assert.Equal("NoConfigurada", json["origenProbable"]!.GetValue<string>());
        Assert.Equal("Groq", json["proveedor"]!.GetValue<string>());
        Assert.False(string.IsNullOrWhiteSpace(json["modelo"]!.GetValue<string>())); // el que diga appsettings.json
    }

    [Fact]
    public async Task P26_Diagnostico_con_clave_de_prueba_responde_prefijo_y_longitud_sin_filtrar_la_clave()
    {
        const string resto = "SINTETICA_no_valida_en_groq_0123456789abcdefghijklmn"; // 52 caracteres
        const string clave = "gsk_" + resto;
        Assert.Equal(56, clave.Length);

        var r = await Cliente("Development", clave).GetAsync(Ruta);

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var cuerpo = await r.Content.ReadAsStringAsync();
        Assert.DoesNotContain(clave, cuerpo);
        Assert.DoesNotContain(resto[..8], cuerpo);
        foreach (var (nombre, valor) in r.Headers.Concat(r.Content.Headers))
            Assert.DoesNotContain(valor, v => v.Contains(resto[..8]));

        var json = JsonNode.Parse(cuerpo)!.AsObject();
        Assert.True(json["claveConfigurada"]!.GetValue<bool>());
        Assert.Equal(56, json["longitudClave"]!.GetValue<int>());
        Assert.Equal("gsk_", json["prefijoClave"]!.GetValue<string>());
        Assert.Equal("Otro", json["origenProbable"]!.GetValue<string>()); // proveedor en memoria de la prueba
    }

    [Fact]
    public async Task P27_Diagnostico_responde_404_en_Production()
    {
        var r = await Cliente("Production", "gsk_SINTETICA_no_valida_en_groq").GetAsync(Ruta);

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.DoesNotContain("gsk_", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Diagnostico_aparece_en_Swagger_bajo_el_grupo_Diagnostico()
    {
        var doc = await Cliente("Development", "").GetFromJsonAsync<JsonObject>("/swagger/v1/swagger.json");

        var operacion = doc!["paths"]![Ruta]!["get"]!;
        Assert.Contains("Diagnóstico", operacion["tags"]!.AsArray().Select(t => t!.GetValue<string>()));
    }

    [Fact]
    public async Task Clave_corta_no_devuelve_prefijo()
    {
        var json = await (await Cliente("Development", "abc12").GetAsync(Ruta)).LeerObjetoAsync();

        Assert.True(json["claveConfigurada"]!.GetValue<bool>());
        Assert.Equal(5, json["longitudClave"]!.GetValue<int>());
        Assert.Null(json["prefijoClave"]);
    }

    [Fact]
    public void OrigenProbable_es_la_fuente_de_mayor_precedencia_que_define_la_clave()
    {
        var dir = Directory.CreateTempSubdirectory("diag_clave_").FullName;
        var prefijo = $"PRUEBA_{Guid.NewGuid():N}_";
        try
        {
            File.WriteAllText(Path.Combine(dir, "appsettings.json"), """{ "GROQ_API_KEY": "gsk_SINTETICA_appsettings" }""");
            File.WriteAllText(Path.Combine(dir, "secrets.json"), """{ "GROQ_API_KEY": "gsk_SINTETICA_secrets" }""");

            IConfigurationBuilder Base() => new ConfigurationBuilder().AddJsonFile(Path.Combine(dir, "appsettings.json"));

            Assert.Equal("AppSettings", DiagnosticoClaveLlm.OrigenProbable(Base().Build()));

            var conSecretos = Base().AddJsonFile(Path.Combine(dir, "secrets.json"));
            Assert.Equal("UserSecrets", DiagnosticoClaveLlm.OrigenProbable(conSecretos.Build()));

            Environment.SetEnvironmentVariable(prefijo + "GROQ_API_KEY", "gsk_SINTETICA_entorno");
            conSecretos.AddEnvironmentVariables(prefijo);
            Assert.Equal("EnvironmentVariables", DiagnosticoClaveLlm.OrigenProbable(conSecretos.Build()));

            conSecretos.AddCommandLine(new[] { "--GROQ_API_KEY=gsk_SINTETICA_cli" });
            Assert.Equal("CommandLine", DiagnosticoClaveLlm.OrigenProbable(conSecretos.Build()));

            Assert.Equal("NoConfigurada", DiagnosticoClaveLlm.OrigenProbable(new ConfigurationBuilder().Build()));
        }
        finally
        {
            Environment.SetEnvironmentVariable(prefijo + "GROQ_API_KEY", null);
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void UserSecrets_en_Development_quedan_entre_appsettings_y_variables_de_entorno()
    {
        // Con un nombre de aplicación sin UserSecretsId, CreateBuilder no los agrega: los inserta el método propio.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Development",
            ApplicationName = "Ensamblado.Inexistente.Pruebas",
        });
        builder.AgregarUserSecretsEnDesarrollo();
        var fuentes = ((IConfigurationBuilder)builder.Configuration).Sources.ToList();

        var secretos = fuentes.FindIndex(s => s is JsonConfigurationSource { Path: "secrets.json" });
        var appSettingsDev = fuentes.FindIndex(s => s is JsonConfigurationSource { Path: "appsettings.Development.json" });
        var entorno = fuentes.FindLastIndex(s => s is EnvironmentVariablesConfigurationSource);
        Assert.True(secretos > appSettingsDev && secretos < entorno, $"secrets={secretos}, appsettings.Dev={appSettingsDev}, env={entorno}");

        // Llamarlo otra vez (o cuando CreateBuilder ya los cargó) no duplica la fuente.
        builder.AgregarUserSecretsEnDesarrollo();
        Assert.Single(((IConfigurationBuilder)builder.Configuration).Sources, s => s is JsonConfigurationSource { Path: "secrets.json" });
    }
}
