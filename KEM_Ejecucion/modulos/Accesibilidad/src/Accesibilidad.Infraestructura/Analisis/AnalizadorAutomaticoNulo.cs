using Accesibilidad.Aplicacion.Puertos;

namespace Accesibilidad.Infraestructura.Analisis;

/// <summary>
/// Implementación provisional de IAnalizadorAutomatico: no analiza nada y devuelve una lista vacía.
/// La integración con Axe-Core y el mapeo de reglas a criterios (P4) son de la siguiente etapa.
/// </summary>
public sealed class AnalizadorAutomaticoNulo : IAnalizadorAutomatico
{
    public Task<IReadOnlyList<HallazgoAutomatico>> AnalizarAsync(string url, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<HallazgoAutomatico>>(Array.Empty<HallazgoAutomatico>());
}
