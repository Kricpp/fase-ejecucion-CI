using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KEM.Aplicacion.Puertos;

namespace KEM.Infraestructura.Modulos;

// Incremento 9 · Adaptadores HTTP hacia los módulos integrados (modulos/Accesibilidad y modulos/ProteccionErrores).
// Solo se consumen endpoints que NO modifican resultados: crear evaluación y leer resultados/reporte.
// Sin dependencias nuevas: HttpClient y System.Net.Http.Json vienen con el framework compartido de .NET.

/// <summary>Sección «Modulos» de la configuración de KEM.Api. Una URL vacía = módulo no configurado.</summary>
public sealed class OpcionesModulosIntegrados
{
    /// <summary>API del módulo Accesibilidad (p. ej. http://localhost:5062).</summary>
    public string AccesibilidadUrlApi { get; set; } = "";
    /// <summary>Web del módulo Accesibilidad (p. ej. http://localhost:5080); base de los enlaces /evaluaciones/{id}.</summary>
    public string AccesibilidadUrlWeb { get; set; } = "";
    /// <summary>Aplicación Protección contra errores (API y web en el mismo origen, p. ej. http://localhost:5070).</summary>
    public string ProteccionErroresUrl { get; set; } = "";
    public int TiempoEsperaSegundos { get; set; } = 10;
}

internal static class Http
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static HttpClient Crear(string urlBase, int segundos) => new()
    {
        BaseAddress = new Uri(urlBase.TrimEnd('/') + "/"),
        Timeout = TimeSpan.FromSeconds(segundos <= 0 ? 10 : segundos)
    };

    public static string Combinar(string urlBase, string ruta) => urlBase.TrimEnd('/') + ruta;

    /// <summary>Ejecuta la llamada y traduce fallos de red/tiempo agotado/JSON en <see cref="ModuloNoDisponible"/>.</summary>
    public static async Task<T> Llamar<T>(string modulo, Func<Task<T>> accion, CancellationToken ct)
    {
        try
        {
            return await accion();
        }
        catch (ModuloNoDisponible) { throw; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException
                                       or InvalidOperationException)
        {
            throw new ModuloNoDisponible(modulo, "no respondió correctamente.", ex);
        }
    }

    public static void Exigir(string modulo, HttpResponseMessage r)
    {
        if (!r.IsSuccessStatusCode)
            throw new ModuloNoDisponible(modulo, $"respondió HTTP {(int)r.StatusCode}.");
    }
}

public sealed class ModuloAccesibilidadHttp : IModuloAccesibilidad, IDisposable
{
    private const string Nombre = "Accesibilidad";
    private readonly HttpClient? _http;
    private readonly string _urlWeb;

    public ModuloAccesibilidadHttp(OpcionesModulosIntegrados opciones)
    {
        _urlWeb = opciones.AccesibilidadUrlWeb?.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(opciones.AccesibilidadUrlApi))
            _http = Http.Crear(opciones.AccesibilidadUrlApi.Trim(), opciones.TiempoEsperaSegundos);
    }

    public bool Configurado => _http is not null;

    public Task<string> CrearEvaluacionAsync(string sistema, string nivelObjetivo, IReadOnlyList<string> perfiles, CancellationToken ct) =>
        Http.Llamar(Nombre, async () =>
        {
            var http = _http ?? throw new ModuloNoDisponible(Nombre, "no está configurado.");
            using var r = await http.PostAsJsonAsync("evaluaciones",
                new { sistema, nivelObjetivo, perfilesEvaluados = perfiles }, Http.Json, ct);
            if (r.StatusCode == HttpStatusCode.BadRequest)
                throw new ModuloNoDisponible(Nombre, "rechazó los datos de la evaluación (revisa nivel objetivo y perfiles).");
            Http.Exigir(Nombre, r);
            var creada = await r.Content.ReadFromJsonAsync<EvaluacionCreada>(Http.Json, ct);
            return creada is { Id: var id } && id != Guid.Empty
                ? id.ToString()
                : throw new ModuloNoDisponible(Nombre, "no devolvió el identificador de la evaluación.");
        }, ct);

    public Task<ResultadoModuloAccesibilidad?> ObtenerResultadoAsync(string evaluacionId, CancellationToken ct) =>
        Http.Llamar(Nombre, async () =>
        {
            var http = _http ?? throw new ModuloNoDisponible(Nombre, "no está configurado.");
            if (!Guid.TryParse(evaluacionId, out var id))
                throw new ModuloNoDisponible(Nombre, "el identificador vinculado no es válido.");
            using var r = await http.GetAsync($"evaluaciones/{id}/resultados", ct);
            // 422 = respuestas pendientes: aún no hay resultado.
            if (r.StatusCode == HttpStatusCode.UnprocessableEntity) return null;
            Http.Exigir(Nombre, r);
            var res = await r.Content.ReadFromJsonAsync<ResultadosAccesibilidad>(Http.Json, ct)
                      ?? throw new ModuloNoDisponible(Nombre, "devolvió una respuesta vacía.");
            return (ResultadoModuloAccesibilidad?)new ResultadoModuloAccesibilidad(
                res.X21, res.Idiomas?.Implementados ?? 0, res.Idiomas?.Requeridos ?? 0, res.Idiomas?.X22,
                "Promedio de los perfiles evaluados");
        }, ct);

    public string? UrlEvaluacion(string evaluacionId) =>
        string.IsNullOrWhiteSpace(_urlWeb) ? null : Http.Combinar(_urlWeb, $"/evaluaciones/{Uri.EscapeDataString(evaluacionId)}");

    public void Dispose() => _http?.Dispose();

    private sealed record EvaluacionCreada(Guid Id);
    private sealed record IdiomasAccesibilidad(int Requeridos, int Implementados, double? X22);
    private sealed record ResultadosAccesibilidad(double? X21, IdiomasAccesibilidad? Idiomas);
}

