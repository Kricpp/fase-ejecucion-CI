using KEM.Dominio.Catalogo;
using KEM.Dominio.Seleccion;

namespace KEM.Dominio.Ejecuciones;

/// <summary>Origen del contexto evaluado. El ingreso provisional se reemplazará por el contexto de fases previas.</summary>
public enum OrigenContexto
{
    IngresoProvisional,
    FasePrevia
}

/// <summary>
/// Estados de una métrica dentro de una ejecución (Especificación §5). Se definen ahora para que los
/// incrementos posteriores (núcleo de ejecución) no cambien el contrato.
/// </summary>
public enum EstadoMetricaEjecucion
{
    Pendiente,
    EnProgreso,
    Evaluada,
    /// <summary>Solo si una regla documentada de la métrica lo permite.</summary>
    NoAplicable,
    NoImplementada,
    Excluida
}

/// <summary>Contexto / producto software evaluado (adaptador provisional, §4).</summary>
public sealed record ContextoEvaluacion
{
    public const int LongitudMaximaProducto = 200;
    public const int LongitudMaximaTexto = 1000;

    public string ProductoSoftware { get; }
    public string? Descripcion { get; }
    public string? Evaluador { get; }
    public OrigenContexto Origen { get; }

    public ContextoEvaluacion(string productoSoftware, string? descripcion, string? evaluador, OrigenContexto origen)
    {
        var producto = productoSoftware?.Trim();
        if (string.IsNullOrWhiteSpace(producto))
            throw new ErrorDominio("Indica el producto software que se evaluará.");
        if (producto.Length > LongitudMaximaProducto)
            throw new ErrorDominio($"El nombre del producto no puede superar {LongitudMaximaProducto} caracteres.");
        if (descripcion?.Length > LongitudMaximaTexto || evaluador?.Length > LongitudMaximaProducto)
            throw new ErrorDominio("La descripción o el evaluador superan la longitud permitida.");

        ProductoSoftware = producto;
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        Evaluador = string.IsNullOrWhiteSpace(evaluador) ? null : evaluador.Trim();
        Origen = origen;
    }
}

/// <summary>Estados persistidos del avance de una métrica implementada. Los demás estados se derivan.</summary>
public enum EstadoProgreso
{
    EnProgreso,
    Evaluada,
    NoAplicable
}

/// <summary>Avance registrado de una métrica dentro de una ejecución.</summary>
public sealed record ProgresoMetrica(
    string MetricaId,
    EstadoProgreso Estado,
    string VersionMetrica,
    string? JustificacionNoAplica,
    DateTimeOffset ActualizadoEn);

/// <summary>
/// Un cambio de selección excluiría métricas con avance o resultados registrados y no fue confirmado.
/// La API lo traduce a 409 con la lista de métricas afectadas.
/// </summary>
public sealed class SeleccionAfectaResultados(IReadOnlyList<string> metricas)
    : Exception($"El cambio de selección excluye métricas con avance o resultados registrados: {string.Join(", ", metricas)}. Confirma el cambio para continuar.")
{
    public IReadOnlyList<string> Metricas { get; } = metricas;
}

/// <summary>Ejecución de la fase de evaluación: contexto, selección y avance por métrica.</summary>
public sealed class Ejecucion
{
    private readonly HashSet<CodigoSubcaracteristica> _subcaracteristicas = [];
    private readonly HashSet<string> _metricas = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ProgresoMetrica> _progreso = new(StringComparer.Ordinal);

    public Guid Id { get; }
    public ContextoEvaluacion Contexto { get; private set; }
    public DateTimeOffset CreadaEn { get; }
    public DateTimeOffset ActualizadaEn { get; private set; }
    public string VersionCatalogo { get; private set; }

    public IReadOnlyCollection<CodigoSubcaracteristica> Subcaracteristicas => _subcaracteristicas;
    public IReadOnlyCollection<string> Metricas => _metricas;

    /// <summary>
    /// Avance registrado. Se conserva aunque la métrica quede excluida (no se destruyen resultados);
    /// una métrica excluida no participa en el panel ni en la consolidación.
    /// </summary>
    public IReadOnlyCollection<ProgresoMetrica> Progreso => _progreso.Values;

