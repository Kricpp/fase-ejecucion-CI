using System.Security.Cryptography;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Integracion;
using Microsoft.AspNetCore.Http.HttpResults;

namespace KEM.Api.Endpoints;

/// <summary>
/// Incremento 9 · Integración con la fase previa (Framework). Contrato v1 en docs/INTEGRACION_FRAMEWORK.md.
/// Llamadas servidor a servidor protegidas con la cabecera «X-Kem-Clave» (clave solo en user secrets o
/// variable de entorno Kem__Integracion__Clave; nunca en appsettings ni en el repositorio).
/// </summary>
public static class EndpointsIntegracion
{
    public const string CabeceraClave = "X-Kem-Clave";
    public const int MaximoMetricasPorSolicitud = 100;

    public static IEndpointRouteBuilder MapIntegracion(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/integracion").WithTags("Integración (fase previa)")
            .AddEndpointFilter(ValidarClave);

        g.MapPost("/evaluaciones", async Task<Results<Created<EvaluacionExternaDto>, Ok<EvaluacionExternaDto>, ProblemHttpResult>> (
                IniciarEvaluacionExternaSolicitud solicitud, ServicioIntegracion s, CancellationToken ct) =>
            {
                if (solicitud.Metricas is null || solicitud.Metricas.Count == 0)
                    return TypedResults.Problem("Indica al menos una medida (IDs ISO/IEC 25023, p. ej. «ULe-1-G»).",
                        statusCode: StatusCodes.Status400BadRequest, title: "Solicitud no válida");
                if (solicitud.Metricas.Count > MaximoMetricasPorSolicitud)
                    return TypedResults.Problem($"Se admiten como máximo {MaximoMetricasPorSolicitud} medidas por solicitud.",
                        statusCode: StatusCodes.Status400BadRequest, title: "Solicitud no válida");

                var dto = await s.IniciarAsync(solicitud, ct);
                var ubicacion = $"/api/v1/integracion/evaluaciones/{Uri.EscapeDataString(dto.SistemaOrigen)}/{Uri.EscapeDataString(dto.EvaluacionExternaId)}";
                return dto.Creada ? TypedResults.Created(ubicacion, dto) : TypedResults.Ok(dto);
            })
            .WithName("IniciarEvaluacionExterna")
            .WithSummary("Recibe la evaluación de la fase previa al pulsar «Evaluar»: crea (201) o reabre (200) la ejecución KEM, " +
                         "crea las evaluaciones de los módulos y devuelve la URL a la que redirigir. Idempotente por (sistema, id externo).")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        g.MapGet("/evaluaciones/{sistemaOrigen}/{evaluacionExternaId}", async (string sistemaOrigen, string evaluacionExternaId,
                ServicioIntegracion s, CancellationToken ct) => TypedResults.Ok(await s.ObtenerAsync(sistemaOrigen, evaluacionExternaId, ct)))
            .WithName("ObtenerEvaluacionExterna")
            .WithSummary("Vínculo de una evaluación externa: ejecución KEM, URL de redirección y estado de los módulos.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/evaluaciones/{sistemaOrigen}/{evaluacionExternaId}/resultados", async (string sistemaOrigen, string evaluacionExternaId,
                ServicioIntegracion s, CancellationToken ct) => TypedResults.Ok(await s.ObtenerResultadosAsync(sistemaOrigen, evaluacionExternaId, ct)))
            .WithName("ObtenerResultadosEvaluacionExterna")
            .WithSummary("Resultados por medida (A, B, X sin ponderar) y promedio por subcaracterística, para que la fase previa los consulte.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/api/v1/configuracion/modo", (ServicioIntegracion s) => TypedResults.Ok(s.ObtenerModo()))
            .WithTags("Configuración")
            .WithName("ObtenerModoKem")
            .WithSummary("Modo de trabajo: creación manual habilitada o solo evaluaciones recibidas de la fase previa.");

        app.MapGet("/api/v1/ejecuciones/recibidas", async (ServicioIntegracion s, CancellationToken ct, int limite = 50) =>
                TypedResults.Ok(await s.ListarRecibidasAsync(limite, ct)))
            .WithTags("Ejecuciones")
            .WithName("ListarEvaluacionesRecibidas")
            .WithSummary("Evaluaciones recibidas de la fase previa, de la más reciente a la más antigua (límite 1–50).");

        // Lectura para KEM.Web (mismo origen de confianza que el resto de /api/v1/ejecuciones): no expone resultados.
        app.MapGet("/api/v1/ejecuciones/{id:guid}/vinculo", async Task<Results<Ok<VinculoEjecucionDto>, NoContent>> (
                Guid id, ServicioIntegracion s, CancellationToken ct) =>
                await s.ObtenerVinculoDeEjecucionAsync(id, ct) is { } v ? TypedResults.Ok(v) : TypedResults.NoContent())
            .WithTags("Ejecuciones")
            .WithName("ObtenerVinculoEjecucion")
            .WithSummary("Origen externo de la ejecución y enlaces a las evaluaciones de los módulos integrados (204 si no tiene).");

        return app;
    }

    private static async ValueTask<object?> ValidarClave(EndpointFilterInvocationContext ctx, EndpointFilterDelegate siguiente)
    {
        var http = ctx.HttpContext;
        var esperada = http.RequestServices.GetRequiredService<IConfiguration>()["Kem:Integracion:Clave"];
        if (string.IsNullOrWhiteSpace(esperada))
            return TypedResults.Problem("La integración no está habilitada: falta configurar Kem:Integracion:Clave.",
                statusCode: StatusCodes.Status503ServiceUnavailable, title: "Integración no configurada");

        var recibida = http.Request.Headers[CabeceraClave].ToString();
        if (string.IsNullOrEmpty(recibida) || !Iguales(recibida, esperada))
            return TypedResults.Problem($"Falta la cabecera {CabeceraClave} o su valor no es válido.",
                statusCode: StatusCodes.Status401Unauthorized, title: "No autorizado");

        return await siguiente(ctx);
    }

    /// <summary>Comparación en tiempo constante (sobre hashes para no filtrar la longitud).</summary>
    private static bool Iguales(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}
