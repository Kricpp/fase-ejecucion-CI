using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Metricas;

/// <summary>Par (función, criterio) aún en Pendiente que bloquea el cálculo (D8).</summary>
public sealed record ParPendiente(
    string FuncionId,
    string FuncionNombre,
    string CriterioId,
    string CriterioNombre,
    NivelWcag Nivel,
    IReadOnlyList<PerfilDiscapacidad> PerfilesEvaluadosDelCriterio);

/// <summary>Par (función, criterio) con NoCumple dentro del rango del perfil (para el reporte, sección 10).</summary>
public sealed record Incumplimiento(
    string FuncionId,
    string FuncionNombre,
    string CriterioId,
    string CriterioNombre,
    NivelWcag Nivel,
    string? Observacion,
    string? RutaEvidencia);

/// <summary>Detalle de una función para un perfil: |C_L(f,d)| y usable_L(f,d) (null si no entra en B).</summary>
public sealed record FuncionEnPerfil(string FuncionId, string Nombre, int CriteriosContados, bool? Usable);

/// <summary>
/// Estado de un nivel ≤ NivelObjetivo para un perfil. CriteriosNoCumplidos = número de criterios distintos del
/// nivel con al menos un NoCumple en alguna función.
/// </summary>
public sealed record NivelPerfil(NivelWcag Nivel, EstadoNivel Estado, int CriteriosNoCumplidos);

/// <summary>Textos de presentación del rango; los genera el servidor para que el frontend solo los muestre.</summary>
public static class EtiquetasRango
{
    public static string De(RangoAccesibilidad rango) => rango switch
    {
        RangoAccesibilidad.Basico => "Básico",
        RangoAccesibilidad.Medio => "Medio",
        RangoAccesibilidad.Alto => "Alto",
        RangoAccesibilidad.MuyAlto => "Muy alto",
        RangoAccesibilidad.SinDatos => "Sin datos",
        _ => throw new ArgumentOutOfRangeException(nameof(rango), rango, null),
    };
}

public sealed record MetricaPerfil(
    PerfilDiscapacidad Perfil,
    int A,
    int B,
    double? X21,
    RangoAccesibilidad Rango,
    string RangoEtiqueta,
    IReadOnlyList<NivelPerfil> Niveles,
    bool SinDatos,
    double? Umbral,
    bool? AlcanzaUmbral,
    IReadOnlyList<Incumplimiento> Incumplimientos,
    IReadOnlyList<FuncionEnPerfil> Funciones)
{
    /// <summary>Objetivo declarado frente al rango; lo rellena ServicioEvaluaciones (CalculadorMetricas no lo usa).</summary>
    public Evaluaciones.ComparacionObjetivo? ComparacionObjetivo { get; init; }
}

public sealed record MetricaIdiomas(
    int Requeridos,
    int Implementados,
    double? X22,
    IReadOnlyList<string> Cumplidos,
    IReadOnlyList<string> Faltantes);

public sealed record ResultadoMetricas(
    Guid EvaluacionId,
    NivelWcag NivelObjetivo,
    IReadOnlyList<MetricaPerfil> Perfiles,
    double? X21,
    IReadOnlyList<PerfilDiscapacidad> PerfilesSinDatos,
    MetricaIdiomas Idiomas,
    double? IndiceGeneral,
    double? IndiceGeneralPorcentaje,
    IReadOnlyList<string> Avisos)
{
    /// <summary>Etiqueta elegida al crear la evaluación; la rellena ServicioEvaluaciones.</summary>
    public string? ObjetivoDeclarado { get; init; }
}

public sealed record ResultadoCalculo(ResultadoMetricas? Metricas, IReadOnlyList<ParPendiente> Pendientes)
{
    public bool TienePendientes => Pendientes.Count > 0;
}
