namespace KEM.Aplicacion.Contratos.V1;

// Incremento 9 · Integración con la fase previa (Framework). Contrato v1, documentado en docs/INTEGRACION_FRAMEWORK.md.
// Las medidas se identifican por su ID de ISO/IEC 25023:2016 (p. ej. «ULe-1-G»), el mismo que usa Framework (IsoCode).

/// <summary>Parámetros opcionales para crear la evaluación en el módulo Accesibilidad.</summary>
/// <param name="NivelObjetivo">MuyAlto | Alto | Medio | Basico. Si falta se usa el valor configurado en KEM (y se avisa).</param>
/// <param name="Perfiles">Visual | Fisica | AuditivaHabla | Cognitiva. Si falta se usan los configurados en KEM (y se avisa).</param>
public sealed record OpcionesAccesibilidadSolicitud(string? NivelObjetivo, IReadOnlyList<string>? Perfiles);

/// <summary>
/// Pedido de la fase previa al pulsar «Evaluar». Idempotente por (SistemaOrigen, EvaluacionExternaId): repetirlo
/// devuelve la misma ejecución y reintenta crear las evaluaciones de módulos que hubieran fallado.
/// </summary>
public sealed record IniciarEvaluacionExternaSolicitud(
    string SistemaOrigen,
    string EvaluacionExternaId,
    string ProductoSoftware,
    string? Descripcion,
    string? Evaluador,
    IReadOnlyList<string> Metricas,
    OpcionesAccesibilidadSolicitud? Accesibilidad = null,
    /// <summary>Página de la fase previa a la que vuelve el evaluador (botón «Volver a …» en KEM). Absoluta, http/https.</summary>
    string? UrlRetorno = null);

/// <summary>Estado del vínculo con un módulo integrado.</summary>
/// <param name="Estado">Vinculado (evaluación creada) | Pendiente (no se pudo crear; se reintenta en el próximo pedido).</param>
public sealed record ModuloVinculadoDto(
    string Modulo,
    IReadOnlyList<string> Metricas,
    string Estado,
    string? EvaluacionId,
    string? Url);

public sealed record EvaluacionExternaDto(
    string VersionContrato,
    string SistemaOrigen,
    string EvaluacionExternaId,
    Guid EjecucionId,
    /// <summary>true si este pedido creó la ejecución; false si ya existía.</summary>
    bool Creada,
    /// <summary>URL de KEM.Web a la que debe redirigir la fase previa.</summary>
    string UrlEvaluacion,
    IReadOnlyList<string> MetricasKem,
    IReadOnlyList<ModuloVinculadoDto> Modulos,
    /// <summary>IDs recibidos que no son medidas de Usabilidad conocidas por KEM ni por los módulos.</summary>
    IReadOnlyList<string> MetricasIgnoradas,
    IReadOnlyList<string> Advertencias);

/// <summary>Resultado individual de una medida. X en [0, 1], sin normalizar ni ponderar.</summary>
/// <param name="Fuente">Kem | Accesibilidad | ProteccionErrores.</param>
/// <param name="Estado">Pendiente | EnProgreso | Evaluada | NoAplicable | NoImplementada | NoDisponible (módulo sin respuesta).</param>
public sealed record ResultadoMedidaExternaDto(
    string MetricaId,
    string Subcaracteristica,
    string Fuente,
    string Estado,
    decimal? A,
    decimal? B,
    decimal? X,
    string? Formula,
    string? Detalle);

/// <summary>Promedio aritmético de X de las medidas evaluadas de la subcaracterística (no aplicables y pendientes no cuentan).</summary>
public sealed record ConsolidadoSubcaracteristicaDto(
    string Subcaracteristica,
    string Nombre,
    int Seleccionadas,
    int Evaluadas,
    decimal? Promedio);

public sealed record ResultadosEvaluacionExternaDto(
    string VersionContrato,
    string SistemaOrigen,
    string EvaluacionExternaId,
    Guid EjecucionId,
    DateTimeOffset GeneradoEn,
    /// <summary>true cuando todas las medidas solicitadas están evaluadas o no aplicables.</summary>
    bool Completa,
    IReadOnlyList<ResultadoMedidaExternaDto> Metricas,
    IReadOnlyList<ConsolidadoSubcaracteristicaDto> Subcaracteristicas,
    IReadOnlyList<string> Advertencias);

/// <summary>Vínculo visto desde KEM.Web (panel de la ejecución).</summary>
/// <param name="UrlRetorno">Retorno a la fase previa (la del pedido o la predeterminada); null si no hay.</param>
public sealed record VinculoEjecucionDto(
    string SistemaOrigen,
    string EvaluacionExternaId,
    IReadOnlyList<ModuloVinculadoDto> Modulos,
    string? UrlRetorno = null);

/// <summary>Modo de trabajo de KEM, para que KEM.Web muestre u oculte la creación y la selección manual.</summary>
public sealed record ModoKemDto(bool CreacionManual, string NombreFasePrevia, string? UrlRetornoPredeterminada);

/// <summary>Evaluación recibida de la fase previa, para la portada de KEM.Web en modo conectado.</summary>
public sealed record EvaluacionRecibidaDto(
    Guid EjecucionId,
    string SistemaOrigen,
    string EvaluacionExternaId,
    string ProductoSoftware,
    string? Evaluador,
    DateTimeOffset RecibidaEn,
    DateTimeOffset ActualizadaEn,
    int MetricasSeleccionadas,
    int MetricasEjecutables,
    int MetricasCompletadas,
    int Modulos,
    string? UrlRetorno);