    public Ejecucion(Guid id, ContextoEvaluacion contexto, DateTimeOffset creadaEn, string versionCatalogo)
    {
        if (id == Guid.Empty) throw new ErrorDominio("El identificador de la ejecución no es válido.");
        Id = id;
        Contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        CreadaEn = creadaEn;
        ActualizadaEn = creadaEn;
        VersionCatalogo = versionCatalogo;
    }

    /// <summary>Rehidratación desde persistencia.</summary>
    public static Ejecucion Rehidratar(
        Guid id, ContextoEvaluacion contexto, DateTimeOffset creadaEn, DateTimeOffset actualizadaEn,
        string versionCatalogo, IEnumerable<CodigoSubcaracteristica> subcaracteristicas, IEnumerable<string> metricas,
        IEnumerable<ProgresoMetrica>? progreso = null)
    {
        var e = new Ejecucion(id, contexto, creadaEn, versionCatalogo) { ActualizadaEn = actualizadaEn };
        foreach (var s in subcaracteristicas) e._subcaracteristicas.Add(s);
        foreach (var m in metricas) e._metricas.Add(m);
        foreach (var p in progreso ?? []) e._progreso[p.MetricaId] = p;
        return e;
    }

    public ProgresoMetrica? ProgresoDe(string metricaId) => _progreso.GetValueOrDefault(metricaId);

    /// <summary>Métricas seleccionadas con avance registrado que la nueva selección excluiría.</summary>
    public IReadOnlyList<string> MetricasAfectadasPor(SeleccionEjecucion nueva)
    {
        ArgumentNullException.ThrowIfNull(nueva);
        return _metricas
            .Where(m => _progreso.ContainsKey(m) && !nueva.EstaSeleccionada(m))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Reemplaza la selección. Si excluye métricas con avance, exige confirmación explícita;
    /// aun confirmando, el avance se conserva (queda fuera del panel mientras la métrica esté excluida).
    /// </summary>
    public void ActualizarSeleccion(SeleccionEjecucion seleccion, string versionCatalogo, DateTimeOffset ahora,
        bool confirmarCambiosConResultados = false)
    {
        ArgumentNullException.ThrowIfNull(seleccion);
        var afectadas = MetricasAfectadasPor(seleccion);
        if (afectadas.Count > 0 && !confirmarCambiosConResultados)
            throw new SeleccionAfectaResultados(afectadas);

        _subcaracteristicas.Clear();
        _metricas.Clear();
        foreach (var s in seleccion.Subcaracteristicas) _subcaracteristicas.Add(s);
        foreach (var m in seleccion.Metricas) _metricas.Add(m);
        VersionCatalogo = versionCatalogo;
        ActualizadaEn = ahora;
    }

    /// <summary>
    /// Registra el avance de una métrica seleccionada. Lo invocan los flujos de cada métrica implementada.
    /// «No aplicable» solo se admite si la métrica lo permite según su regla documentada y con justificación.
    /// </summary>
    public void RegistrarProgreso(string metricaId, EstadoProgreso estado, string versionMetrica,
        bool permiteNoAplicable, string? justificacion, DateTimeOffset ahora)
    {
        if (!_metricas.Contains(metricaId))
            throw new ErrorDominio($"La métrica '{metricaId}' no está seleccionada en esta ejecución.");
        if (estado == EstadoProgreso.NoAplicable)
        {
            if (!permiteNoAplicable)
                throw new ErrorDominio($"La métrica '{metricaId}' no admite el estado «No aplicable».");
            if (string.IsNullOrWhiteSpace(justificacion))
                throw new ErrorDominio("El estado «No aplicable» requiere una justificación.");
        }

        _progreso[metricaId] = new ProgresoMetrica(
            metricaId, estado, versionMetrica,
            estado == EstadoProgreso.NoAplicable ? justificacion!.Trim() : null, ahora);
        ActualizadaEn = ahora;
    }

    /// <summary>
    /// Descarta el avance de una métrica: solo por la acción explícita y confirmada «Reiniciar evaluación» del flujo de
    /// la métrica (no por cambios de selección, que siempre conservan el avance). La métrica vuelve a «Pendiente».
    /// </summary>
    public void DescartarProgreso(string metricaId, DateTimeOffset ahora)
    {
        if (_progreso.Remove(metricaId)) ActualizadaEn = ahora;
    }
}