public sealed class ModuloProteccionErroresHttp : IModuloProteccionErrores, IDisposable
{
    private const string Nombre = "Protección contra errores";
    private readonly HttpClient? _http;
    private readonly string _url;

    public ModuloProteccionErroresHttp(OpcionesModulosIntegrados opciones)
    {
        _url = opciones.ProteccionErroresUrl?.Trim() ?? "";
        if (!string.IsNullOrWhiteSpace(_url))
            _http = Http.Crear(_url, opciones.TiempoEsperaSegundos);
    }

    public bool Configurado => _http is not null;

    public Task<string> CrearEvaluacionAsync(string nombre, string? evaluador, CancellationToken ct) =>
        Http.Llamar(Nombre, async () =>
        {
            var http = _http ?? throw new ModuloNoDisponible(Nombre, "no está configurado.");
            using var r = await http.PostAsJsonAsync("api/evaluaciones", new { nombre, version = (string?)null, evaluador }, Http.Json, ct);
            Http.Exigir(Nombre, r);
            var creada = await r.Content.ReadFromJsonAsync<EvaluacionCreada>(Http.Json, ct);
            return creada is { Id: > 0 } ? creada.Id.ToString() : throw new ModuloNoDisponible(Nombre, "no devolvió el identificador.");
        }, ct);

    /// <summary>Lee /reporte (solo lectura). Mientras el estado no sea «completada» no hay resultado (null).</summary>
    public Task<ResultadoModuloProteccion?> ObtenerResultadoAsync(string evaluacionId, CancellationToken ct) =>
        Http.Llamar(Nombre, async () =>
        {
            var http = _http ?? throw new ModuloNoDisponible(Nombre, "no está configurado.");
            if (!int.TryParse(evaluacionId, out var id) || id <= 0)
                throw new ModuloNoDisponible(Nombre, "el identificador vinculado no es válido.");
            using var r = await http.GetAsync($"api/evaluaciones/{id}/reporte", ct);
            Http.Exigir(Nombre, r);
            var rep = await r.Content.ReadFromJsonAsync<Reporte>(Http.Json, ct)
                      ?? throw new ModuloNoDisponible(Nombre, "devolvió una respuesta vacía.");
            if (!string.Equals(rep.Evaluacion?.Estado, "completada", StringComparison.Ordinal) || rep.Resultado is null)
                return null;
            var medidas = new[] { rep.Resultado.UEp1G, rep.Resultado.UEp2S, rep.Resultado.UEp3S }
                .Where(m => m is not null)
                .Select(m => new MedidaModuloProteccion(m!.Codigo, m.A, m.B, m.Valor))
                .ToList();
            return (ResultadoModuloProteccion?)new ResultadoModuloProteccion(medidas, rep.Resultado.NivelProteccion);
        }, ct);

    public string? UrlEvaluacion(string evaluacionId) =>
        string.IsNullOrWhiteSpace(_url) ? null : Http.Combinar(_url, $"/#/eval/{Uri.EscapeDataString(evaluacionId)}");

    public void Dispose() => _http?.Dispose();

    private sealed record EvaluacionCreada(int Id);
    private sealed record EstadoEvaluacion(string? Estado);
    private sealed record Medida(string Codigo, int A, int B, double? Valor);
    private sealed record Resultado(Medida? UEp1G, Medida? UEp2S, Medida? UEp3S, string? NivelProteccion);
    private sealed record Reporte(EstadoEvaluacion? Evaluacion, Resultado? Resultado);
}
