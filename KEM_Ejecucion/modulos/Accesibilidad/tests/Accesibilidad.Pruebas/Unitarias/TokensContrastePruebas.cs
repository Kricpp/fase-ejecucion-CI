using System.Globalization;
using System.Text.RegularExpressions;

namespace Accesibilidad.Pruebas.Unitarias;

/// <summary>
/// Verifica el sistema de diseño de Accesibilidad.Web (wwwroot/css/tokens.css y app.css):
/// contrastes WCAG 2.2 de los pares de tokens en ambos temas y que las hojas sean CSS bien formado.
/// </summary>
public class TokensContrastePruebas
{
    private static readonly string RaizWeb = Path.Combine(BuscarRaiz(), "src", "Accesibilidad.Web", "wwwroot");

    // (texto o elemento, fondo, mínimo). 4,5:1 para texto (1.4.3); 3:1 para bordes de controles y foco (1.4.11).
    public static readonly TheoryData<string, string, string, double> Pares = CrearPares();

    private static TheoryData<string, string, string, double> CrearPares()
    {
        var pares = new (string, string, double)[]
        {
            ("text", "bg", 4.5), ("text", "surface", 4.5), ("text", "surface-2", 4.5),
            ("text-muted", "bg", 4.5), ("text-muted", "surface", 4.5), ("text-muted", "surface-2", 4.5),
            ("accent-text", "surface", 4.5), ("accent-text", "surface-2", 4.5), ("accent-text", "bg", 4.5),
            ("on-accent", "accent", 4.5), ("on-accent", "accent-hover", 4.5),
            ("on-status", "success", 4.5), ("on-status", "warning", 4.5), ("on-status", "danger", 4.5),
            ("on-status", "info", 4.5), ("on-status", "neutral", 4.5),
            ("success-text", "surface", 4.5), ("warning-text", "surface", 4.5),
            ("danger-text", "surface", 4.5), ("info-text", "surface", 4.5),
            ("control-border", "surface", 3.0), ("control-border", "surface-2", 3.0),
            ("focus", "surface", 3.0), ("focus", "bg", 3.0), ("accent", "surface", 3.0),
        };
        var datos = new TheoryData<string, string, string, double>();
        foreach (var tema in new[] { "dark", "light" })
            foreach (var (a, b, m) in pares)
                datos.Add(tema, a, b, m);
        return datos;
    }

    [Theory]
    [MemberData(nameof(Pares))]
    public void Contraste_de_tokens_cumple_el_minimo(string tema, string primerPlano, string fondo, double minimo)
    {
        var t = Tokens(tema);
        var r = Contraste(t[primerPlano], t[fondo]);
        Assert.True(r >= minimo, $"[{tema}] --{primerPlano} sobre --{fondo}: {r:0.00}:1 (mínimo {minimo}:1)");
    }

    [Fact]
    public void Ambos_temas_definen_las_mismas_variables_de_color()
    {
        Assert.Equal(Tokens("dark").Keys.Order(), Tokens("light").Keys.Order());
    }

    [Fact]
    public void Text_muted_sobre_surface_es_al_menos_4_5_en_tema_oscuro() =>
        Assert.True(Contraste(Tokens("dark")["text-muted"], Tokens("dark")["surface"]) >= 4.5);

    [Theory]
    [InlineData("css/tokens.css")]
    [InlineData("app.css")]
    public void Hojas_de_estilo_tienen_llaves_balanceadas(string archivo)
    {
        var css = SinComentarios(File.ReadAllText(Path.Combine(RaizWeb, archivo)));
        var nivel = 0;
        foreach (var c in css)
        {
            if (c == '{') nivel++;
            if (c == '}') nivel--;
            Assert.True(nivel >= 0, $"{archivo}: llave de cierre sin apertura");
        }
        Assert.Equal(0, nivel);
    }

    [Fact]
    public void App_css_no_usa_colores_fijos_solo_variables()
    {
        var css = SinComentarios(File.ReadAllText(Path.Combine(RaizWeb, "app.css")));
        Assert.DoesNotMatch(new Regex(@"#[0-9A-Fa-f]{3,8}\b"), css);
    }

    // ---- utilidades ----

    private static Dictionary<string, string> Tokens(string tema)
    {
        var css = File.ReadAllText(Path.Combine(RaizWeb, "css", "tokens.css"));
        var m = Regex.Match(css, @"\[data-theme=""" + tema + @"""\]\s*\{(.*?)\}", RegexOptions.Singleline);
        Assert.True(m.Success, $"No se encontró el bloque del tema {tema}");
        return Regex.Matches(m.Groups[1].Value, @"--([\w-]+):\s*(#[0-9A-Fa-f]{6})")
            .ToDictionary(x => x.Groups[1].Value, x => x.Groups[2].Value);
    }

    private static double Contraste(string a, string b)
    {
        double la = Luminancia(a), lb = Luminancia(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminancia(string hex)
    {
        double Canal(int i)
        {
            var c = int.Parse(hex.Substring(i, 2), NumberStyles.HexNumber) / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Canal(1) + 0.7152 * Canal(3) + 0.0722 * Canal(5);
    }

    private static string SinComentarios(string css) => Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);

    private static string BuscarRaiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ModeloAccesibilidad.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("No se encontró ModeloAccesibilidad.sln");
    }
}
