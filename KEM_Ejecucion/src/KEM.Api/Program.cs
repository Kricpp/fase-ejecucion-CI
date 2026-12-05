using KEM.Aplicacion;
using KEM.Aplicacion.Contratos.V1;
using KEM.Api.Endpoints;
using KEM.Api;
using KEM.Infraestructura;

var builder = WebApplication.CreateBuilder(args);

// Composición DI (único punto que conoce Infraestructura).
builder.Services.AddKemAplicacion();
builder.Services.AddKemInfraestructura(builder.Configuration, builder.Environment.ContentRootPath);

builder.Services.ConfigureHttpJsonOptions(o => OpcionesJsonKem.Configurar(o.SerializerOptions));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorErroresKem>();
builder.Services.AddOpenApi("v1", o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Info.Title = "KEM · API de la fase de ejecución";
    doc.Info.Version = VersionContratos.Actual;
    doc.Info.Description = "KEM — Key Evaluation Model · Fase de ejecución. Característica Usabilidad (ISO/IEC 25010:2011), " +
                           "medidas ISO/IEC 25023:2016. Contratos provisionales v1: catálogo, ejecuciones, selección y métricas " +
                           "implementadas (ULe-1-G, UAp-1-G y procedimientos de los incrementos 4–6). No incluye asignación de pesos ni resultados ponderados globales.";
    return Task.CompletedTask;
}));
builder.Services.AddHealthChecks();
// Carga de documentos: límite multipart acorde al máximo de 20 MB por documento.
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = EndpointsRevisionFunciones.LimitePeticion);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi(); // /openapi/v1.json
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/openapi/v1.json", "KEM API v1");
    o.RoutePrefix = "swagger";
    o.DocumentTitle = "KEM · API";
});

app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
app.MapHealthChecks("/health");
app.MapCatalogo();
app.MapEjecuciones();
app.MapRevisionFunciones();
app.MapProcedimientos();
app.MapIntegracion();

if (!app.Configuration.GetValue<bool>("Kem:OmitirInicializacionBd"))
    await app.Services.InicializarBaseDatosAsync();

app.Run();

public partial class Program;
