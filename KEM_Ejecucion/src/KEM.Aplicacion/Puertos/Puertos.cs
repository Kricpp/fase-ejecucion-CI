using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;

namespace KEM.Aplicacion.Puertos;

/// <summary>Puerto de catálogo de métricas (adaptador actual: catálogo estático versionado).</summary>
public interface ICatalogoMetricas
{
    string Version { get; }
    /// <summary>Versiones publicadas, de la más antigua a la actual (todas compatibles; ver D-32).</summary>
    IReadOnlyList<VersionCatalogo> Historial { get; }
    CaracteristicaRaiz Caracteristica { get; }
    IReadOnlyList<Subcaracteristica> Subcaracteristicas { get; }
    IReadOnlyList<MetricaDefinicion> Metricas { get; }
}

/// <summary>Puerto de persistencia de ejecuciones (selección y, en adelante, progreso y resultados).</summary>
public interface IRepositorioEjecuciones
{
    Task AgregarAsync(Ejecucion ejecucion, CancellationToken ct);
    Task<Ejecucion?> ObtenerAsync(Guid id, CancellationToken ct);
    /// <summary>
    /// Persiste contexto y selección. No escribe el avance de las métricas: cada flujo lo guarda con
    /// <see cref="GuardarProgresoMetricaAsync"/> para no sobrescribir el avance de otra métrica desde una copia antigua
    /// (incidencia I-01).
    /// </summary>
    Task ActualizarAsync(Ejecucion ejecucion, CancellationToken ct);
    /// <summary>
    /// Inserta, actualiza o elimina (progreso nulo) solo la fila de avance de (ejecución, métrica) y adelanta la fecha
    /// de actualización de la ejecución.
    /// </summary>
    Task GuardarProgresoMetricaAsync(Guid ejecucionId, string metricaId, ProgresoMetrica? progreso, DateTimeOffset actualizadaEn, CancellationToken ct);
    /// <summary>Ejecuciones más recientes (por última actualización) para reanudar.</summary>
    Task<IReadOnlyList<Ejecucion>> ListarRecientesAsync(int limite, CancellationToken ct);
}

/// <summary>
/// Serializa las operaciones de escritura de una misma métrica dentro de una ejecución y las hace atómicas
/// (evidencia + evaluación + avance). Operaciones de métricas distintas no se bloquean entre sí (incidencia I-01).
/// </summary>
public interface ITransaccionesMetrica
{
    Task<IAmbitoTransaccionMetrica> IniciarAsync(Guid ejecucionId, string metricaId, CancellationToken ct);
}

/// <summary>Ámbito abierto por <see cref="ITransaccionesMetrica"/>: si no se confirma, se revierte al liberarse.</summary>
public interface IAmbitoTransaccionMetrica : IAsyncDisposable
{
    Task ConfirmarAsync(CancellationToken ct);
}

public interface IReloj
{
    DateTimeOffset Ahora { get; }
}

public interface IGeneradorIdentificadores
{
    Guid Nuevo();
}

// Puertos documentales y de datos de demostración: ver PuertosDocumentales.cs (incremento 3).
// Previstos para incrementos posteriores: IExtractorAsistido (LLM, desactivado por defecto), IAnalizadorImagenes.
