using System.Text.Json.Serialization;
using Accesibilidad.Api.Configuracion;
using Accesibilidad.Aplicacion;
using Accesibilidad.Infraestructura;

var builder = WebApplication.CreateBuilder(args);

// User-secrets en Development, antes de leer ExtractorLlm o GROQ_API_KEY (ver Configuracion/ExtensionesUserSecrets.cs).
builder.AgregarUserSecretsEnDesarrollo();

builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => o.OperationFilter<Accesibilidad.Api.Swagger.EjemploExtraccionFuncionesFiltro>());

builder.Services.AgregarAplicacion(builder.Configuration);
builder.Services.AgregarInfraestructura(builder.Configuration);
builder.Services.AddScoped<Accesibilidad.Api.Consultas.ConsultaEvaluaciones>();

var app = builder.Build();

ExtensionesInfraestructura.InicializarBaseDatos(app.Services);

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.Run();

/// <summary>Expuesto para WebApplicationFactory en las pruebas de integración.</summary>
public partial class Program;
