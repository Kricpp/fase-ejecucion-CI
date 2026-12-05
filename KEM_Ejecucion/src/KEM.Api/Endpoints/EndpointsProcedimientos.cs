using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Metricas.RevisionPriorizada;
using KEM.Aplicacion.Metricas.ValoresPredeterminados;
using KEM.Aplicacion.Metricas.InterfazAutoexplicativa;
using KEM.Aplicacion.Metricas.PersonalizacionInterfaz;
using KEM.Aplicacion.Metricas.MonitoreoEstado;
using KEM.Aplicacion.Metricas.CapacidadDeshacer;
using KEM.Aplicacion.Metricas.Categorizacion;
using KEM.Aplicacion.Metricas.ConsistenciaApariencia;
using KEM.Aplicacion.Metricas.SoporteEntrada;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using Microsoft.AspNetCore.Mvc;

namespace KEM.Api.Endpoints;

/// <summary>
/// Endpoints de los procedimientos de medición de los incrementos 4–6. Delgados: deserializan la acción (contrato
/// polimórfico con «tipo»), leen la captura opcional del multipart y delegan en el procedimiento de la métrica.
/// </summary>
public static class EndpointsProcedimientos
{
    /// <summary>Captura (12 MB) más la acción y cabeceras.</summary>
    public const long LimitePeticion = 13 * 1024 * 1024;

    private static readonly JsonSerializerOptions Json = OpcionesJsonKem.Crear();

    public static IEndpointRouteBuilder MapProcedimientos(this IEndpointRouteBuilder app)
    {
        Mapear<ProcedimientoValoresPredeterminados, EvaluacionValoresPredeterminadosDto, AccionValoresPredeterminados>(
            app, ProcedimientoValoresPredeterminados.Id, "ULe-2-S · Valores predeterminados de campos de entrada (L_M2)");
        Mapear<ProcedimientoInterfazAutoexplicativa, EvaluacionInterfazAutoexplicativaDto, AccionInterfazAutoexplicativa>(
            app, ProcedimientoInterfazAutoexplicativa.Id, "ULe-4-S · Interfaz autoexplicativa (L_M4)");
        Mapear<ProcedimientoPersonalizacionInterfaz, EvaluacionPersonalizacionInterfazDto, AccionPersonalizacionInterfaz>(
            app, ProcedimientoPersonalizacionInterfaz.Id, "UOp-4-S · Personalización de la interfaz de usuario (M4)");
        Mapear<ProcedimientoMonitoreoEstado, EvaluacionMonitoreoEstadoDto, AccionMonitoreoEstado>(
            app, ProcedimientoMonitoreoEstado.Id, "UOp-5-S · Monitoreo de estados (M5)");
        Mapear<ProcedimientoCapacidadDeshacer, EvaluacionCapacidadDeshacerDto, AccionCapacidadDeshacer>(
            app, ProcedimientoCapacidadDeshacer.Id, "UOp-6-S · Undo capability (M6)");
        Mapear<ProcedimientoCategorizacion, EvaluacionCategorizacionDto, AccionCategorizacion>(
            app, ProcedimientoCategorizacion.Id, "UOp-7-S · Understandable categorization of information (M7)");
        Mapear<ProcedimientoConsistenciaApariencia, EvaluacionConsistenciaAparienciaDto, AccionConsistenciaApariencia>(
            app, ProcedimientoConsistenciaApariencia.Id, "UOp-8-S · Appearance consistency (M8)");
        Mapear<ProcedimientoSoporteEntrada, EvaluacionSoporteEntradaDto, AccionSoporteEntrada>(
            app, ProcedimientoSoporteEntrada.Id, "UOp-9-S · Input device support (M9)");

        // Incremento 7: revisión priorizada (acciones comunes, catálogo de consulta y exportaciones del prototipo).
        MapearRevision<ProcedimientoDemostraciones>(app, ProcedimientoDemostraciones.Id, "UAp-2-S · Cobertura de demostraciones");
        MapearRevision<ProcedimientoPuntosEntrada>(app, ProcedimientoPuntosEntrada.Id, "UAp-3-S · Claridad de los puntos de entrada");
        MapearRevision<ProcedimientoComprensionErrores>(app, ProcedimientoComprensionErrores.Id, "ULe-3-S · Comprensibilidad de los mensajes de error");
        MapearRevision<ProcedimientoClaridadMensajes>(app, ProcedimientoClaridadMensajes.Id, "UOp-2-G · Claridad de los mensajes");
        MapearRevision<ProcedimientoPersonalizacionFuncional>(app, ProcedimientoPersonalizacionFuncional.Id, "UOp-3-S · Personalización funcional");
        Mapear<KEM.Aplicacion.Metricas.Incremento7.ProcedimientoConsistenciaOperativa, EvaluacionConsistenciaOperativaDto, AccionConsistenciaOperativa>(
            app, "UOp-1-G", "UOp-1-G · Consistencia operativa");
        Mapear<KEM.Aplicacion.Metricas.Incremento7.ProcedimientoEsteticaInterfaz, EvaluacionEsteticaInterfazDto, AccionEsteticaInterfaz>(
            app, "UIn-1-S", "UIn-1-S · Estética de la interfaz");

        var g = app.MapGroup("/api/v1/ejecuciones/{id:guid}/metricas/{metricaId}/procedimiento")
            .WithTags("Procedimientos de medición · fichas e imágenes")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapGet("/ficha", async (Guid id, string metricaId, RegistroProcedimientos r, CancellationToken ct) =>
            {
                var f = await r.Obtener(metricaId).DescargarFichaAsync(id, ct);
                return Results.File(f.Contenido, f.TipoContenido, f.NombreArchivo);
            })
            .WithName("DescargarFichaProcedimiento")
            .WithSummary("Ficha de la métrica en el formato de su prototipo (HTML, CSV o PDF). Requiere la evaluación completa.");

        g.MapGet("/exportar/{formato}", async (Guid id, string metricaId, string formato, RegistroProcedimientos r, CancellationToken ct) =>
            {
                if (r.Obtener(metricaId) is not IProcedimientoExportable x) return Results.NotFound();
                var f = await x.ExportarAsync(id, formato, ct);
                return Results.File(f.Contenido, f.TipoContenido, f.NombreArchivo);
            })
            .WithName("ExportarProcedimiento")
            .WithSummary("Exportación del prototipo (json, csv o srs) para las métricas que la incluyen.");

        g.MapGet("/imagenes/{origen}/{clave}", async (Guid id, string metricaId, OrigenImagen origen, string clave,
                RegistroProcedimientos r, HttpContext http, CancellationToken ct) =>
            {
                var f = await r.Obtener(metricaId).ObtenerImagenAsync(id, origen, clave, ct);
                http.Response.Headers.XContentTypeOptions = "nosniff";
                // Las imágenes SVG de demostración no ejecutan scripts ni cargan recursos externos.
                http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; img-src data:";
                http.Response.Headers.CacheControl = "private, max-age=300";
                return Results.File(f.Contenido, f.TipoContenido);
            })
            .WithName("ObtenerImagenProcedimiento")
            .WithSummary("Imagen de demostración (datos-demostracion) o captura cargada por el evaluador para la métrica.");
        return app;
    }

