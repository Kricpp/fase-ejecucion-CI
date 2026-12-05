using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Errores;
using KEM.Aplicacion.Metricas;
using KEM.Aplicacion.Puertos;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Seleccion;

namespace KEM.Aplicacion.Servicios;

/// <summary>Casos de uso de consulta del catálogo con disponibilidad real.</summary>
public sealed class ServicioCatalogo(ICatalogoMetricas catalogo, IRegistroEstrategiasMetrica registro)
{
    public string VersionCatalogo => catalogo.Version;

    /// <summary>True si la versión fue publicada por este catálogo (todas las publicadas son compatibles, D-32).</summary>
    public bool EsVersionCompatible(string? version) =>
        version is not null && catalogo.Historial.Any(v => string.Equals(v.Version, version, StringComparison.Ordinal));

    public CatalogoDto ObtenerCatalogo()
    {
        var subcaracteristicas = catalogo.Subcaracteristicas
            .OrderBy(s => s.Orden)
            .Select(s => new SubcaracteristicaDto(
                s.Codigo, s.Nombre, s.NombreIso, s.Orden, s.Nota,
                catalogo.Metricas
                    .Where(m => m.Subcaracteristica == s.Codigo)
                    .OrderBy(m => m.Orden)
                    .Select(AMetricaDto)
                    .ToList(),
                s.ProductoEvaluado))
            .ToList();

        return new CatalogoDto(
            VersionContratos.Actual,
            catalogo.Version,
            new CaracteristicaRaizDto(catalogo.Caracteristica.Nombre, catalogo.Caracteristica.NombreIso,
                catalogo.Caracteristica.ModeloCalidad, catalogo.Caracteristica.NormaMedidas),
            subcaracteristicas,
            catalogo.Historial);
    }

    public MetricaDetalleDto ObtenerMetrica(string id)
    {
        var metrica = catalogo.Metricas.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal))
                      ?? throw new RecursoNoEncontrado($"La métrica '{id}' no existe en el catálogo.");
        var sub = catalogo.Subcaracteristicas.First(s => s.Codigo == metrica.Subcaracteristica);
        return new MetricaDetalleDto(AMetricaDto(metrica), sub.Nombre, metrica.Introduccion);
    }

    /// <summary>Métricas en orden de presentación (subcaracterística y métrica), con disponibilidad real.</summary>
    public IReadOnlyList<MetricaSeleccionable> CatalogoSeleccionable() =>
        catalogo.Metricas
            .OrderBy(m => catalogo.Subcaracteristicas.First(s => s.Codigo == m.Subcaracteristica).Orden)
            .ThenBy(m => m.Orden)
            .Select(m => new MetricaSeleccionable(m.Id, m.Subcaracteristica, Disponibilidad(m)))
            .ToList();

    public MetricaDefinicion? Definicion(string id) =>
        catalogo.Metricas.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal));

    public string NombreSubcaracteristica(CodigoSubcaracteristica codigo) =>
        catalogo.Subcaracteristicas.First(s => s.Codigo == codigo).Nombre;

    public DisponibilidadMetrica Disponibilidad(MetricaDefinicion m) =>
        registro.EstaImplementada(m.Id) ? DisponibilidadMetrica.Implementada
        : m.TienePrototipo ? DisponibilidadMetrica.PrototipoDisponible
        : DisponibilidadMetrica.SinPrototipo;

    private MetricaDto AMetricaDto(MetricaDefinicion m) => new(
        m.Id, m.Nombre, m.NombreIso, m.Subcaracteristica, m.Orden, m.Tipo, Disponibilidad(m),
        m.ReferenciaPrototipo, m.Formula, m.FuenteFormula, m.VersionMetrica,
        m.Introduccion is not null, m.Pendientes);
}
