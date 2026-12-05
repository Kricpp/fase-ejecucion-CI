using KEM.Aplicacion.Errores;
using KEM.Dominio;
using KEM.Dominio.Ejecuciones;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace KEM.Api;

/// <summary>Traduce errores de dominio/aplicación a ProblemDetails (RFC 9457) sin filtrar detalles internos.</summary>
public sealed class ManejadorErroresKem(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, titulo) = exception switch
        {
            SeleccionAfectaResultados => (StatusCodes.Status409Conflict, "El cambio afecta métricas con avance"),
            RecursoNoEncontrado => (StatusCodes.Status404NotFound, "Recurso no encontrado"),
            OperacionNoPermitida => (StatusCodes.Status403Forbidden, "Operación no permitida"),
            ErrorDominio => (StatusCodes.Status422UnprocessableEntity, "Regla de negocio no cumplida"),
            BadHttpRequestException => (StatusCodes.Status400BadRequest, "Solicitud no válida"),
            // Acción polimórfica sin «tipo» o con un «tipo» desconocido (System.Text.Json): es un error del cliente.
            NotSupportedException { Source: "System.Text.Json" } => (StatusCodes.Status400BadRequest, "Solicitud no válida"),
            _ => (0, "")
        };
        if (status == 0) return false; // 500 genérico del middleware, sin exponer la excepción.
        if (exception is NotSupportedException) exception = new BadHttpRequestException("La acción no es válida: indica un «tipo» admitido.");

        http.Response.StatusCode = status;
        var problema = new ProblemDetails
        {
            Status = status,
            Title = titulo,
            Detail = exception.Message,
            Type = $"https://httpstatuses.io/{status}"
        };
        if (exception is SeleccionAfectaResultados conflicto)
            problema.Extensions["metricasAfectadas"] = conflicto.Metricas;

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails = problema
        });
    }
}
