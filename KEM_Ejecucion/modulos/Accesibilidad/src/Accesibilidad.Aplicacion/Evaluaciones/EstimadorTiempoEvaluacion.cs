using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Evaluaciones;

/// <summary>Un nivel WCAG dentro del desglose de un perfil: lo que agrega ese nivel y el total hasta él.</summary>
public sealed record TramoNivel(NivelWcag Nivel, TimeSpan Incremental, TimeSpan Acumulado);

/// <summary>
/// Tiempo estimado de una evaluación completa según la prueba piloto de accesibilidad (WCAG 2.2) de noviembre de 2026.
/// El Excel del piloto registró duraciones en formato MM:SS: la tabla guarda esas duraciones (330 = 5 min 30 seg).
/// Es informativo: no interviene en ninguna métrica.
/// </summary>
public sealed class EstimadorTiempoEvaluacion
{
    public const string FuentePiloto = "Prueba piloto de accesibilidad, noviembre 2026";

    /// <summary>Duración acumulada medida en el piloto hasta cada nivel (incluye los anteriores).</summary>
    private static readonly IReadOnlyDictionary<(PerfilDiscapacidad Perfil, NivelWcag Nivel), TimeSpan> Acumulados =
        new Dictionary<(PerfilDiscapacidad, NivelWcag), TimeSpan>
        {
            [(PerfilDiscapacidad.Visual, NivelWcag.A)] = TimeSpan.FromSeconds(330),
            [(PerfilDiscapacidad.Visual, NivelWcag.AA)] = TimeSpan.FromSeconds(570),
            [(PerfilDiscapacidad.Visual, NivelWcag.AAA)] = TimeSpan.FromSeconds(690),
            [(PerfilDiscapacidad.Fisica, NivelWcag.A)] = TimeSpan.FromSeconds(230),
            [(PerfilDiscapacidad.Fisica, NivelWcag.AA)] = TimeSpan.FromSeconds(400),
            [(PerfilDiscapacidad.Fisica, NivelWcag.AAA)] = TimeSpan.FromSeconds(490),
            [(PerfilDiscapacidad.AuditivaHabla, NivelWcag.A)] = TimeSpan.FromSeconds(60),
            [(PerfilDiscapacidad.AuditivaHabla, NivelWcag.AA)] = TimeSpan.FromSeconds(75),
            [(PerfilDiscapacidad.AuditivaHabla, NivelWcag.AAA)] = TimeSpan.FromSeconds(120),
            [(PerfilDiscapacidad.Cognitiva, NivelWcag.A)] = TimeSpan.FromSeconds(180),
            [(PerfilDiscapacidad.Cognitiva, NivelWcag.AA)] = TimeSpan.FromSeconds(330),
            [(PerfilDiscapacidad.Cognitiva, NivelWcag.AAA)] = TimeSpan.FromSeconds(540),
        };

    /// <summary>Suma, por perfil, la duración acumulada hasta el nivel objetivo. Perfiles repetidos cuentan una vez.</summary>
    public TimeSpan TiempoEstimado(IReadOnlyCollection<PerfilDiscapacidad> perfiles, NivelWcag nivel) =>
        perfiles.Distinct().Aggregate(TimeSpan.Zero, (total, p) => total + Acumulado(p, nivel));

    /// <summary>Un tramo por nivel, de A hasta el objetivo. El incremental de A es su acumulado.</summary>
    public IReadOnlyList<TramoNivel> DesglosePorPerfil(PerfilDiscapacidad perfil, NivelWcag nivel)
    {
        var tramos = new List<TramoNivel>();
        var anterior = TimeSpan.Zero;
        foreach (var n in Enum.GetValues<NivelWcag>().Where(n => n <= nivel).Order())
        {
            var acumulado = Acumulado(perfil, n);
            tramos.Add(new TramoNivel(n, acumulado - anterior, acumulado));
            anterior = acumulado;
        }
        return tramos;
    }

    /// <summary>
    /// Texto corto de una duración: "menos de 30 seg" (&lt; 30 s), "45 seg" (&lt; 1 min), "5 min 30 seg" / "15 min"
    /// (&lt; 1 h) y "1 h 5 min" / "2 h" solo desde 1 hora.
    /// </summary>
    public static string FormatearTiempo(TimeSpan t) =>
        t.TotalSeconds < 30 ? "menos de 30 seg" : FormatearIncremento(t);

    /// <summary>
    /// Igual que <see cref="FormatearTiempo"/> pero sin el umbral de 30 s, para lo que agrega un nivel ("15 seg más"):
    /// un incremento corto se informa exacto.
    /// </summary>
    public static string FormatearIncremento(TimeSpan t)
    {
        var segundos = (long)Math.Max(0, Math.Round(t.TotalSeconds));
        if (segundos < 60) return $"{segundos} seg";
        if (segundos < 3600)
        {
            var (m, s) = (segundos / 60, segundos % 60);
            return s == 0 ? $"{m} min" : $"{m} min {s} seg";
        }
        var (h, min) = (segundos / 3600, segundos % 3600 / 60);
        return min == 0 ? $"{h} h" : $"{h} h {min} min";
    }

    private static TimeSpan Acumulado(PerfilDiscapacidad perfil, NivelWcag nivel) =>
        Acumulados.TryGetValue((perfil, nivel), out var duracion)
            ? duracion
            : throw new ArgumentOutOfRangeException(nameof(perfil), $"{perfil}/{nivel}", "El perfil o nivel no está en la tabla del piloto.");
}

/// <summary>Tramo del contrato JSON: segundos enteros y el texto ya formateado (la Web no calcula).</summary>
public sealed record TramoTiempoDto(NivelWcag Nivel, int SegundosIncremental, int SegundosAcumulado, string TextoIncremental);

public sealed record DesglosePerfilDto(PerfilDiscapacidad Perfil, int SegundosTotal, string TextoTotal, IReadOnlyList<TramoTiempoDto> Tramos);

public sealed record TiempoEstimadoDto(int Segundos, string Texto, string Fuente, IReadOnlyList<DesglosePerfilDto> Desglose);
