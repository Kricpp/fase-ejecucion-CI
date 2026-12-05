using System.Globalization;
using System.Text;
using Accesibilidad.Aplicacion.Configuracion;
using Accesibilidad.Aplicacion.Metricas;
using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Reportes;

public sealed record EncabezadoReporte(
    Guid EvaluacionId,
    string Sistema,
    string UrlAmbiente,
    DateTime Fecha,
    string Evaluador,
    string DocumentoOrigen,
    NivelWcag NivelObjetivo,
    IReadOnlyList<PerfilDiscapacidad> PerfilesEvaluados,
    int FuncionesEvaluadas,
    int FuncionesDescartadas)
{
    /// <summary>Etiqueta elegida al crear la evaluación; la rellena ServicioEvaluaciones.</summary>
    public string? ObjetivoDeclarado { get; init; }

    /// <summary>Nivel WCAG que se evaluó (igual a NivelObjetivo), junto al objetivo declarado.</summary>
    public NivelWcag? NivelObjetivoWcag { get; init; }
}

public sealed record PerfilReporte(
    PerfilDiscapacidad Perfil,
    int A,
    int B,
    double? X21,
    bool SinDatos,
    RangoAccesibilidad Rango,
    string RangoEtiqueta,
    IReadOnlyList<NivelPerfil> Niveles,
    double? Umbral,
    bool? AlcanzaUmbral,
    IReadOnlyList<Incumplimiento> NoCumple)
{
    /// <summary>Objetivo declarado frente al rango del perfil; la rellena ServicioEvaluaciones.</summary>
    public Evaluaciones.ComparacionObjetivo? ComparacionObjetivo { get; init; }
}

public sealed record IdiomasReporte(int Requeridos, int Implementados, double? X22, IReadOnlyList<string> Cumplidos, IReadOnlyList<string> Faltantes);

/// <summary>Reporte de salida (sección 10 del encargo; Ficha › "Reporte de salida").</summary>
public sealed record ReporteEvaluacion(
    EncabezadoReporte Evaluacion,
    IReadOnlyList<PerfilReporte> Perfiles,
    double? X21,
    IReadOnlyList<PerfilDiscapacidad> PerfilesSinDatos,
    IdiomasReporte Idiomas,
    double? IndiceGeneral,
    double? IndiceGeneralPorcentaje,
    IReadOnlyList<string> Avisos,
    IReadOnlyList<PendienteModelo> PendientesAbiertos);

/// <summary>Arma el reporte a partir de las métricas y lo serializa a CSV. No calcula nada nuevo.</summary>
public sealed class GeneradorReporte
{
    private readonly ConfiguracionMetricas _config;

    public GeneradorReporte(ConfiguracionMetricas config) => _config = config;

    public ReporteEvaluacion Generar(Evaluacion evaluacion, ResultadoMetricas m)
    {
        var dec = _config.DecimalesReporte;
        double? R(double? v, int d) => v.HasValue ? Math.Round(v.Value, d, MidpointRounding.AwayFromZero) : null;

        var encabezado = new EncabezadoReporte(
            evaluacion.Id, evaluacion.Sistema, evaluacion.UrlAmbiente, evaluacion.Fecha, evaluacion.Evaluador,
            evaluacion.DocumentoOrigen, evaluacion.NivelObjetivo, evaluacion.PerfilesEvaluados.Distinct().ToList(),
            evaluacion.FuncionesEvaluables.Count(),
            evaluacion.Funciones.Count(f => f.Estado == EstadoFuncion.Descartada));

        var perfiles = m.Perfiles.Select(p => new PerfilReporte(
            p.Perfil, p.A, p.B, R(p.X21, dec), p.SinDatos, p.Rango, p.RangoEtiqueta, p.Niveles,
            p.Umbral, p.AlcanzaUmbral, p.Incumplimientos)).ToList();

        var idiomas = new IdiomasReporte(
            m.Idiomas.Requeridos, m.Idiomas.Implementados, R(m.Idiomas.X22, dec), m.Idiomas.Cumplidos, m.Idiomas.Faltantes);

        return new ReporteEvaluacion(
            encabezado, perfiles, R(m.X21, dec), m.PerfilesSinDatos, idiomas,
            R(m.IndiceGeneral, dec), R(m.IndiceGeneralPorcentaje, Math.Max(dec - 2, 0)),
            m.Avisos, PendientesModelo.Abiertos(_config));
    }

