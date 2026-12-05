namespace KEM.Aplicacion.Metricas;

/// <summary>
/// Punto de extensión por métrica. Cada métrica implementada en un incremento posterior aporta una
/// estrategia (casos de uso + calculador determinista del dominio) registrada en DI.
/// La disponibilidad "Implementada" del catálogo se deriva de la existencia de esta estrategia;
/// así una métrica nueva se incorpora sin reescribir las existentes.
/// </summary>
public interface IEstrategiaMetrica
{
    string MetricaId { get; }
    string Version { get; }

    /// <summary>
    /// Solo true si la regla documentada de la métrica admite «No aplicable». Por defecto false:
    /// no se presume aplicabilidad que el prototipo o la metodología no definan.
    /// </summary>
    bool PermiteNoAplicable => false;
}

public interface IRegistroEstrategiasMetrica
{
    bool EstaImplementada(string metricaId);
    IEstrategiaMetrica? Obtener(string metricaId);
}

public sealed class RegistroEstrategiasMetrica : IRegistroEstrategiasMetrica
{
    private readonly Dictionary<string, IEstrategiaMetrica> _estrategias;

    public RegistroEstrategiasMetrica(IEnumerable<IEstrategiaMetrica> estrategias)
    {
        _estrategias = new Dictionary<string, IEstrategiaMetrica>(StringComparer.Ordinal);
        foreach (var e in estrategias)
        {
            if (!_estrategias.TryAdd(e.MetricaId, e))
                throw new InvalidOperationException($"Hay más de una estrategia registrada para la métrica '{e.MetricaId}'.");
        }
    }

    public bool EstaImplementada(string metricaId) => _estrategias.ContainsKey(metricaId);

    public IEstrategiaMetrica? Obtener(string metricaId) => _estrategias.GetValueOrDefault(metricaId);
}
