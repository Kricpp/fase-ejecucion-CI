using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Infraestructura.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>
/// Objetivo declarado (selector de cuatro etiquetas) y credenciales cifradas del ambiente de prueba.
/// Todas las credenciales son sintéticas.
/// </summary>
public class ObjetivoYCredencialesPruebas : IClassFixture<FabricaApi>
{
    private const string ContrasenaSintetica = "Clave-Sintetica-9f3b!";
    private const string UsuarioSintetico = "usuario.sintetico";

    private readonly FabricaApi _fabrica;
    private readonly HttpClient _c;

    public ObjetivoYCredencialesPruebas(FabricaApi fabrica)
    {
        _fabrica = fabrica;
        _c = fabrica.CreateClient();
    }

    private static object Solicitud(string objetivo, string[] perfiles, string? url = null, string? usuario = null, string? contrasena = null) => new
    {
        sistema = "Sistema sintético",
        urlAmbiente = url,
        usuarioAmbientePrueba = usuario,
        contrasenaAmbientePrueba = contrasena,
        nivelObjetivo = objetivo,
        perfilesEvaluados = perfiles,
    };

    private async Task<Guid> CrearAsync(HttpClient c, object solicitud)
    {
        var r = await c.PostAsJsonAsync("/evaluaciones", solicitud);
        Assert.True(r.StatusCode == HttpStatusCode.Created, await r.Content.ReadAsStringAsync());
        return (await r.LeerObjetoAsync())["id"]!.GetValue<Guid>();
    }

    private T EnBase<T>(Func<AccesibilidadDbContext, IServiceProvider, T> consulta)
    {
        using var scope = _fabrica.Services.CreateScope();
        return consulta(scope.ServiceProvider.GetRequiredService<AccesibilidadDbContext>(), scope.ServiceProvider);
    }

    // ---------- Objetivo declarado ----------

    [Fact]
    public async Task Objetivo_Basico_se_persiste_con_NivelObjetivo_A_y_ObjetivoDeclarado_Basico()
    {
        var id = await CrearAsync(_c, Solicitud("Basico", ["Visual"]));

        var e = EnBase((db, _) => db.Evaluaciones.AsNoTracking().Single(x => x.Id == id));
        Assert.Equal("A", e.NivelObjetivo.ToString());
        Assert.Equal("Basico", e.ObjetivoDeclarado);

        var dto = await (await _c.GetAsync($"/evaluaciones/{id}")).LeerObjetoAsync();
        Assert.Equal("A", dto["nivelObjetivo"]!.GetValue<string>());
        Assert.Equal("Basico", dto["objetivoDeclarado"]!.GetValue<string>());
    }

    [Fact]
    public async Task Objetivo_MuyAlto_con_dos_perfiles_se_persiste_con_AAA_y_MuyAlto()
    {
        var id = await CrearAsync(_c, Solicitud("MuyAlto", ["Visual", "Cognitiva"]));

        var e = EnBase((db, _) => db.Evaluaciones.AsNoTracking().Single(x => x.Id == id));
        Assert.Equal("AAA", e.NivelObjetivo.ToString());
        Assert.Equal("MuyAlto", e.ObjetivoDeclarado);
        Assert.Equal(["Visual", "Cognitiva"], e.PerfilesEvaluados.Select(p => p.ToString()));
    }

    [Fact]
    public async Task Crear_sin_fecha_ni_evaluador_pone_fecha_del_servidor_y_Anonimo()
    {
        var antes = DateTime.UtcNow.AddMinutes(-1);
        var id = await CrearAsync(_c, Solicitud("Alto", ["Fisica"]));

        var dto = await (await _c.GetAsync($"/evaluaciones/{id}")).LeerObjetoAsync();
        Assert.Equal("Anónimo", dto["evaluador"]!.GetValue<string>());
        Assert.Equal("", dto["documentoOrigen"]!.GetValue<string>());
        Assert.True(dto["fecha"]!.GetValue<DateTime>().ToUniversalTime() >= antes);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("AAA")]
    [InlineData("Otro")]
    public async Task Nivel_tecnico_o_desconocido_responde_400_en_nivelObjetivo(string objetivo)
    {
        var r = await _c.PostAsJsonAsync("/evaluaciones", Solicitud(objetivo, ["Visual"]));

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var errores = (await r.LeerObjetoAsync())["errors"]!.AsObject();
        Assert.Contains("MuyAlto, Alto, Medio, Basico", errores["nivelObjetivo"]![0]!.GetValue<string>());
    }

    // ---------- Objetivo declarado vs. resultado ----------

