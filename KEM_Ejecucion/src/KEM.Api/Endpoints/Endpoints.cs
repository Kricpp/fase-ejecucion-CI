using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Servicios;
using Microsoft.AspNetCore.Http.HttpResults;

namespace KEM.Api.Endpoints;

/// <summary>Endpoints delgados: validan transporte y delegan en los casos de uso.</summary>
public static class Endpoints
{
    public static IEndpointRouteBuilder MapCatalogo(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/catalogo").WithTags("Catálogo");

        g.MapGet("/", (ServicioCatalogo s) => TypedResults.Ok(s.ObtenerCatalogo()))
            .WithName("ObtenerCatalogo")
            .WithSummary("Catálogo de Usabilidad (ISO/IEC 25010:2011) con medidas ISO/IEC 25023:2016: subcaracterísticas, métricas conocidas y disponibilidad real.");

        g.MapGet("/metricas/{id}", (string id, ServicioCatalogo s) => TypedResults.Ok(s.ObtenerMetrica(id)))
            .WithName("ObtenerMetrica")
            .WithSummary("Detalle de una métrica, incluido su cuadro introductorio cuando el prototipo lo define.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    public static IEndpointRouteBuilder MapEjecuciones(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/ejecuciones").WithTags("Ejecuciones");

        g.MapPost("/", async Task<Created<EjecucionDto>> (CrearEjecucionSolicitud solicitud, ServicioEjecuciones s, CancellationToken ct) =>
            {
                var dto = await s.CrearAsync(solicitud, ct);
                return TypedResults.Created($"/api/v1/ejecuciones/{dto.Id}", dto);
            })
            .WithName("CrearEjecucion")
            .WithSummary("Crea una ejecución con el contexto provisional del producto evaluado (403 si KEM está conectado a la fase previa).")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapGet("/", async (ServicioEjecuciones s, CancellationToken ct, int limite = 10) =>
                TypedResults.Ok(await s.ListarRecientesAsync(limite, ct)))
            .WithName("ListarEjecuciones")
            .WithSummary("Ejecuciones más recientes para reanudar (límite 1–50, por defecto 10).");

        g.MapGet("/{id:guid}/panel", async (Guid id, ServicioEjecuciones s, CancellationToken ct) =>
                TypedResults.Ok(await s.ObtenerPanelAsync(id, ct)))
            .WithName("ObtenerPanel")
            .WithSummary("Panel de ejecución: estado por métrica, progreso por subcaracterística y total, orden de navegación.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/{id:guid}/metricas/{metricaId}", async (Guid id, string metricaId, ServicioEjecuciones s, CancellationToken ct) =>
                TypedResults.Ok(await s.ObtenerNavegacionMetricaAsync(id, metricaId, ct)))
            .WithName("ObtenerNavegacionMetrica")
            .WithSummary("Métrica dentro de la ejecución: estado, acceso a ejecución y anterior/siguiente.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/{id:guid}", async (Guid id, ServicioEjecuciones s, CancellationToken ct) =>
                TypedResults.Ok(await s.ObtenerAsync(id, ct)))
            .WithName("ObtenerEjecucion")
            .WithSummary("Consulta una ejecución (contexto, selección y resumen).")
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPut("/{id:guid}/seleccion", async (Guid id, GuardarSeleccionSolicitud solicitud, ServicioEjecuciones s, CancellationToken ct) =>
                TypedResults.Ok(await s.GuardarSeleccionAsync(id, solicitud, ct)))
            .WithName("GuardarSeleccion")
            .WithSummary("Guarda la selección (validada contra el catálogo). Excluir métricas con avance exige confirmarCambiosConResultados=true; el avance se conserva. 403 si la evaluación vino de la fase previa.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