    /// <summary>
    /// CSV "largo" (RFC 4180, separador coma, punto decimal): seccion, perfil, indicador, valor, detalle.
    /// </summary>
    public static string ACsv(ReporteEvaluacion r)
    {
        var sb = new StringBuilder();
        void Fila(string seccion, string perfil, string indicador, string valor, string detalle = "") =>
            sb.Append(Campo(seccion)).Append(',').Append(Campo(perfil)).Append(',').Append(Campo(indicador))
              .Append(',').Append(Campo(valor)).Append(',').Append(Campo(detalle)).Append("\r\n");

        Fila("seccion", "perfil", "indicador", "valor", "detalle");
        var e = r.Evaluacion;
        Fila("evaluacion", "", "evaluacion_id", e.EvaluacionId.ToString());
        Fila("evaluacion", "", "sistema", e.Sistema);
        Fila("evaluacion", "", "url_ambiente", e.UrlAmbiente);
        Fila("evaluacion", "", "fecha", e.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Fila("evaluacion", "", "evaluador", e.Evaluador);
        Fila("evaluacion", "", "nivel_objetivo", e.NivelObjetivo.ToString());
        Fila("evaluacion", "", "funciones_evaluadas", e.FuncionesEvaluadas.ToString(CultureInfo.InvariantCulture));

        foreach (var p in r.Perfiles)
        {
            var nombre = p.Perfil.ToString();
            Fila("perfil", nombre, "A", p.A.ToString(CultureInfo.InvariantCulture));
            Fila("perfil", nombre, "B", p.B.ToString(CultureInfo.InvariantCulture));
            Fila("perfil", nombre, "X21_d", Num(p.X21), p.SinDatos ? "sin datos" : "");
            Fila("perfil", nombre, "rango", p.Rango.ToString(), p.RangoEtiqueta);
            // Una fila por perfil y nivel ≤ NivelObjetivo: indicador = nivel, valor = estado.
            foreach (var n in p.Niveles)
                Fila("nivel", nombre, n.Nivel.ToString(), n.Estado.ToString(),
                    $"criterios_no_cumplidos={n.CriteriosNoCumplidos.ToString(CultureInfo.InvariantCulture)}");
            Fila("perfil", nombre, "umbral", Num(p.Umbral), p.AlcanzaUmbral switch
            {
                true => "alcanza",
                false => "no alcanza",
                null => "sin umbral (P1)",
            });
            foreach (var i in p.NoCumple)
            {
                Fila("no_cumple", nombre, $"{i.FuncionId} / {i.CriterioId}", "NoCumple",
                    $"{i.FuncionNombre} | {i.CriterioNombre} ({i.Nivel}) | {i.Observacion}");
            }
        }

        Fila("global", "", "X21", Num(r.X21),
            r.PerfilesSinDatos.Count > 0 ? "sin datos: " + string.Join("; ", r.PerfilesSinDatos) : "");
        Fila("idiomas", "", "X22", Num(r.Idiomas.X22),
            $"{r.Idiomas.Implementados} de {r.Idiomas.Requeridos} requeridos");
        Fila("idiomas", "", "cumplidos", string.Join(";", r.Idiomas.Cumplidos));
        Fila("idiomas", "", "faltantes", string.Join(";", r.Idiomas.Faltantes));
        Fila("global", "", "indice_general", Num(r.IndiceGeneral));
        Fila("global", "", "indice_general_porcentaje", Num(r.IndiceGeneralPorcentaje));
        foreach (var a in r.Avisos) Fila("aviso", "", "", "", a);
        foreach (var p in r.PendientesAbiertos) Fila("pendiente_modelo", "", p.Codigo, "abierto", p.Descripcion);
        return sb.ToString();
    }

    private static string Num(double? v) => v?.ToString("0.####", CultureInfo.InvariantCulture) ?? "";

    private static string Campo(string? v)
    {
        v ??= "";
        return v.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }
}
