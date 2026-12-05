using KEM.Dominio.Catalogo;

namespace KEM.Dominio.Seleccion;

/// <summary>Vista mínima de una métrica del catálogo necesaria para aplicar las reglas de selección.</summary>
public sealed record MetricaSeleccionable(
    string Id,
    CodigoSubcaracteristica Subcaracteristica,
    DisponibilidadMetrica Disponibilidad)
{
    public bool Implementada => Disponibilidad == DisponibilidadMetrica.Implementada;
}

public enum EstadoSeleccionSubcaracteristica
{
    NoSeleccionada,
    /// <summary>Todas las métricas conocidas de la subcaracterística están seleccionadas.</summary>
    Completa,
    /// <summary>Al menos una métrica fue desmarcada, pero queda alguna seleccionada.</summary>
    Parcial,
    /// <summary>La subcaracterística está seleccionada pero se desmarcaron todas sus métricas.</summary>
    SinMetricas
}

public sealed record ResumenSubcaracteristica(
    CodigoSubcaracteristica Codigo,
    EstadoSeleccionSubcaracteristica Estado,
    int Seleccionadas,
    int Total,
    int SeleccionadasImplementadas,
    int SeleccionadasPendientes);

public sealed record ResumenSeleccion(
    int SubcaracteristicasSeleccionadas,
    int MetricasSeleccionadas,
    int MetricasTotalesEnSubcaracteristicasSeleccionadas,
    int MetricasDisponibles,
    int MetricasPendientes,
    bool ContienePendientes,
    bool PuedeIniciarEjecucion,
    IReadOnlyList<ResumenSubcaracteristica> PorSubcaracteristica);

/// <summary>
/// Reglas de selección provisional (Especificación §4):
/// la unidad de selección es la subcaracterística; al seleccionarla se preseleccionan todas sus métricas;
/// se pueden desmarcar individualmente y volver a seleccionarlas todas; al desmarcarla se excluyen sus métricas.
/// No se inicia ejecución sin al menos una métrica seleccionada e implementada.
/// </summary>
public sealed class SeleccionEjecucion
{
    private readonly IReadOnlyDictionary<string, MetricaSeleccionable> _porId;
    private readonly IReadOnlyDictionary<CodigoSubcaracteristica, IReadOnlyList<MetricaSeleccionable>> _porSubcaracteristica;
    private readonly HashSet<CodigoSubcaracteristica> _subcaracteristicas = [];
    private readonly HashSet<string> _metricas = new(StringComparer.Ordinal);

