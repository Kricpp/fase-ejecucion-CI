using System.ComponentModel.DataAnnotations;
using System.Text;
using Accesibilidad.Api.Consultas;
using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Aplicacion.Reportes;
using Accesibilidad.Aplicacion.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace Accesibilidad.Api.Controllers;

/// <summary>Endpoints de evaluación (sección 9). Sin lógica de negocio: delega en ServicioEvaluaciones.</summary>
[ApiController]
[Route("evaluaciones")]
public sealed class EvaluacionesController : ControllerBase
{
    private readonly ServicioEvaluaciones _servicio;

    public EvaluacionesController(ServicioEvaluaciones servicio) => _servicio = servicio;

    /// <summary>Listado resumido de evaluaciones (más recientes primero), para la pantalla "Mis evaluaciones".</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EvaluacionResumenDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Listar([FromServices] ConsultaEvaluaciones consulta, CancellationToken ct) =>
        Ok(await consulta.ListarAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Crear(CrearEvaluacionSolicitud solicitud, CancellationToken ct) =>
        this.Responder(await _servicio.CrearAsync(solicitud, ct),
            e => CreatedAtAction(nameof(Obtener), new { id = e.Id }, e));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Obtener(Guid id, CancellationToken ct) =>
        this.Responder(await _servicio.ObtenerAsync(id, ct), Ok);

    /// <summary>
    /// Cuerpo: contrato JSON de la sección 7. El "evaluacionId" del cuerpo debe coincidir con el {id} de la ruta.
    /// La validación de dominio (campos faltantes o no reconocidos, estados, idiomas) la hace el importador.
    /// </summary>
    [HttpPost("{id:guid}/funciones/importar")]
    [Consumes("application/json")]
    [RequestSizeLimit(2_000_000)]
    [ProducesResponseType<ResultadoImportacionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Importar(
        Guid id, [FromBody, Required] ImportacionFuncionesSolicitud solicitud, CancellationToken ct) =>
        this.Responder(await _servicio.ImportarFuncionesAsync(id, solicitud, ct), Ok);

    /// <summary>
    /// Vía automática del paso 2: recibe un SRS o manual (.docx o .pdf, ≤ 10 MB) en el campo multipart "archivo" y
    /// devuelve la propuesta del extractor LLM. NO crea funciones: "importacion" es el contrato de /importar, que el
    /// evaluador revisa, edita y envía después a POST /evaluaciones/{id}/funciones/importar.
    /// </summary>
    [HttpPost("{id:guid}/funciones/extraer")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteSolicitudExtraccion)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteSolicitudExtraccion)]
    [ProducesResponseType<ResultadoExtraccionFunciones>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status501NotImplemented, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> ExtraerFunciones(
        Guid id, IFormFile? archivo, [FromServices] ServicioExtraccionFunciones extraccion, CancellationToken ct)
    {
        await using var flujo = archivo?.OpenReadStream();
        return this.Responder(
            await extraccion.ExtraerAsync(id, flujo, archivo?.FileName, archivo?.Length ?? 0, archivo?.ContentType, ct), Ok);
    }

    /// <summary>Margen sobre los 10 MB del servicio para que un archivo algo mayor reciba 400 (y no 413 de Kestrel).</summary>
    private const long LimiteSolicitudExtraccion = 12L * 1024 * 1024;

    /// <summary>Agrega una función que no vino del SRS (Estado = Agregada).</summary>
    [HttpPost("{id:guid}/funciones")]
    public async Task<IActionResult> AgregarFuncion(Guid id, AgregarFuncionSolicitud solicitud, CancellationToken ct) =>
        this.Responder(await _servicio.AgregarFuncionAsync(id, solicitud, ct),
            f => StatusCode(StatusCodes.Status201Created, f));

    /// <summary>Accion: Confirmar, Editar o Descartar.</summary>
    [HttpPatch("{id:guid}/funciones/{funcionId}")]
    public async Task<IActionResult> ActualizarFuncion(Guid id, string funcionId, ActualizarFuncionSolicitud solicitud, CancellationToken ct) =>
        this.Responder(await _servicio.ActualizarFuncionAsync(id, funcionId, solicitud, ct), Ok);

    [HttpPut("{id:guid}/respuestas")]
    public async Task<IActionResult> RegistrarRespuestas(Guid id, LoteRespuestasSolicitud lote, CancellationToken ct) =>
        this.Responder(await _servicio.RegistrarRespuestasAsync(id, lote, ct), Ok);

    [HttpPut("{id:guid}/idiomas")]
    public async Task<IActionResult> ActualizarIdiomas(Guid id, LoteIdiomasSolicitud lote, CancellationToken ct) =>
        this.Responder(await _servicio.ActualizarIdiomasAsync(id, lote, ct), Ok);

    /// <summary>
    /// Tiempo estimado de la evaluación completa según la prueba piloto de accesibilidad (noviembre 2026): suma, por
    /// perfil evaluado, de la duración acumulada hasta el nivel objetivo (en segundos, con texto), y el desglose por
    /// nivel. Es informativo.
    /// </summary>
    [HttpGet("{id:guid}/tiempo-estimado")]
    [ProducesResponseType<Accesibilidad.Aplicacion.Evaluaciones.TiempoEstimadoDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> TiempoEstimado(
        Guid id, [FromServices] Accesibilidad.Aplicacion.Evaluaciones.ConsultaTiempoEstimado consulta, CancellationToken ct) =>
        this.Responder(await consulta.ObtenerAsync(id, ct), Ok);

    /// <summary>
    /// Interno, solo Development (en otro entorno, 404): comprueba que la contraseña del ambiente se descifra. Devuelve
    /// el usuario, si hay contraseña, si se descifró y su longitud; nunca la contraseña. El acceso queda en el log.
    /// </summary>
    [HttpGet("{id:guid}/credenciales-ambiente")]
    [ProducesResponseType<DiagnosticoCredencialesDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> CredencialesAmbiente(
        Guid id, [FromServices] IHostEnvironment entorno, CancellationToken ct) =>
        entorno.IsDevelopment()
            ? this.Responder(await _servicio.DiagnosticarCredencialesAsync(id, ct), Ok)
            : NotFound();

    [HttpGet("{id:guid}/pendientes")]
    public async Task<IActionResult> Pendientes(Guid id, CancellationToken ct) =>
        this.Responder(await _servicio.ObtenerPendientesAsync(id, ct), Ok);

    [HttpGet("{id:guid}/resultados")]
    public async Task<IActionResult> Resultados(Guid id, CancellationToken ct) =>
        this.Responder(await _servicio.CalcularResultadosAsync(id, ct), Ok);

    /// <summary>formato = json (por defecto) o csv.</summary>
    [HttpGet("{id:guid}/reporte")]
    public async Task<IActionResult> Reporte(Guid id, [FromQuery] string? formato, CancellationToken ct)
    {
        var f = (formato ?? "json").Trim().ToLowerInvariant();
        if (f is not ("json" or "csv"))
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["formato"] = new[] { "Use json o csv." },
            }));

        return this.Responder(await _servicio.GenerarReporteAsync(id, ct), r => f == "csv"
            ? File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(GeneradorReporte.ACsv(r))).ToArray(),
                "text/csv; charset=utf-8", $"reporte_{id}.csv")
            : Ok(r));
    }
}
