using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using Microsoft.AspNetCore.Mvc;

namespace KEM.Api.Endpoints;

/// <summary>
/// Endpoints del procedimiento compartido de revisión de funciones (ULe-1-G y UAp-1-G). Delgados: validan transporte
/// (tamaño y presencia del archivo) y delegan en <see cref="ServicioRevisionFunciones"/>.
/// </summary>
public static class EndpointsRevisionFunciones
{
    /// <summary>Límite de la petición multipart: documento (20 MB) más cabeceras.</summary>
    public const long LimitePeticion = ServicioRevisionFunciones.TamanoMaximoDocumento + 1024 * 1024;

    public static IEndpointRouteBuilder MapRevisionFunciones(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/ejecuciones/{id:guid}/metricas/{metricaId}/revision-funciones")
            .WithTags("Revisión de funciones (ULe-1-G, UAp-1-G)")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        g.MapGet("/", (Guid id, string metricaId, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.ObtenerAsync(id, metricaId, ct)))
            .WithName("ObtenerRevisionFunciones")
            .WithSummary("Estado del procedimiento: inventario, verificación, revisión, documento, etapas habilitadas y resultado.");

        g.MapPost("/inventario", (Guid id, string metricaId, ImportarInventarioSolicitud solicitud, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.ImportarInventarioAsync(id, metricaId, solicitud, ct)))
            .WithName("ImportarInventario")
            .WithSummary("Importa una lista pegada (una función por línea; sin duplicados).");

        g.MapPost("/inventario/demostracion", (Guid id, string metricaId, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.PrecargarInventarioAsync(id, metricaId, ct)))
            .WithName("PrecargarInventarioDemostracion")
            .WithSummary("Carga el inventario preconfigurado; en UAp-1-G usa el SRS de referencia si no hay documento adjunto.");

        g.MapPost("/extraccion-srs", async (Guid id, string metricaId, IFormFile archivo, ServicioRevisionFunciones s, CancellationToken ct) =>
                TypedResults.Ok(await s.ExtraerInventarioDesdeSrsAsync(id, metricaId, await LeerAsync(archivo, ct), ct)))
            .WithName("ExtraerInventarioDesdeSrs")
            .WithSummary("ULe-1-G: adjunta el SRS y obtiene el inventario inicial (EXTRACCIÓN SIMULADA con el inventario configurado).")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(LimitePeticion));

        g.MapPut("/funciones/{funcionId:guid}", (Guid id, string metricaId, Guid funcionId, EditarFuncionSolicitud solicitud, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.EditarFuncionAsync(id, metricaId, funcionId, solicitud, ct)))
            .WithName("EditarFuncion")
            .WithSummary("Edita nombre y referencia; si cambia el nombre se reinician verificación, revisión y observación.");

        g.MapDelete("/funciones/{funcionId:guid}", (Guid id, string metricaId, Guid funcionId, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.QuitarFuncionAsync(id, metricaId, funcionId, ct)))
            .WithName("QuitarFuncion")
            .WithSummary("Quita una función del inventario.");

        g.MapPut("/funciones/{funcionId:guid}/verificacion", (Guid id, string metricaId, Guid funcionId, VerificacionFuncionSolicitud solicitud, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.VerificarFuncionAsync(id, metricaId, funcionId, solicitud, ct)))
            .WithName("VerificarFuncion")
            .WithSummary("Registra si la función está implementada (ULe-1-G) o existe en el sistema (UAp-1-G).");

        g.MapPut("/funciones/{funcionId:guid}/revision", (Guid id, string metricaId, Guid funcionId, RevisionFuncionSolicitud solicitud, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.RevisarFuncionAsync(id, metricaId, funcionId, solicitud, ct)))
            .WithName("RevisarFuncion")
            .WithSummary("Registra la respuesta de la revisión documental y/o la observación de una función.");

        g.MapPut("/navegacion", (Guid id, string metricaId, NavegacionInternaSolicitud solicitud, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.NavegarAsync(id, metricaId, solicitud, ct)))
            .WithName("NavegarRevisionFunciones")
            .WithSummary("Guarda la etapa interna y la función en revisión (para reanudar).");

        g.MapPost("/indicaciones-vistas", (Guid id, string metricaId, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.MarcarIndicacionesVistasAsync(id, metricaId, ct)))
            .WithName("MarcarIndicacionesVistas")
            .WithSummary("Registra que el evaluador cerró el cuadro de indicaciones (no se vuelve a abrir automáticamente).");

