using System.Text.Json;
using System.Text.Json.Serialization;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Seleccion;

namespace KEM.Aplicacion.Contratos.V1;

// Estrategia de contratos (ver docs/CONTRATOS.md):
// - Los DTO de transporte viven aquí, versionados por espacio de nombres (V1).
// - Reutilizan los enums y records inmutables del dominio (CodigoSubcaracteristica, IntroduccionMetrica,
//   ResumenSeleccion) para no duplicar contratos; KEM.Web los obtiene vía KEM.Aplicacion sin acoplarse
//   a KEM.Infraestructura.

public static class VersionContratos
{
    public const string Actual = "v1";
}

/// <summary>Característica normativa (Usabilidad, ISO/IEC 25010:2011) y norma de medidas (ISO/IEC 25023:2016).</summary>
public sealed record CaracteristicaRaizDto(string Nombre, string NombreIso, string ModeloCalidad, string NormaMedidas);

public sealed record MetricaDto(
    string Id,
    string Nombre,
    string NombreIso,
    CodigoSubcaracteristica Subcaracteristica,
    int Orden,
    TipoMedida Tipo,
    DisponibilidadMetrica Disponibilidad,
    string? ReferenciaPrototipo,
    string? Formula,
    string? FuenteFormula,
    string VersionMetrica,
    bool TieneIntroduccion,
    IReadOnlyList<string> Pendientes);

public sealed record SubcaracteristicaDto(
    CodigoSubcaracteristica Codigo,
    string Nombre,
    string NombreIso,
    int Orden,
    string? Nota,
    IReadOnlyList<MetricaDto> Metricas,
    string? ProductoEvaluado = null);

public sealed record CatalogoDto(
    string VersionContrato,
    string VersionCatalogo,
    CaracteristicaRaizDto Caracteristica,
    IReadOnlyList<SubcaracteristicaDto> Subcaracteristicas,
    /// <summary>Versiones publicadas del catálogo, todas compatibles (P-08, D-32).</summary>
    IReadOnlyList<VersionCatalogo>? Historial = null);

public sealed record MetricaDetalleDto(MetricaDto Metrica, string NombreSubcaracteristica, IntroduccionMetrica? Introduccion);

public sealed record CrearEjecucionSolicitud(string ProductoSoftware, string? Descripcion, string? Evaluador);

/// <param name="ConfirmarCambiosConResultados">
/// Debe ser true para excluir métricas con avance registrado (si no, 409). El avance se conserva.
/// </param>
public sealed record GuardarSeleccionSolicitud(
    IReadOnlyList<CodigoSubcaracteristica> Subcaracteristicas,
    IReadOnlyList<string> Metricas,
    bool ConfirmarCambiosConResultados = false);

public sealed record ContextoDto(string ProductoSoftware, string? Descripcion, string? Evaluador, OrigenContexto Origen);

public sealed record EjecucionDto(
    Guid Id,
    string VersionContrato,
    ContextoDto Contexto,
    DateTimeOffset CreadaEn,
    DateTimeOffset ActualizadaEn,
    string VersionCatalogo,
    IReadOnlyList<CodigoSubcaracteristica> Subcaracteristicas,
    IReadOnlyList<string> Metricas,
    ResumenSeleccion Resumen);

public sealed record EjecucionResumenDto(
    Guid Id,
    string ProductoSoftware,
    DateTimeOffset ActualizadaEn,
    int MetricasSeleccionadas,
    int MetricasEjecutables,
    int MetricasCompletadas,
    /// <summary>Incremento 9: FasePrevia si la evaluación llegó de la fase previa (su selección no se edita en KEM).</summary>
    OrigenContexto Origen = OrigenContexto.IngresoProvisional);

public sealed record MetricaPanelDto(
    string Id,
    string Nombre,
    string NombreIso,
    DisponibilidadMetrica Disponibilidad,
    EstadoMetricaEjecucion Estado,
    bool Ejecutable,
    bool TieneAvanceConservado,
    DateTimeOffset? ActualizadoEn);

public sealed record SubcaracteristicaPanelDto(
    CodigoSubcaracteristica Codigo,
    string Nombre,
    ProgresoEjecucion Progreso,
    IReadOnlyList<MetricaPanelDto> Metricas);

public sealed record PanelEjecucionDto(
    Guid EjecucionId,
    string VersionContrato,
    ContextoDto Contexto,
    DateTimeOffset ActualizadaEn,
    ProgresoEjecucion Total,
    IReadOnlyList<SubcaracteristicaPanelDto> Subcaracteristicas,
    IReadOnlyList<string> OrdenNavegacion,
    string? SugeridaParaReanudar);

/// <summary>Contexto de navegación de una métrica dentro de una ejecución (acceso directo, anterior/siguiente).</summary>
public sealed record NavegacionMetricaDto(
    Guid EjecucionId,
    string ProductoSoftware,
    MetricaDetalleDto Detalle,
    // null si la subcaracterística de la métrica no está seleccionada en la ejecución.
    EstadoMetricaEjecucion? Estado,
    bool Ejecutable,
    string? Anterior,
    string? Siguiente,
    int Posicion,
    int TotalNavegables);

/// <summary>Opciones JSON compartidas por API y clientes (enums como texto, camelCase).</summary>
public static class OpcionesJsonKem
{
    public static void Configurar(JsonSerializerOptions opciones)
    {
        opciones.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        opciones.PropertyNameCaseInsensitive = true;
        // El discriminador «tipo» de las acciones polimórficas puede llegar en cualquier posición del objeto.
        opciones.AllowOutOfOrderMetadataProperties = true;
        if (!opciones.Converters.OfType<JsonStringEnumConverter>().Any())
            opciones.Converters.Add(new JsonStringEnumConverter());
    }

    public static JsonSerializerOptions Crear()
    {
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configurar(o);
        return o;
    }
}
