using Accesibilidad.Aplicacion.Servicios;
using Microsoft.AspNetCore.Mvc;

namespace Accesibilidad.Api.Controllers;

[ApiController]
[Route("catalogo")]
public sealed class CatalogoController : ControllerBase
{
    private readonly ServicioCatalogo _servicio;

    public CatalogoController(ServicioCatalogo servicio) => _servicio = servicio;

    /// <summary>Criterios del catálogo. nivel = A|AA|AAA (exacto); perfil = Visual|Fisica|AuditivaHabla|Cognitiva.</summary>
    [HttpGet("criterios")]
    public IActionResult Criterios([FromQuery] string? nivel, [FromQuery] string? perfil) =>
        this.Responder(_servicio.Listar(nivel, perfil), Ok);

    /// <summary>
    /// Criterios que se aplicarán a cada perfil según el nivel objetivo elegido al crear la evaluación (MuyAlto, Alto,
    /// Medio, Basico). Se calcula desde el catálogo con el rango acumulativo (Alto = A + AA).
    /// </summary>
    [HttpGet("criterios-por-perfil")]
    [ProducesResponseType<IReadOnlyList<ConteoCriteriosObjetivoDto>>(StatusCodes.Status200OK)]
    public IActionResult CriteriosPorPerfil() => Ok(_servicio.ContarPorPerfil());
}
