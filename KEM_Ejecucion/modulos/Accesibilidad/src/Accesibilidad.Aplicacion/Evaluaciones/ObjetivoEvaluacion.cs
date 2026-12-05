using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Evaluaciones;

/// <summary>
/// Comparación por perfil entre lo que el evaluador declaró al crear la evaluación y el rango que obtuvo (D7).
/// Nota = null si coinciden o si el perfil no tiene datos (SinDatos no se compara).
/// </summary>
public sealed record ComparacionObjetivo(
    string ObjetivoDeclarado,
    NivelWcag NivelObjetivoWcag,
    RangoAccesibilidad RangoResultado,
    string RangoEtiqueta,
    string? Nota);

/// <summary>
/// Selector "Nivel objetivo" con etiquetas de negocio. El objetivo declarado se guarda para el reporte; el nivel
/// WCAG es el que se evalúa. Medio y Basico evalúan los dos solo A: Basico es la línea base (se espera no cumplir A).
/// </summary>
public static class ObjetivoEvaluacion
{
    public const string MuyAlto = "MuyAlto";
    public const string Alto = "Alto";
    public const string Medio = "Medio";
    public const string Basico = "Basico";

    public const string NotaSupero = "Resultado superó el objetivo declarado";
    public const string NotaNoAlcanzo = "Resultado no alcanzó el objetivo declarado";

    /// <summary>Valores aceptados, en el orden del selector.</summary>
    public static readonly IReadOnlyList<string> Valores = [MuyAlto, Alto, Medio, Basico];

    /// <summary>
    /// "MuyAlto" → (AAA, "MuyAlto"); "Alto" → (AA, "Alto"); "Medio" → (A, "Medio"); "Basico" → (A, "Basico").
    /// Tolera mayúsculas, tildes y espacios ("Muy alto", "Básico"), como el resto de TextoDominio.
    /// </summary>
    /// <exception cref="ArgumentException">Si el valor es nulo, vacío o no es una de las cuatro etiquetas.</exception>
    public static (NivelWcag Nivel, string ObjetivoDeclarado) MapearObjetivoSeleccionado(string? objetivo) =>
        TextoDominio.Normalizar(objetivo ?? string.Empty) switch
        {
            "muyalto" => (NivelWcag.AAA, MuyAlto),
            "alto" => (NivelWcag.AA, Alto),
            "medio" => (NivelWcag.A, Medio),
            "basico" => (NivelWcag.A, Basico),
            _ => throw new ArgumentException(
                $"Objetivo '{objetivo}' no válido. Valores: {string.Join(", ", Valores)}.", nameof(objetivo)),
        };

    /// <summary>Compara el objetivo declarado con el rango del perfil (orden Basico &lt; Medio &lt; Alto &lt; MuyAlto).</summary>
    public static ComparacionObjetivo Comparar(
        string objetivoDeclarado, NivelWcag nivel, RangoAccesibilidad rango, string rangoEtiqueta)
    {
        var nota = rango == RangoAccesibilidad.SinDatos || Orden(objetivoDeclarado) is not { } esperado
            ? null
            : Orden(rango) switch
            {
                var r when r > esperado => NotaSupero,
                var r when r < esperado => NotaNoAlcanzo,
                _ => null,
            };
        return new ComparacionObjetivo(objetivoDeclarado, nivel, rango, rangoEtiqueta, nota);
    }

    private static int? Orden(string objetivo) => objetivo switch
    {
        Basico => 0,
        Medio => 1,
        Alto => 2,
        MuyAlto => 3,
        _ => null,
    };

    private static int Orden(RangoAccesibilidad rango) => rango switch
    {
        RangoAccesibilidad.Basico => 0,
        RangoAccesibilidad.Medio => 1,
        RangoAccesibilidad.Alto => 2,
        RangoAccesibilidad.MuyAlto => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(rango), rango, null),
    };
}