    /// <summary>Perfil Visual, una función, todos los criterios A respondidos: Cumple, o NoCumple el primero.</summary>
    private async Task<Guid> EvaluacionVisualNivelAAsync(string objetivo, bool falloA)
    {
        var id = await CrearAsync(_c, Solicitud(objetivo, ["Visual"]));
        await _c.AgregarFuncionAsync(id, "F-01");
        var criterios = await _c.CriteriosAsync("A", "Visual");
        (await _c.ResponderAsync(id, criterios.Select((c, i) => (object)new
        {
            funcionId = "F-01",
            criterioId = c,
            valor = falloA && i == 0 ? "NoCumple" : "Cumple",
        }).ToArray())).EnsureSuccessStatusCode();
        return id;
    }

    [Fact]
    public async Task Reporte_objetivo_Basico_con_resultado_Medio_dice_que_supero_el_objetivo()
    {
        var id = await EvaluacionVisualNivelAAsync("Basico", falloA: false);

        var reporte = await (await _c.GetAsync($"/evaluaciones/{id}/reporte")).LeerObjetoAsync();

        Assert.Equal("Basico", reporte["evaluacion"]!["objetivoDeclarado"]!.GetValue<string>());
        Assert.Equal("A", reporte["evaluacion"]!["nivelObjetivoWcag"]!.GetValue<string>());
        var esperado = JsonNode.Parse("""
            { "objetivoDeclarado": "Basico", "nivelObjetivoWcag": "A", "rangoResultado": "Medio", "rangoEtiqueta": "Medio",
              "nota": "Resultado superó el objetivo declarado" }
            """);
        var comparacion = reporte["perfiles"]![0]!["comparacionObjetivo"];
        Assert.True(JsonNode.DeepEquals(esperado, comparacion), comparacion?.ToJsonString());
    }

    [Fact]
    public async Task Reporte_objetivo_Medio_con_resultado_Basico_dice_que_no_alcanzo_el_objetivo()
    {
        var id = await EvaluacionVisualNivelAAsync("Medio", falloA: true);

        var reporte = await (await _c.GetAsync($"/evaluaciones/{id}/reporte")).LeerObjetoAsync();
        var comparacion = reporte["perfiles"]![0]!["comparacionObjetivo"]!;

        Assert.Equal("Basico", comparacion["rangoResultado"]!.GetValue<string>());
        Assert.Equal("Básico", comparacion["rangoEtiqueta"]!.GetValue<string>());
        Assert.Equal("Resultado no alcanzó el objetivo declarado", comparacion["nota"]!.GetValue<string>());
    }

    [Fact]
    public async Task Resultados_incluyen_objetivo_declarado_y_la_comparacion_por_perfil_sin_cambiar_el_rango()
    {
        var id = await EvaluacionVisualNivelAAsync("Medio", falloA: false);

        var m = await (await _c.GetAsync($"/evaluaciones/{id}/resultados")).LeerObjetoAsync();
        var perfil = m["perfiles"]![0]!;

        Assert.Equal("Medio", m["objetivoDeclarado"]!.GetValue<string>());
        Assert.Equal("Medio", perfil["rango"]!.GetValue<string>());
        Assert.Equal("Medio", perfil["comparacionObjetivo"]!["rangoResultado"]!.GetValue<string>());
        Assert.Null(perfil["comparacionObjetivo"]!["nota"]); // coincide: sin nota
    }

    // ---------- Credenciales del ambiente ----------

