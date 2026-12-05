using Accesibilidad.Web.Components;
using Accesibilidad.Web.Servicios;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Cliente tipado de Accesibilidad.Api. La URL base solo se lee de configuración ("ApiBaseUrl").
var urlApi = builder.Configuration["ApiBaseUrl"];
if (string.IsNullOrWhiteSpace(urlApi) || !Uri.TryCreate(urlApi.TrimEnd('/') + "/", UriKind.Absolute, out var baseApi))
    throw new InvalidOperationException("Configure \"ApiBaseUrl\" en appsettings.json con la URL absoluta de Accesibilidad.Api.");

builder.Services.AddHttpClient<AccesibilidadClient>(c =>
{
    c.BaseAddress = baseApi;
    // 120 s: la extracción con LLM puede hacer dos intentos de hasta 30 s más la espera de Retry-After.
    c.Timeout = TimeSpan.FromSeconds(120);
});
builder.Services.AddScoped<EstadoEvaluacion>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
