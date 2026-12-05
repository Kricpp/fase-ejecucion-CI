namespace Accesibilidad.Dominio;

/// <summary>
/// Criterio de éxito WCAG 2.2 del catálogo (Ficha › "Insumos" › Catálogo de 86 criterios).
/// La asignación a perfiles es "de trabajo" (P5).
/// </summary>
public sealed class Criterio
{
    public Criterio(
        string id,
        string nombreEs,
        string nombreEn,
        NivelWcag nivel,
        IReadOnlyCollection<PerfilDiscapacidad> perfiles,
        string pregunta,
        string comoVerificar,
        string recomendacion)
    {
        Id = id;
        NombreEs = nombreEs;
        NombreEn = nombreEn;
        Nivel = nivel;
        Perfiles = perfiles;
        Pregunta = pregunta;
        ComoVerificar = comoVerificar;
        Recomendacion = recomendacion;
    }

    /// <summary>Número del criterio, p. ej. "1.1.1".</summary>
    public string Id { get; }
    public string NombreEs { get; }
    public string NombreEn { get; }
    public NivelWcag Nivel { get; }
    public IReadOnlyCollection<PerfilDiscapacidad> Perfiles { get; }
    public string Pregunta { get; }
    public string ComoVerificar { get; }

    /// <summary>Se expone en la API; no interviene en ningún cálculo.</summary>
    public string Recomendacion { get; }

    /// <summary>D4: el criterio está dentro del rango acumulativo del nivel objetivo.</summary>
    public bool EstaDentroDe(NivelWcag nivelObjetivo) => Nivel <= nivelObjetivo;

    public bool PerteneceA(PerfilDiscapacidad perfil) => Perfiles.Contains(perfil);

    public bool PerteneceAAlguno(IEnumerable<PerfilDiscapacidad> perfiles) => perfiles.Any(PerteneceA);
}