    [Fact]
    public async Task Credenciales_se_guardan_cifradas_y_el_GET_no_devuelve_la_contrasena()
    {
        var id = await CrearAsync(_c, Solicitud("Medio", ["Visual"], "https://sintetico.invalid", UsuarioSintetico, ContrasenaSintetica));

        var (usuario, cifrada, descifrada) = EnBase((db, sp) =>
        {
            var e = db.Evaluaciones.AsNoTracking().Single(x => x.Id == id);
            return (e.UsuarioAmbientePrueba, e.ContrasenaAmbientePruebaCifrada,
                sp.GetRequiredService<IProtectorCredenciales>().Desproteger(e.ContrasenaAmbientePruebaCifrada!));
        });
        Assert.Equal(UsuarioSintetico, usuario);
        Assert.NotNull(cifrada);
        Assert.DoesNotContain(ContrasenaSintetica, cifrada);
        Assert.Equal(ContrasenaSintetica, descifrada);

        var r = await _c.GetAsync($"/evaluaciones/{id}");
        var cuerpo = await r.Content.ReadAsStringAsync();
        var cabeceras = string.Join("\n", r.Headers.Concat(r.Content.Headers).Select(h => $"{h.Key}: {string.Join(",", h.Value)}"));
        Assert.DoesNotContain(ContrasenaSintetica, cuerpo);
        Assert.DoesNotContain(cifrada, cuerpo);
        Assert.DoesNotContain(ContrasenaSintetica, cabeceras);
        Assert.DoesNotContain("contrasenaAmbientePrueba", cuerpo, StringComparison.OrdinalIgnoreCase);
        var credenciales = JsonNode.Parse(cuerpo)!["credencialesAmbiente"]!;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{ "tieneUsuario": true, "tieneContrasena": true }"""), credenciales));
    }

    [Fact]
    public async Task Sin_credenciales_el_GET_las_marca_como_ausentes()
    {
        var id = await CrearAsync(_c, Solicitud("Medio", ["Visual"], "https://sintetico.invalid"));

        var dto = await (await _c.GetAsync($"/evaluaciones/{id}")).LeerObjetoAsync();

        Assert.False(dto["credencialesAmbiente"]!["tieneUsuario"]!.GetValue<bool>());
        Assert.False(dto["credencialesAmbiente"]!["tieneContrasena"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Credenciales_sin_URL_responden_400_sin_repetir_la_contrasena()
    {
        var r = await _c.PostAsJsonAsync("/evaluaciones", Solicitud("Medio", ["Visual"], null, UsuarioSintetico, ContrasenaSintetica));

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var cuerpo = await r.Content.ReadAsStringAsync();
        Assert.Contains("urlAmbiente", cuerpo);
        Assert.DoesNotContain(ContrasenaSintetica, cuerpo);
    }

    [Fact]
    public async Task Los_logs_no_contienen_la_contrasena()
    {
        var colector = new ColectorLogs();
        var c = _fabrica.WithWebHostBuilder(b => b.ConfigureLogging(l => l.SetMinimumLevel(LogLevel.Trace).AddProvider(colector)))
            .CreateClient();

        var id = await CrearAsync(c, Solicitud("Alto", ["Visual"], "https://sintetico.invalid", UsuarioSintetico, ContrasenaSintetica));
        await c.GetAsync($"/evaluaciones/{id}");
        await c.PostAsJsonAsync("/evaluaciones", Solicitud("Otro", ["Visual"], "https://sintetico.invalid", UsuarioSintetico, ContrasenaSintetica));

        Assert.Contains(colector.Mensajes, m => m.Contains(id.ToString()) && m.Contains("contraseña del ambiente: True"));
        Assert.DoesNotContain(colector.Mensajes, m => m.Contains(ContrasenaSintetica));
    }

    // ---------- Endpoint interno de diagnóstico ----------

    [Fact]
    public async Task Diagnostico_de_credenciales_fuera_de_Development_responde_404()
    {
        var id = await CrearAsync(_c, Solicitud("Medio", ["Visual"], "https://sintetico.invalid", UsuarioSintetico, ContrasenaSintetica));

        var r = await _c.GetAsync($"/evaluaciones/{id}/credenciales-ambiente"); // la fábrica usa "Testing"

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Diagnostico_de_credenciales_en_Development_descifra_sin_devolver_la_contrasena_y_registra_el_acceso()
    {
        var colector = new ColectorLogs();
        var c = _fabrica.WithWebHostBuilder(b => b.UseEnvironment("Development").ConfigureLogging(l => l.AddProvider(colector)))
            .CreateClient();
        var id = await CrearAsync(c, Solicitud("Medio", ["Visual"], "https://sintetico.invalid", UsuarioSintetico, ContrasenaSintetica));

        var r = await c.GetAsync($"/evaluaciones/{id}/credenciales-ambiente");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var cuerpo = await r.Content.ReadAsStringAsync();
        Assert.DoesNotContain(ContrasenaSintetica, cuerpo);
        var json = JsonNode.Parse(cuerpo)!;
        Assert.Equal(UsuarioSintetico, json["usuarioAmbientePrueba"]!.GetValue<string>());
        Assert.True(json["descifradoCorrecto"]!.GetValue<bool>());
        Assert.Equal(ContrasenaSintetica.Length, json["longitudContrasena"]!.GetValue<int>());
        Assert.Contains(colector.Mensajes, m => m.Contains("diagnóstico de credenciales") && m.Contains(id.ToString()));
        Assert.DoesNotContain(colector.Mensajes, m => m.Contains(ContrasenaSintetica));
    }

    /// <summary>ILogger falso: guarda cada mensaje formateado y el texto de las excepciones.</summary>
    private sealed class ColectorLogs : ILoggerProvider
    {
        public readonly ConcurrentQueue<string> Mensajes = new();

        public ILogger CreateLogger(string categoria) => new Registro(this);

        public void Dispose() { }

        private sealed class Registro(ColectorLogs colector) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                colector.Mensajes.Enqueue(formatter(state, exception) + (exception is null ? "" : "\n" + exception));
        }
    }
}
