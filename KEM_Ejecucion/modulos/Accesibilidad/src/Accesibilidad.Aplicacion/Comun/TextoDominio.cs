using System.Globalization;
using System.Text;
using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Comun;

/// <summary>
/// Conversión tolerante de texto a enumeraciones del dominio: ignora mayúsculas, tildes, espacios y guiones
/// ("Física", "fisica", "Auditiva-habla", "No cumple"…). Rechaza números para no aceptar valores como "7".
/// </summary>
public static class TextoDominio
{
    public static bool TryPerfil(string? texto, out PerfilDiscapacidad perfil) =>
        TryEnum(texto, out perfil, ("auditiva", PerfilDiscapacidad.AuditivaHabla));

    public static bool TryValor(string? texto, out ValorRespuesta valor) => TryEnum(texto, out valor);

    public static bool TryEstado(string? texto, out EstadoFuncion estado) => TryEnum(texto, out estado);

    /// <summary>Nivel WCAG exacto: "A", "AA" o "AAA" (sin distinguir mayúsculas).</summary>
    public static bool TryNivel(string? texto, out NivelWcag nivel)
    {
        nivel = default;
        switch (texto?.Trim().ToUpperInvariant())
        {
            case "A": nivel = NivelWcag.A; return true;
            case "AA": nivel = NivelWcag.AA; return true;
            case "AAA": nivel = NivelWcag.AAA; return true;
            default: return false;
        }
    }

    public static string Normalizar(string texto)
    {
        var descompuesto = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesto.Length);
        foreach (var ch in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }

    public static string Valores<T>() where T : struct, Enum => string.Join(", ", Enum.GetNames<T>());

    private static bool TryEnum<T>(string? texto, out T valor, params (string alias, T valor)[] alias)
        where T : struct, Enum
    {
        valor = default;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var n = Normalizar(texto);
        if (n.Length == 0 || n.All(char.IsDigit)) return false;
        foreach (var nombre in Enum.GetNames<T>())
        {
            if (Normalizar(nombre) == n)
            {
                valor = Enum.Parse<T>(nombre);
                return true;
            }
        }
        foreach (var (a, v) in alias)
        {
            if (a == n)
            {
                valor = v;
                return true;
            }
        }
        return false;
    }
}
