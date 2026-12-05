using System.Globalization;

namespace Accesibilidad.Web.Servicios;

/// <summary>
/// Solo presentación: da formato a los valores que devuelve la API (coma decimal, textos en español).
/// No calcula métricas ni decide rangos.
/// </summary>
public static class Formato
{
    // "es" (español neutro) usa coma decimal: 0,5 y 75 %. "es-PE" usa punto en ICU.
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es");

    public const string SinDatos = "Sin datos";

    /// <summary>Proporción tal como llega (hasta 4 decimales visibles); nula = "Sin datos".</summary>
    public static string Numero(double? v) => v is null ? SinDatos : v.Value.ToString("0.####", Es);

    /// <summary>Porcentaje ya calculado por la API (indiceGeneralPorcentaje).</summary>
    public static string Porcentaje(double? v) => v is null ? SinDatos : v.Value.ToString("0.##", Es) + " %";

    /// <summary>Muestra rangoEtiqueta tal cual; si es nula/vacía o el rango es SinDatos, "Sin datos".</summary>
    public static string Rango(string? rango, string? etiqueta) =>
        string.IsNullOrWhiteSpace(etiqueta) || etiqueta == "SinDatos" || rango == "SinDatos" ? SinDatos : etiqueta;

    /// <summary>Umbral P1: si la API lo devuelve nulo (umbral y alcanzaUmbral), aún no está definido.</summary>
    public static string Umbral(double? umbral, bool? alcanza) =>
        umbral is null && alcanza is null
            ? "Umbral pendiente de definir"
            : $"{Numero(umbral)} · {alcanza switch { true => "alcanzado", false => "no alcanzado", null => SinDatos }}";

    /// <summary>
    /// Idiomas del selector: código ISO 639-1 (lo que se guarda) y nombre en español (lo que se muestra), en orden
    /// alfabético. Incluye quechua, aimara y guaraní por el contexto de la tesis.
    /// </summary>
    public static readonly IReadOnlyList<(string Codigo, string Nombre)> Idiomas = new (string Codigo, string Nombre)[]
    {
        ("ay", "Aimara"), ("de", "Alemán"), ("ar", "Árabe"), ("bn", "Bengalí"), ("ca", "Catalán"), ("cs", "Checo"),
        ("zh", "Chino"), ("ko", "Coreano"), ("da", "Danés"), ("es", "Español"), ("eu", "Euskera"), ("fi", "Finés"),
        ("fr", "Francés"), ("gl", "Gallego"), ("el", "Griego"), ("gn", "Guaraní"), ("he", "Hebreo"), ("hi", "Hindi"),
        ("hu", "Húngaro"), ("id", "Indonesio"), ("en", "Inglés"), ("it", "Italiano"), ("ja", "Japonés"),
        ("ms", "Malayo"), ("nl", "Neerlandés"), ("no", "Noruego"), ("fa", "Persa"), ("pl", "Polaco"),
        ("pt", "Portugués"), ("qu", "Quechua"), ("ro", "Rumano"), ("ru", "Ruso"), ("sw", "Suajili"), ("sv", "Sueco"),
        ("th", "Tailandés"), ("tr", "Turco"), ("uk", "Ucraniano"), ("ur", "Urdu"), ("vi", "Vietnamita"),
    }.OrderBy(i => i.Nombre, StringComparer.Create(Es, CompareOptions.IgnoreNonSpace)).ToList();

