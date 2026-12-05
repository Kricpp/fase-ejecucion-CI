using Accesibilidad.Api.Configuracion;
using Accesibilidad.Aplicacion.Funciones;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Accesibilidad.Api.Controllers;

/// <summary>Diagnóstico local. Solo existe en Development: en cualquier otro entorno responde 404.</summary>
[ApiController]
[Route("api/diagnostico")]
[Tags("Diagnóstico")]
public sealed class DiagnosticoController : ControllerBase
{
    /// <summary>
    /// Indica si GROQ_API_KEY está cargada sin exponerla: longitud, 4 primeros caracteres (solo si la clave tiene
    /// 8 o más) y el origen probable (UserSecrets, EnvironmentVariables, AppSettings, CommandLine, Otro o NoConfigurada).
    /// </summary>
    [HttpGet("extractor-llm")]
    [ProducesResponseType<DiagnosticoExtractorLlm>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult ExtractorLlm(
        [FromServices] IHostEnvironment entorno,
        [FromServices] IConfiguration configuracion,
        [FromServices] IOptions<OpcionesExtractorLlm> opciones)
    {
        if (!entorno.IsDevelopment())
            return NotFound();

        var o = opciones.Value;
        return Ok(DiagnosticoClaveLlm.Diagnosticar(configuracion, o.ProveedorNombre, o.Modelo));
    }
}
