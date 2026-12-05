using KEM.Dominio.Catalogo;
using KEM.Dominio.Seleccion;

namespace KEM.Dominio.Ejecuciones;

public sealed record EstadoMetricaPanel(
    string MetricaId,
    CodigoSubcaracteristica Subcaracteristica,
    EstadoMetricaEjecucion Estado,
    // Seleccionada e implementada: tiene acceso a su flujo de ejecución.
    bool Ejecutable,
    // Excluida pero con avance conservado de una selección anterior.
    bool TieneAvanceConservado);

public sealed record ProgresoEjecucion(
    int Seleccionadas,
    int Ejecutables,
    int Completadas,
    int EnProgreso,
    int NoImplementadas,
    int Excluidas);

public sealed record ProgresoSubcaracteristica(CodigoSubcaracteristica Codigo, ProgresoEjecucion Progreso);

/// <summary>
/// Vista derivada del panel de ejecución (Especificación §5): estado de cada métrica, progreso por
/// subcaracterística y total, y navegación anterior/siguiente entre métricas seleccionadas disponibles.
/// «Completadas» = evaluadas + no aplicables (sobre las ejecutables). No calcula resultados ni promedios.
/// </summary>
public sealed class PanelEjecucion
{
    public IReadOnlyList<EstadoMetricaPanel> Metricas { get; }
    public IReadOnlyList<ProgresoSubcaracteristica> PorSubcaracteristica { get; }
    public ProgresoEjecucion Total { get; }
    /// <summary>Orden de navegación: métricas seleccionadas ejecutables, en el orden del catálogo.</summary>
    public IReadOnlyList<string> OrdenNavegacion { get; }
    /// <summary>Métrica sugerida para reanudar: la primera en progreso o, si no hay, la primera pendiente.</summary>
    public string? SugeridaParaReanudar { get; }

    private PanelEjecucion(IReadOnlyList<EstadoMetricaPanel> metricas, IReadOnlyList<CodigoSubcaracteristica> ordenSubs)
    {
        Metricas = metricas;
        PorSubcaracteristica = ordenSubs
            .Select(c => new ProgresoSubcaracteristica(c, Contar(metricas.Where(m => m.Subcaracteristica == c))))
            .ToList();
        Total = Contar(metricas);
        OrdenNavegacion = metricas.Where(m => m.Ejecutable).Select(m => m.MetricaId).ToList();
        SugeridaParaReanudar =
            metricas.FirstOrDefault(m => m.Estado == EstadoMetricaEjecucion.EnProgreso)?.MetricaId
            ?? metricas.FirstOrDefault(m => m.Estado == EstadoMetricaEjecucion.Pendiente)?.MetricaId;
    }

    /// <param name="catalogoOrdenado">Métricas del catálogo en orden de presentación (subcaracterística, métrica).</param>
    public static PanelEjecucion Calcular(IReadOnlyList<MetricaSeleccionable> catalogoOrdenado, Ejecucion ejecucion)
    {
        ArgumentNullException.ThrowIfNull(catalogoOrdenado);
        ArgumentNullException.ThrowIfNull(ejecucion);

        var seleccionadas = ejecucion.Metricas.ToHashSet(StringComparer.Ordinal);
        var metricas = new List<EstadoMetricaPanel>();
        foreach (var m in catalogoOrdenado.Where(m => ejecucion.Subcaracteristicas.Contains(m.Subcaracteristica)))
        {
            var progreso = ejecucion.ProgresoDe(m.Id);
            if (!seleccionadas.Contains(m.Id))
            {
                metricas.Add(new(m.Id, m.Subcaracteristica, EstadoMetricaEjecucion.Excluida, false, progreso is not null));
                continue;
            }
            if (!m.Implementada)
            {
                metricas.Add(new(m.Id, m.Subcaracteristica, EstadoMetricaEjecucion.NoImplementada, false, false));
                continue;
            }
            var estado = progreso?.Estado switch
            {
                EstadoProgreso.EnProgreso => EstadoMetricaEjecucion.EnProgreso,
                EstadoProgreso.Evaluada => EstadoMetricaEjecucion.Evaluada,
                EstadoProgreso.NoAplicable => EstadoMetricaEjecucion.NoAplicable,
                _ => EstadoMetricaEjecucion.Pendiente
            };
            metricas.Add(new(m.Id, m.Subcaracteristica, estado, true, false));
        }

        var ordenSubs = catalogoOrdenado.Select(m => m.Subcaracteristica).Distinct()
            .Where(ejecucion.Subcaracteristicas.Contains).ToList();
        return new PanelEjecucion(metricas, ordenSubs);
    }

    public EstadoMetricaPanel? Estado(string metricaId) =>
        Metricas.FirstOrDefault(m => string.Equals(m.MetricaId, metricaId, StringComparison.Ordinal));

    public string? Anterior(string metricaId)
    {
        var i = IndiceNavegacion(metricaId);
        return i > 0 ? OrdenNavegacion[i - 1] : null;
    }

    public string? Siguiente(string metricaId)
    {
        var i = IndiceNavegacion(metricaId);
        return i >= 0 && i < OrdenNavegacion.Count - 1 ? OrdenNavegacion[i + 1] : null;
    }

    private int IndiceNavegacion(string metricaId) =>
        OrdenNavegacion.ToList().FindIndex(x => string.Equals(x, metricaId, StringComparison.Ordinal));

    private static ProgresoEjecucion Contar(IEnumerable<EstadoMetricaPanel> metricas)
    {
        var l = metricas.ToList();
        return new ProgresoEjecucion(
            Seleccionadas: l.Count(m => m.Estado != EstadoMetricaEjecucion.Excluida),
            Ejecutables: l.Count(m => m.Ejecutable),
            Completadas: l.Count(m => m.Estado is EstadoMetricaEjecucion.Evaluada or EstadoMetricaEjecucion.NoAplicable),
            EnProgreso: l.Count(m => m.Estado == EstadoMetricaEjecucion.EnProgreso),
            NoImplementadas: l.Count(m => m.Estado == EstadoMetricaEjecucion.NoImplementada),
            Excluidas: l.Count(m => m.Estado == EstadoMetricaEjecucion.Excluida));
    }
}