    /// <summary>
    /// Nombre completo de un código guardado: "es" → "Español"; con región, "pt-br" → "Portugués (BR)"; un código que
    /// no está en la lista se muestra tal cual (no se inventa el nombre).
    /// </summary>
    public static string Idioma(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo)) return "—";
        var c = codigo.Trim().ToLowerInvariant();
        var guion = c.IndexOf('-');
        var (base_, region) = guion > 0 ? (c[..guion], c[(guion + 1)..]) : (c, "");
        var nombre = Idiomas.FirstOrDefault(i => i.Codigo == base_).Nombre;
        return nombre is null ? codigo.Trim() : region.Length > 0 ? $"{nombre} ({region.ToUpperInvariant()})" : nombre;
    }

    /// <summary>Lista de códigos como nombres, separados por coma ("es;en" → "Español, Inglés").</summary>
    public static string NombresIdiomas(IEnumerable<string> codigos) =>
        codigos.Any() ? string.Join(", ", codigos.Select(Idioma)) : "—";

    /// <summary>Opciones del selector "Nivel objetivo", en orden: (valor que se envía, etiqueta visible).</summary>
    public static readonly IReadOnlyList<(string Valor, string Etiqueta)> Objetivos =
        [("MuyAlto", "Muy alto"), ("Alto", "Alto"), ("Medio", "Medio"), ("Basico", "Básico")];

    /// <summary>Etiqueta visible del objetivo declarado que guarda la API ("MuyAlto" → "Muy alto").</summary>
    public static string Objetivo(string? valor) =>
        Objetivos.FirstOrDefault(o => o.Valor == valor).Etiqueta ?? Texto(valor);

    /// <summary>Solo si hay credenciales guardadas; la API nunca devuelve sus valores.</summary>
    public static string Credenciales(CredencialesAmbienteDto? c) => (c?.TieneUsuario, c?.TieneContrasena) switch
    {
        (true, true) => "usuario guardado · contraseña guardada",
        (true, _) => "usuario guardado",
        (_, true) => "contraseña guardada",
        _ => "No registradas",
    };

    public static string Fecha(DateTime f) => f == default ? "—" : f.ToString("dd/MM/yyyy", Es);

    /// <summary>Fecha corta legible, p. ej. "14 nov 2026".</summary>
    public static string FechaCorta(DateTime f) => f == default ? "—" : f.ToString("d MMM yyyy", Es).Replace(".", "");

    /// <summary>Ícono que acompaña a un valor (nunca se usa solo: siempre va con el texto de <see cref="Valor"/>).</summary>
    public static string IconoValor(string valor) => valor switch
    {
        "Cumple" => "check",
        "NoCumple" => "x",
        "NoAplica" => "menos",
        "Pendiente" => "reloj",
        _ => "circulo",
    };

    public static string SiNo(bool v) => v ? "Sí" : "No";

    public static string Texto(string? v) => string.IsNullOrWhiteSpace(v) ? "—" : v;

    /// <summary>
    /// Función confirmada (entra en la matriz y en el cálculo). "Editada" viene de versiones anteriores, en las que
    /// editar también confirmaba; la API la cuenta igual.
    /// </summary>
    public static bool Confirmada(string? estado) => estado is "Confirmada" or "Editada";

    /// <summary>
    /// Descripción sin el sufijo "Actor: …" que agregaba la versión anterior del extractor. El dato guardado no cambia;
    /// solo deja de mostrarse.
    /// </summary>
    public static string SinActor(string? descripcion) =>
        string.IsNullOrEmpty(descripcion)
            ? ""
            : System.Text.RegularExpressions.Regex.Replace(descripcion, @"\s*Actor:\s*[^.]*\.?\s*$", "").Trim();

    /// <summary>Nombre legible de un perfil devuelto por la API; si no se conoce, el valor tal cual.</summary>
    public static string Perfil(string perfil) => perfil switch
    {
        "Visual" => "Visual",
        "Fisica" => "Física",
        "AuditivaHabla" => "Auditiva-habla",
        "Cognitiva" => "Cognitiva",
        _ => perfil,
    };

    public static string Perfiles(IEnumerable<string> perfiles) => string.Join(", ", perfiles.Select(Perfil));

    /// <summary>Texto legible para Cumple / NoCumple / NoAplica / Pendiente / SinDatos.</summary>
    public static string Valor(string valor) => valor switch
    {
        "Cumple" => "Cumple",
        "NoCumple" => "No cumple",
        "NoAplica" => "No aplica",
        "Pendiente" => "Pendiente",
        "SinDatos" => SinDatos,
        _ => valor,
    };
}
