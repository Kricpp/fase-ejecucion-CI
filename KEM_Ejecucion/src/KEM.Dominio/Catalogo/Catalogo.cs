namespace KEM.Dominio.Catalogo;

/// <summary>
/// Códigos estables de las subcaracterísticas de Usabilidad (ISO/IEC 25010:2011) incluidas en la fase de ejecución.
/// Coinciden con las carpetas de <c>Prototipo_KEM</c>. <see cref="Aesthetics"/> es el identificador técnico de
/// «User interface aesthetics» (Estética de la interfaz de usuario); se conserva para no alterar datos ni contratos.
/// </summary>
public enum CodigoSubcaracteristica
{
    AppropriatenessRecognizability = 1,
    Learnability = 2,
    Operability = 3,
    Aesthetics = 4
}

/// <summary>Tipo de medida según ISO/IEC 25023:2016: G (genérica) o S (específica). Se deriva del sufijo del ID.</summary>
public enum TipoMedida
{
    Generica,
    Especifica
}

/// <summary>
/// Disponibilidad real de una métrica. Distingue prototipo disponible de métrica implementada en .NET.
/// </summary>
public enum DisponibilidadMetrica
{
    /// <summary>Métrica conocida (ISO/IEC 25023:2016), sin prototipo recibido y sin implementación.</summary>
    SinPrototipo,
    /// <summary>Existe prototipo HTML de referencia, pero la métrica aún no está implementada en .NET.</summary>
    PrototipoDisponible,
    /// <summary>Métrica implementada en .NET (existe una estrategia registrada).</summary>
    Implementada
}

/// <summary>
/// Raíz del modelo: característica normativa Usabilidad del modelo de calidad ISO/IEC 25010:2011, con medidas de
/// ISO/IEC 25023:2016. La investigación usa el término «capacidad de interacción» para describir el framework, pero la
/// estructura de subcaracterísticas y medidas implementadas corresponde a Usabilidad de ISO/IEC 25010:2011.
/// </summary>
/// <summary>
/// Versión publicada del catálogo (P-08). Cada incremento que cambia el catálogo (disponibilidad, textos, fórmulas
/// verificadas) publica una versión nueva. Las anteriores siguen siendo compatibles: los IDs son estables y nunca se
/// eliminan métricas, de modo que una ejecución guardada con una versión anterior se sigue abriendo y calculando.
/// </summary>
public sealed record VersionCatalogo(string Version, string Incremento, string Cambios);

public sealed record CaracteristicaRaiz(string Nombre, string NombreIso, string ModeloCalidad, string NormaMedidas);

public sealed record Subcaracteristica(
    CodigoSubcaracteristica Codigo,
    string Nombre,
    string NombreIso,
    string CarpetaPrototipo,
    int Orden,
    string? Nota,
    // Producto software evaluado en esta subcaracterística (asignación definitiva de la autora). Cada subcaracterística
    // se consolida con un único producto: la consolidación nunca mezcla productos.
    string? ProductoEvaluado = null);

/// <summary>Definición de una métrica del catálogo de la fase de ejecución.</summary>
public sealed record MetricaDefinicion
{
    public required string Id { get; init; }
    public required string Nombre { get; init; }
    public required string NombreIso { get; init; }
    public required CodigoSubcaracteristica Subcaracteristica { get; init; }
    public required int Orden { get; init; }
    /// <summary>Ruta relativa del prototipo HTML de referencia (null si no hay prototipo).</summary>
    public string? ReferenciaPrototipo { get; init; }
    /// <summary>Fórmula tal como la muestra el prototipo o la norma; null si no se ha verificado.</summary>
    public string? Formula { get; init; }
    /// <summary>Origen de la fórmula/ID (prototipo, ISO, análisis previo) para trazabilidad.</summary>
    public string? FuenteFormula { get; init; }
    public IntroduccionMetrica? Introduccion { get; init; }
    public string VersionMetrica { get; init; } = "0";
    /// <summary>Observaciones y pendientes asociados (p. ej. M-01).</summary>
    public IReadOnlyList<string> Pendientes { get; init; } = [];

    public TipoMedida Tipo => Id.EndsWith("-G", StringComparison.Ordinal) ? TipoMedida.Generica : TipoMedida.Especifica;
    public bool TienePrototipo => ReferenciaPrototipo is not null;
}