    private static void MapearRevision<TProc>(IEndpointRouteBuilder app, string metricaId, string etiqueta)
        where TProc : ProcedimientoRevisionPriorizada
    {
        Mapear<TProc, EvaluacionRevisionDto, AccionRevision>(app, metricaId, etiqueta);
        app.MapGet($"/api/v1/ejecuciones/{{id:guid}}/metricas/{metricaId}/procedimiento/catalogo",
                async (Guid id, string? categoria, string? texto, int? pagina, TProc p, CancellationToken ct) =>
                    TypedResults.Ok(await p.ObtenerCatalogoAsync(id, categoria, texto, pagina ?? 0, ct)))
            .WithTags(etiqueta)
            .WithName($"Catalogo{metricaId.Replace("-", "")}")
            .WithSummary($"{metricaId}: catálogo de consulta incorporado en el prototipo (paginado y filtrable).");
    }

    private static void Mapear<TProc, TDto, TAccion>(IEndpointRouteBuilder app, string metricaId, string etiqueta)
        where TProc : IProcedimientoConAcciones<TDto, TAccion>
        where TAccion : class
    {
        var g = app.MapGroup($"/api/v1/ejecuciones/{{id:guid}}/metricas/{metricaId}/procedimiento")
            .WithTags(etiqueta)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        var nombre = metricaId.Replace("-", "");

        g.MapGet("/", async (Guid id, TProc p, CancellationToken ct) => TypedResults.Ok(await p.ObtenerAsync(id, ct)))
            .WithName($"Obtener{nombre}")
            .WithSummary($"{metricaId}: estado de la evaluación (alcance, respuestas, etapas habilitadas y resultado).");

        g.MapPost("/acciones", async (Guid id, TAccion accion, TProc p, CancellationToken ct) =>
                TypedResults.Ok(await p.EjecutarAsync(id, accion, null, ct)))
            .WithName($"Accion{nombre}")
            .WithSummary($"{metricaId}: ejecuta una acción del evaluador (campo «tipo»). Aislada por (ejecución, métrica).");

        g.MapPost("/acciones/imagen", async (Guid id, [FromForm] string accion, IFormFile archivo, TProc p, CancellationToken ct) =>
            {
                TAccion? a;
                try { a = JsonSerializer.Deserialize<TAccion>(accion, Json); }
                catch (Exception ex) when (ex is JsonException or NotSupportedException) { throw new ErrorDominio("La acción no es válida."); }
                if (a is null) throw new ErrorDominio("La acción no es válida.");
                if (archivo.Length > LimitesProcedimiento.TamanoMaximoImagen)
                    throw new ErrorDominio("Selecciona PNG, JPG o WEBP de hasta 12 MB.");
                using var ms = new MemoryStream();
                await archivo.CopyToAsync(ms, ct);
                return TypedResults.Ok(await p.EjecutarAsync(id, a, new ArchivoCargado(archivo.FileName, ms.ToArray()), ct));
            })
            .WithName($"AccionConImagen{nombre}")
            .WithSummary($"{metricaId}: acción con una captura (multipart: «accion» JSON + «archivo» PNG/JPG/WEBP ≤ 12 MB).")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(LimitePeticion));
    }
}
