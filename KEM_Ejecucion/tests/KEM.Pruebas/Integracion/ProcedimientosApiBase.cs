using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;

namespace KEM.Pruebas.Integracion;

/// <summary>
/// Fábrica con recursos de demostración SINTÉTICOS por métrica (datos-demostracion/{MetricaId}/…) en una carpeta
/// temporal; se pueden reemplazar en caliente para probar la actualización explícita del alcance.
/// </summary>
public sealed class FabricaApiKemProcedimientos : FabricaApiKem
{
    public string Carpeta { get; } = Path.Combine(Path.GetTempPath(), $"kem-demo-proc-{Guid.NewGuid():N}");

    /// <summary>PNG mínimo (firma + IHDR) válido para la comprobación por contenido.</summary>
    public static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    protected override string? RutaDatosDemostracion => Carpeta;

    public void EscribirJson(string metrica, string archivo, object contenido)
    {
        Directory.CreateDirectory(Path.Combine(Carpeta, metrica));
        File.WriteAllText(Path.Combine(Carpeta, metrica, archivo), JsonSerializer.Serialize(contenido));
    }

    public void EscribirImagen(string metrica, string archivo, byte[]? contenido = null)
    {
        Directory.CreateDirectory(Path.Combine(Carpeta, metrica, "imagenes"));
        File.WriteAllBytes(Path.Combine(Carpeta, metrica, "imagenes", archivo), contenido ?? Png);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(Carpeta)) Directory.Delete(Carpeta, recursive: true);
    }
}

/// <summary>Utilidades HTTP comunes de las pruebas de procedimientos (incrementos 4–6).</summary>
public abstract class ProcedimientosApiBase(FabricaApiKemProcedimientos fabrica)
{
    protected static readonly JsonSerializerOptions Json = OpcionesJsonKem.Crear();
    protected readonly FabricaApiKemProcedimientos Fabrica = fabrica;
    protected readonly HttpClient Cliente = fabrica.CreateClient();
    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected static string R(Guid id, string metrica, string sufijo = "") => $"/api/v1/ejecuciones/{id}/metricas/{metrica}/procedimiento{sufijo}";

    protected async Task<Guid> CrearEjecucionAsync(CodigoSubcaracteristica[] subs, string[] metricas)
    {
        var r = await Cliente.PostAsJsonAsync("/api/v1/ejecuciones", new CrearEjecucionSolicitud("Producto sintético", null, null), Json, Ct);
        var e = (await r.Content.ReadFromJsonAsync<EjecucionDto>(Json, Ct))!;
        (await Cliente.PutAsJsonAsync($"/api/v1/ejecuciones/{e.Id}/seleccion", new GuardarSeleccionSolicitud(subs, metricas), Json, Ct))
            .EnsureSuccessStatusCode();
        return e.Id;
    }

    protected async Task<TDto> ObtenerAsync<TDto>(Guid id, string metrica) =>
        (await Cliente.GetFromJsonAsync<TDto>(R(id, metrica), Json, Ct))!;

    protected async Task<TDto> AccionAsync<TDto, TAccion>(Guid id, string metrica, TAccion accion)
    {
        var r = await Cliente.PostAsJsonAsync(R(id, metrica, "/acciones"), accion, Json, Ct);
        if (!r.IsSuccessStatusCode) Assert.Fail($"{accion} → {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync(Ct)}");
        return (await r.Content.ReadFromJsonAsync<TDto>(Json, Ct))!;
    }

    protected async Task<(HttpStatusCode Estado, string Detalle)> AccionFallidaAsync<TAccion>(Guid id, string metrica, TAccion accion)
    {
        var r = await Cliente.PostAsJsonAsync(R(id, metrica, "/acciones"), accion, Json, Ct);
        Assert.False(r.IsSuccessStatusCode, $"Se esperaba un error para {accion}");
        var problema = await r.Content.ReadFromJsonAsync<JsonElement>(Json, Ct);
        return (r.StatusCode, problema.TryGetProperty("detail", out var d) ? d.GetString() ?? "" : "");
    }

    protected async Task<HttpResponseMessage> AccionConImagenCrudaAsync<TAccion>(Guid id, string metrica, TAccion accion, byte[] contenido, string nombre)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(JsonSerializer.Serialize(accion, Json)), "accion");
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(archivo, "archivo", nombre);
        return await Cliente.PostAsync(R(id, metrica, "/acciones/imagen"), form, Ct);
    }

    protected async Task<TDto> AccionConImagenAsync<TDto, TAccion>(Guid id, string metrica, TAccion accion, byte[]? contenido = null, string nombre = "captura.png")
    {
        var r = await AccionConImagenCrudaAsync(id, metrica, accion, contenido ?? FabricaApiKemProcedimientos.Png, nombre);
        if (!r.IsSuccessStatusCode) Assert.Fail($"{accion} → {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync(Ct)}");
        return (await r.Content.ReadFromJsonAsync<TDto>(Json, Ct))!;
    }

    protected async Task<EstadoMetricaEjecucion> EstadoPanelAsync(Guid id, string metrica)
    {
        var panel = (await Cliente.GetFromJsonAsync<PanelEjecucionDto>($"/api/v1/ejecuciones/{id}/panel", Json, Ct))!;
        return panel.Subcaracteristicas.SelectMany(s => s.Metricas).Single(m => m.Id == metrica).Estado;
    }

    protected Task<HttpResponseMessage> FichaAsync(Guid id, string metrica) => Cliente.GetAsync(R(id, metrica, "/ficha"), Ct);
}
