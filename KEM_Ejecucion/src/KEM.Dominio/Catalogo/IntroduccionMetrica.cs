namespace KEM.Dominio.Catalogo;

/// <summary>Tipo semántico de una sección del cuadro introductorio (para iconografía y orden).</summary>
public enum TipoSeccionIntroduccion
{
    Objetivo,
    QuienEvalua,
    Navegacion,
    Pasos,
    RequisitosPrevios,
    EntradasEvidencias,
    Criterio,
    Otro
}

/// <summary>
/// Sección del cuadro introductorio. <see cref="Titulo"/> conserva el encabezado exacto del prototipo
/// (p. ej. "¿Quién debe evaluar?"), y el contenido conserva el texto original.
/// </summary>
public sealed record SeccionIntroduccion(
    TipoSeccionIntroduccion Tipo,
    string Titulo,
    string? Texto,
    IReadOnlyList<string> Items);

public sealed record VariableFormula(string Simbolo, string Descripcion);

public sealed record FormulaIntroduccion(string Expresion, IReadOnlyList<VariableFormula> Variables);

/// <summary>
/// Metadatos del cuadro introductorio ("Indicaciones") de una métrica, extraídos literalmente del prototipo.
/// Solo contiene los campos que el original muestra; los ausentes quedan en null/vacío.
/// </summary>
public sealed record IntroduccionMetrica
{
    /// <summary>Línea superior (eyebrow) del original, p. ej. "Operabilidad · UOp-5-S".</summary>
    public string? Encabezado { get; init; }
    public required string Titulo { get; init; }
    public string? Subtitulo { get; init; }
    public string? Resumen { get; init; }
    public IReadOnlyList<SeccionIntroduccion> Secciones { get; init; } = [];
    public FormulaIntroduccion? Formula { get; init; }
    public string? NotaFinal { get; init; }
    /// <summary>Texto del botón de cierre en el original (p. ej. "Entendido").</summary>
    public string? TextoAccion { get; init; }
    /// <summary>Fuente literal: archivo y bloque del prototipo.</summary>
    public required string Fuente { get; init; }
}