        g.MapPost("/documento", async (Guid id, string metricaId, IFormFile archivo, ServicioRevisionFunciones s, CancellationToken ct) =>
                TypedResults.Ok(await s.CargarDocumentoAsync(id, metricaId, await LeerAsync(archivo, ct), ct)))
            .WithName("CargarDocumento")
            .WithSummary("Adjunta o cambia la documentación de usuario (ULe-1-G) o el SRS (UAp-1-G). PDF, DOCX, TXT o MD; máx. 20 MB.")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(LimitePeticion));

        g.MapPut("/documentacion/enlace", (Guid id, string metricaId, EnlaceDocumentacionSolicitud solicitud, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.UsarEnlaceDocumentacionAsync(id, metricaId, solicitud, ct)))
            .WithName("UsarEnlaceDocumentacion")
            .WithSummary("ULe-1-G: usa un repositorio web (http/https) como documentación de usuario; no requiere archivo. KEM no descarga su contenido.");

        g.MapPut("/documentacion/modalidad", (Guid id, string metricaId, ModalidadDocumentacionSolicitud solicitud, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.CambiarModalidadDocumentacionAsync(id, metricaId, solicitud, ct)))
            .WithName("CambiarModalidadDocumentacion")
            .WithSummary("ULe-1-G: elige documentación por enlace web o por archivo adjunto (conserva la otra).");

        g.MapPut("/documento/confirmacion", (Guid id, string metricaId, ConfirmacionDocumentoSolicitud solicitud, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.ConfirmarDocumentoAsync(id, metricaId, solicitud, ct)))
            .WithName("ConfirmarDocumento")
            .WithSummary("UAp-1-G: confirma que el archivo adjunto es el SRS del sistema evaluado.");

        g.MapGet("/documento/contenido", async (Guid id, string metricaId, ServicioRevisionFunciones s, CancellationToken ct, bool srsExtraccion = false) =>
            {
                var d = await s.ObtenerDocumentoAsync(id, metricaId, srsExtraccion, ct);
                return TypedResults.File(d.Contenido, TipoContenido(d.Extension), d.Nombre);
            })
            .WithName("ObtenerContenidoDocumento")
            .WithSummary("Contenido del documento adjunto (para el visor). srsExtraccion=true devuelve el SRS usado en la extracción.");

        g.MapGet("/srs-referencia", async (Guid id, string metricaId, ServicioRevisionFunciones s, CancellationToken ct) =>
            {
                var d = await s.ObtenerSrsReferenciaAsync(id, metricaId, ct);
                return TypedResults.File(d.Contenido, TipoContenido(d.Extension), d.Nombre);
            })
            .WithName("DescargarSrsReferencia")
            .WithSummary("Descarga el SRS de referencia configurado (borrador; no es un SRS oficial validado).");

        g.MapPost("/reinicio", (Guid id, string metricaId, ServicioRevisionFunciones s, CancellationToken ct) =>
                Ok(s.ReiniciarAsync(id, metricaId, ct)))
            .WithName("ReiniciarRevisionFunciones")
            .WithSummary("Reinicia la evaluación de la métrica: borra documentos, funciones y respuestas.");

        g.MapGet("/ficha", async (Guid id, string metricaId, ServicioRevisionFunciones s, CancellationToken ct) =>
            {
                var f = await s.GenerarFichaAsync(id, metricaId, ct);
                return TypedResults.File(System.Text.Encoding.UTF8.GetBytes(f.Html), "text/html; charset=utf-8", f.NombreArchivo);
            })
            .WithName("DescargarFicha")
            .WithSummary("Ficha HTML con A, B, X y el detalle por función (solo con el procedimiento completo).");

        return app;
    }

    private static async Task<Microsoft.AspNetCore.Http.HttpResults.Ok<EvaluacionRevisionFuncionesDto>> Ok(Task<EvaluacionRevisionFuncionesDto> t) =>
        TypedResults.Ok(await t);

    private static async Task<ArchivoCargado> LeerAsync(IFormFile? archivo, CancellationToken ct)
    {
        if (archivo is null || archivo.Length == 0) throw new KEM.Dominio.ErrorDominio("Selecciona un archivo con contenido.");
        if (archivo.Length > ServicioRevisionFunciones.TamanoMaximoDocumento)
            throw new KEM.Dominio.ErrorDominio("El archivo supera el tamaño máximo de 20 MB.");
        using var ms = new MemoryStream((int)archivo.Length);
        await archivo.CopyToAsync(ms, ct);
        return new ArchivoCargado(archivo.FileName, ms.ToArray());
    }

    private static string TipoContenido(string extension) => extension switch
    {
        ".pdf" => "application/pdf",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".md" => "text/markdown; charset=utf-8",
        _ => "text/plain; charset=utf-8"
    };
}
