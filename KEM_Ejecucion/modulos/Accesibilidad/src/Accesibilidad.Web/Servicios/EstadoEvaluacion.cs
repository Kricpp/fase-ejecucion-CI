namespace Accesibilidad.Web.Servicios;

/// <summary>
/// Evaluación abierta en el circuito actual (servicio con ámbito por circuito en Interactive Server).
/// La cabecera y la barra lateral se suscriben a <see cref="Cambio"/>.
/// </summary>
public sealed class EstadoEvaluacion
{
    private readonly AccesibilidadClient _api;

    public EstadoEvaluacion(AccesibilidadClient api) => _api = api;

    public EvaluacionDto? Actual { get; private set; }

    public event Action? Cambio;

    /// <summary>Carga (o recarga) la evaluación desde la API. Devuelve el problema si falla.</summary>
    public async Task<ProblemaApi?> AbrirAsync(Guid id, CancellationToken ct = default)
    {
        var r = await _api.ObtenerEvaluacionAsync(id, ct);
        if (!r.Exito || r.Valor is null) return r.Problema;
        Establecer(r.Valor);
        return null;
    }

    public void Establecer(EvaluacionDto evaluacion)
    {
        Actual = evaluacion;
        Cambio?.Invoke();
    }

    public void Cerrar()
    {
        Actual = null;
        Cambio?.Invoke();
    }
}
