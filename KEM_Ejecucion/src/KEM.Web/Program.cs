using KEM.Web.Clientes;
using KEM.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Cliente tipado de la API (IHttpClientFactory). La Web no accede a persistencia.
builder.Services.AddHttpClient<ClienteKemApi>(c =>
{
    var baseUrl = builder.Configuration["KemApi:BaseUrl"]
                  ?? throw new InvalidOperationException("Falta la configuración KemApi:BaseUrl.");
    c.BaseAddress = new Uri(baseUrl);
    c.Timeout = TimeSpan.FromSeconds(30);
});

// Incremento 9: modo conectado a la fase previa y vínculos por ejecución (uno por circuito).
builder.Services.AddScoped<ContextoIntegracionWeb>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/no-encontrado");
app.UseAntiforgery();

app.MapStaticAssets();

// Descargas del procedimiento de revisión de funciones (documento para el visor, SRS de extracción y ficha).
// La Web solo reenvía el contenido obtenido de la API mediante el cliente tipado (mismo origen para el visor JS).
app.MapGet("/descargas/ejecuciones/{id:guid}/metricas/{metricaId}/{recurso}",
    async (Guid id, string metricaId, string recurso, ClienteKemApi api, HttpContext http, CancellationToken ct) =>
    {
        if (recurso is not ("documento" or "srs-extraccion" or "srs-referencia" or "ficha")) return Results.NotFound();
        try
        {
            var (contenido, tipo, nombre) = await api.DescargarAsync(id, metricaId, recurso, ct);
            http.Response.Headers.CacheControl = "no-store";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            // La ficha se descarga; los documentos se sirven en línea para el visor (sin nombre de archivo).
            return recurso is "ficha" or "srs-referencia"
                ? Results.File(contenido, tipo, nombre ?? (recurso == "ficha" ? "KEM_Ficha.html" : "SRS_referencia.docx"))
                : Results.File(contenido, tipo);
        }
        catch (ErrorApiKem ex)
        {
            return Results.Problem(ex.Message, statusCode: ex.Estado is >= 400 and < 600 ? ex.Estado : 502);
        }
    });
// Procedimientos de medición (incrementos 4–6): ficha e imágenes (demostración o capturas cargadas) por métrica.
app.MapGet("/descargas/ejecuciones/{id:guid}/procedimientos/{metricaId}/ficha",
    async (Guid id, string metricaId, ClienteKemApi api, HttpContext http, CancellationToken ct) =>
    {
        try
        {
            var (contenido, tipo, nombre) = await api.DescargarProcedimientoAsync(id, metricaId, "/ficha", ct);
            http.Response.Headers.CacheControl = "no-store";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(contenido, tipo, nombre ?? "KEM_Ficha");
        }
        catch (ErrorApiKem ex) { return Results.Problem(ex.Message, statusCode: ex.Estado is >= 400 and < 600 ? ex.Estado : 502); }
    });
app.MapGet("/descargas/ejecuciones/{id:guid}/procedimientos/{metricaId}/exportar/{formato}",
    async (Guid id, string metricaId, string formato, ClienteKemApi api, HttpContext http, CancellationToken ct) =>
    {
        if (formato is not ("json" or "csv" or "srs")) return Results.NotFound();
        try
        {
            var (contenido, tipo, nombre) = await api.DescargarProcedimientoAsync(id, metricaId, $"/exportar/{formato}", ct);
            http.Response.Headers.CacheControl = "no-store";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(contenido, tipo, nombre ?? $"KEM_{metricaId}.{formato}");
        }
        catch (ErrorApiKem ex) { return Results.Problem(ex.Message, statusCode: ex.Estado is >= 400 and < 600 ? ex.Estado : 502); }
    });
app.MapGet("/descargas/ejecuciones/{id:guid}/procedimientos/{metricaId}/imagenes/{origen}/{clave}",
    async (Guid id, string metricaId, string origen, string clave, ClienteKemApi api, HttpContext http, CancellationToken ct) =>
    {
        if (origen is not ("Demostracion" or "Evidencia")) return Results.NotFound();
        try
        {
            var (contenido, tipo, _) = await api.DescargarProcedimientoAsync(id, metricaId,
                $"/imagenes/{origen}/{Uri.EscapeDataString(clave)}", ct);
            if (!tipo.StartsWith("image/", StringComparison.Ordinal)) return Results.NotFound();
            http.Response.Headers.CacheControl = "private, max-age=300";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; img-src data:";
            return Results.File(contenido, tipo);
        }
        catch (ErrorApiKem ex) { return Results.Problem(ex.Message, statusCode: ex.Estado is >= 400 and < 600 ? ex.Estado : 502); }
    });
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program;