    public SeleccionEjecucion(IEnumerable<MetricaSeleccionable> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        var lista = catalogo.ToList();
        var duplicado = lista.GroupBy(m => m.Id).FirstOrDefault(g => g.Count() > 1);
        if (duplicado is not null)
            throw new ErrorDominio($"El catálogo contiene la métrica duplicada '{duplicado.Key}'.");

        _porId = lista.ToDictionary(m => m.Id, StringComparer.Ordinal);
        _porSubcaracteristica = lista
            .GroupBy(m => m.Subcaracteristica)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<MetricaSeleccionable>)g.ToList());
    }

    /// <summary>Reconstruye una selección persistida validándola contra el catálogo.</summary>
    public static SeleccionEjecucion Restaurar(
        IEnumerable<MetricaSeleccionable> catalogo,
        IEnumerable<CodigoSubcaracteristica> subcaracteristicas,
        IEnumerable<string> metricas)
    {
        var seleccion = new SeleccionEjecucion(catalogo);
        foreach (var codigo in subcaracteristicas.Distinct())
        {
            seleccion.ValidarSubcaracteristica(codigo);
            seleccion._subcaracteristicas.Add(codigo);
        }

        foreach (var id in metricas.Distinct(StringComparer.Ordinal))
        {
            var metrica = seleccion.ObtenerMetrica(id);
            if (!seleccion._subcaracteristicas.Contains(metrica.Subcaracteristica))
                throw new ErrorDominio(
                    $"La métrica '{id}' no puede seleccionarse porque su subcaracterística '{metrica.Subcaracteristica}' no está seleccionada.");
            seleccion._metricas.Add(id);
        }

        return seleccion;
    }

    public IReadOnlyCollection<CodigoSubcaracteristica> Subcaracteristicas => _subcaracteristicas;
    public IReadOnlyCollection<string> Metricas => _metricas;

    public IReadOnlyList<MetricaSeleccionable> MetricasDe(CodigoSubcaracteristica codigo) =>
        _porSubcaracteristica.TryGetValue(codigo, out var lista) ? lista : [];

    public bool EstaSeleccionada(CodigoSubcaracteristica codigo) => _subcaracteristicas.Contains(codigo);
    public bool EstaSeleccionada(string metricaId) => _metricas.Contains(metricaId);

    /// <summary>Selecciona la subcaracterística y preselecciona automáticamente todas sus métricas conocidas.</summary>
    public void SeleccionarSubcaracteristica(CodigoSubcaracteristica codigo)
    {
        ValidarSubcaracteristica(codigo);
        _subcaracteristicas.Add(codigo);
        foreach (var m in MetricasDe(codigo)) _metricas.Add(m.Id);
    }

    /// <summary>Desmarca la subcaracterística y excluye todas sus métricas.</summary>
    public void DeseleccionarSubcaracteristica(CodigoSubcaracteristica codigo)
    {
        ValidarSubcaracteristica(codigo);
        _subcaracteristicas.Remove(codigo);
        foreach (var m in MetricasDe(codigo)) _metricas.Remove(m.Id);
    }

    /// <summary>Vuelve a seleccionar todas las métricas de una subcaracterística (la selecciona si no lo estaba).</summary>
    public void SeleccionarTodas(CodigoSubcaracteristica codigo) => SeleccionarSubcaracteristica(codigo);

    /// <summary>Marca o desmarca una métrica individual. Requiere que su subcaracterística esté seleccionada.</summary>
    public void EstablecerMetrica(string metricaId, bool seleccionada)
    {
        var metrica = ObtenerMetrica(metricaId);
        if (!_subcaracteristicas.Contains(metrica.Subcaracteristica))
            throw new ErrorDominio(
                $"Selecciona primero la subcaracterística '{metrica.Subcaracteristica}' para modificar la métrica '{metricaId}'.");

        if (seleccionada) _metricas.Add(metricaId);
        else _metricas.Remove(metricaId);
    }

    public EstadoSeleccionSubcaracteristica Estado(CodigoSubcaracteristica codigo)
    {
        if (!_subcaracteristicas.Contains(codigo)) return EstadoSeleccionSubcaracteristica.NoSeleccionada;
        var metricas = MetricasDe(codigo);
        var seleccionadas = metricas.Count(m => _metricas.Contains(m.Id));
        if (seleccionadas == 0) return EstadoSeleccionSubcaracteristica.SinMetricas;
        return seleccionadas == metricas.Count
            ? EstadoSeleccionSubcaracteristica.Completa
            : EstadoSeleccionSubcaracteristica.Parcial;
    }

    public ResumenSeleccion Resumen()
    {
        var porSub = _porSubcaracteristica.Keys
            .OrderBy(c => c)
            .Select(c =>
            {
                var metricas = MetricasDe(c);
                var sel = metricas.Where(m => _metricas.Contains(m.Id)).ToList();
                return new ResumenSubcaracteristica(
                    c, Estado(c), sel.Count, metricas.Count,
                    sel.Count(m => m.Implementada), sel.Count(m => !m.Implementada));
            })
            .ToList();

        var seleccionadas = _metricas.Select(id => _porId[id]).ToList();
        var disponibles = seleccionadas.Count(m => m.Implementada);
        var pendientes = seleccionadas.Count - disponibles;

        return new ResumenSeleccion(
            SubcaracteristicasSeleccionadas: _subcaracteristicas.Count,
            MetricasSeleccionadas: seleccionadas.Count,
            MetricasTotalesEnSubcaracteristicasSeleccionadas: _subcaracteristicas.Sum(c => MetricasDe(c).Count),
            MetricasDisponibles: disponibles,
            MetricasPendientes: pendientes,
            ContienePendientes: pendientes > 0,
            PuedeIniciarEjecucion: disponibles > 0,
            PorSubcaracteristica: porSub);
    }

    private MetricaSeleccionable ObtenerMetrica(string id) =>
        _porId.TryGetValue(id, out var m)
            ? m
            : throw new ErrorDominio($"La métrica '{id}' no existe en el catálogo.");

    private void ValidarSubcaracteristica(CodigoSubcaracteristica codigo)
    {
        if (!_porSubcaracteristica.ContainsKey(codigo))
            throw new ErrorDominio($"La subcaracterística '{codigo}' no existe en el catálogo.");
    }
}
