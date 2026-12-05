using Microsoft.AspNetCore.Components;

namespace Accesibilidad.Web.Servicios;

/// <summary>
/// Base de las páginas de una evaluación (ruta /evaluaciones/{Id}/…). Recarga la evaluación y sus pendientes
/// desde la API al entrar, así que la página funciona también al refrescar el navegador.
/// </summary>
public abstract class PaginaEvaluacion : ComponentBase
{
    [Parameter] public Guid Id { get; set; }

    [Inject] protected EstadoEvaluacion Estado { get; set; } = default!;
    [Inject] protected AccesibilidadClient Api { get; set; } = default!;

    protected bool Cargando { get; private set; } = true;
    protected ProblemaApi? ProblemaCarga { get; private set; }
    protected EvaluacionDto? Evaluacion => Estado.Actual;

    /// <summary>GET /evaluaciones/{id}/pendientes (alimenta el stepper y las tarjetas de resumen).</summary>
    protected PendientesDto? Pendientes { get; private set; }

    protected override async Task OnParametersSetAsync()
    {
        Cargando = true;
        ProblemaCarga = await Estado.AbrirAsync(Id);
        if (ProblemaCarga is null)
        {
            await CargarPendientesAsync();
            await CargarAsync();
        }
        Cargando = false;
    }

    /// <summary>Datos propios de la página, una vez abierta la evaluación.</summary>
    protected virtual Task CargarAsync() => Task.CompletedTask;

    protected async Task CargarPendientesAsync() => Pendientes = (await Api.ObtenerPendientesAsync(Id)).Valor;

    /// <summary>Recarga la evaluación tras una modificación.</summary>
    protected async Task RecargarEvaluacionAsync() => ProblemaCarga = await Estado.AbrirAsync(Id);

    /// <summary>Recarga evaluación y pendientes.</summary>
    protected async Task RefrescarAsync()
    {
        await RecargarEvaluacionAsync();
        await CargarPendientesAsync();
    }
}
