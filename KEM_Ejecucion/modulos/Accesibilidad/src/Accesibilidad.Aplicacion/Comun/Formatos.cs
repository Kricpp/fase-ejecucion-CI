using System.Text.RegularExpressions;

namespace Accesibilidad.Aplicacion.Comun;

public static partial class Formatos
{
    /// <summary>Id de función: va en la URL, así que solo letras, dígitos, punto, guion y guion bajo.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9._-]{1,50}$")]
    public static partial Regex IdFuncion();

    /// <summary>Código de idioma estilo BCP 47 simplificado: "es", "en", "pt-BR", "quz".</summary>
    [GeneratedRegex(@"^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$")]
    public static partial Regex CodigoIdioma();

    /// <summary>BCP 47 no distingue mayúsculas: se guarda todo en minúsculas ("pt-BR" → "pt-br").</summary>
    public static string NormalizarIdioma(string codigo) => codigo.Trim().ToLowerInvariant();
}
