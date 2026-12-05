using Accesibilidad.Aplicacion.Comun;
using Microsoft.AspNetCore.Mvc;

namespace Accesibilidad.Api.Controllers;

/// <summary>Traduce Resultado&lt;T&gt; a respuestas HTTP. Todos los errores salen como ProblemDetails.</summary>
public static class ResultadoHttp
{
    public static IActionResult Responder<T>(this ControllerBase c, Resultado<T> r, Func<T, IActionResult> ok)
    {
        if (r.Exito) return ok(r.Valor!);

        switch (r.Error)
        {
            case TipoError.Validacion:
                return c.ValidationProblem(new ValidationProblemDetails(r.Errores.ToDictionary(e => e.Key, e => e.Value))
                {
                    Title = r.Titulo,
                    Status = StatusCodes.Status400BadRequest,
                });

            case TipoError.NoEncontrado:
                return c.Problem(title: r.Titulo, statusCode: StatusCodes.Status404NotFound);

            case TipoError.Conflicto:
                var conflicto = new ValidationProblemDetails(r.Errores.ToDictionary(e => e.Key, e => e.Value))
                {
                    Title = r.Titulo,
                    Status = StatusCodes.Status409Conflict,
                };
                return new ObjectResult(conflicto) { StatusCode = StatusCodes.Status409Conflict, ContentTypes = { "application/problem+json" } };

            case TipoError.Pendientes:
                var pd = new ProblemDetails
                {
                    Title = r.Titulo,
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Detail = "Responda los pares listados en 'pendientes' (o use GET /evaluaciones/{id}/pendientes) y vuelva a calcular.",
                };
                pd.Extensions["total"] = r.Pendientes.Count;
                pd.Extensions["pendientes"] = r.Pendientes;
                return new ObjectResult(pd) { StatusCode = StatusCodes.Status422UnprocessableEntity, ContentTypes = { "application/problem+json" } };

            case TipoError.NoImplementado:
                return c.Problem(title: r.Titulo, detail: r.Detalle, statusCode: StatusCodes.Status501NotImplemented);

            case TipoError.ProveedorInvalido:
                return c.Problem(title: r.Titulo, detail: r.Detalle, statusCode: StatusCodes.Status502BadGateway);

            case TipoError.ProveedorNoDisponible:
                return c.Problem(title: r.Titulo, detail: r.Detalle, statusCode: StatusCodes.Status503ServiceUnavailable);

            default:
                return c.Problem(title: r.Titulo, statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
