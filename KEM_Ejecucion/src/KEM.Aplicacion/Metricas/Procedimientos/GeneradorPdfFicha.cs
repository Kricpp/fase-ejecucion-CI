using System.Globalization;
using System.Text;

namespace KEM.Aplicacion.Metricas.Procedimientos;

/// <summary>
/// Generador PDF 1.4 propio, sin bibliotecas, portado de <c>buildFichaPDF</c> del prototipo M5 (UOp-5-S): Helvetica y
/// Helvetica-Bold con codificación WinAnsi, A4, márgenes de 43 pt, ajuste de líneas con las tablas de anchos AFM del
/// prototipo, encabezado «KEM · {etiqueta}» y pie «{pie}» con número de página. Texto como cadenas hexadecimales.
/// </summary>
public sealed class GeneradorPdfFicha
{
    public const double AnchoPagina = 595.28, AltoPagina = 841.89, Margen = 43;
    private const double Ancho = AnchoPagina - 2 * Margen;
    private const string ColorTexto = "0.11 0.15 0.24", ColorSuave = "0.42 0.46 0.54", ColorPrimario = "0.31 0.27 0.90";

    // Mapa WinAnsi (cp1252) de los caracteres fuera de Latin-1 (cpMap del prototipo).
    private static readonly Dictionary<int, int> Cp1252 = new()
    {
        [0x20AC] = 128,
        [0x201A] = 130,
        [0x0192] = 131,
        [0x201E] = 132,
        [0x2026] = 133,
        [0x2020] = 134,
        [0x2021] = 135,
        [0x02C6] = 136,
        [0x2030] = 137,
        [0x0160] = 138,
        [0x2039] = 139,
        [0x0152] = 140,
        [0x017D] = 142,
        [0x2018] = 145,
        [0x2019] = 146,
        [0x201C] = 147,
        [0x201D] = 148,
        [0x2022] = 149,
        [0x2013] = 150,
        [0x2014] = 151,
        [0x02DC] = 152,
        [0x2122] = 153,
        [0x0161] = 154,
        [0x203A] = 155,
        [0x0153] = 156,
        [0x017E] = 158,
        [0x0178] = 159,
    };

    // Anchos AFM (1/1000 em) por código WinAnsi: Helvetica y Helvetica-Bold (tablas «widths» del prototipo; 0 = 556).
    private static readonly int[] AnchosNormal =
    [
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584, 761,
        556, 0, 222, 556, 333, 1000, 556, 556, 333, 1000, 667, 333, 1000, 0, 611, 0,
        0, 222, 222, 333, 333, 350, 556, 1000, 333, 1000, 500, 333, 944, 0, 500, 667,
        278, 333, 556, 556, 556, 556, 260, 556, 333, 737, 370, 556, 584, 333, 737, 333,
        400, 584, 333, 333, 333, 556, 537, 278, 333, 333, 365, 556, 834, 834, 834, 611,
        667, 667, 667, 667, 667, 667, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
        722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
        556, 556, 556, 556, 556, 556, 889, 500, 556, 556, 556, 556, 278, 278, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 584, 611, 556, 556, 556, 556, 500, 556, 500,
    ];

    private static readonly int[] AnchosNegrita =
    [
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
        975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
        333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
        611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584, 761,
        556, 0, 278, 556, 500, 1000, 556, 556, 333, 1000, 667, 333, 1000, 0, 611, 0,
        0, 278, 278, 500, 500, 350, 556, 1000, 333, 1000, 556, 333, 944, 0, 500, 667,
        278, 333, 556, 556, 556, 556, 280, 556, 333, 737, 370, 556, 584, 333, 737, 333,
        400, 584, 333, 333, 333, 611, 556, 278, 333, 333, 365, 556, 834, 834, 834, 611,
        722, 722, 722, 722, 722, 722, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
        722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
        556, 556, 556, 556, 556, 556, 889, 556, 556, 556, 556, 556, 278, 278, 278, 278,
        611, 611, 611, 611, 611, 611, 611, 584, 611, 611, 611, 611, 611, 556, 611, 556,
    ];

    private readonly string _etiqueta, _pie;
    private readonly List<string> _paginas = [];
    private readonly StringBuilder _flujo = new();
    private double _y;
    private int _pagina;

    /// <param name="etiqueta">Texto junto al logotipo (p. ej. «OPERABILIDAD  /  UOp-5-S»).</param>
    /// <param name="pie">Pie de página (p. ej. «KEM | UOp-5-S | Ficha de observación»).</param>
    public GeneradorPdfFicha(string etiqueta, string pie)
    {
        _etiqueta = etiqueta;
        _pie = pie;
        NuevaPagina();
    }

    private static string N(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    private static int Codigo(Rune r) =>
        Cp1252.TryGetValue(r.Value, out var c) ? c : r.Value <= 255 ? r.Value : 63;

    private static string Seguro(string? s) => (s ?? "").Normalize(NormalizationForm.FormC);

    private static string Hex(string s)
    {
        var sb = new StringBuilder();
        foreach (var r in Seguro(s).EnumerateRunes()) sb.Append(Codigo(r).ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    private static double AnchoTexto(string s, double tam, bool negrita)
    {
        var t = negrita ? AnchosNegrita : AnchosNormal;
        var n = 0;
        foreach (var r in s.EnumerateRunes()) { var w = t[Codigo(r)]; n += w == 0 ? 556 : w; }
        return n * tam / 1000;
    }

    private void Texto(string s, double x, double y, double tam = 10, bool negrita = false, string color = ColorTexto) =>
        _flujo.Append($"BT /{(negrita ? "F2" : "F1")} {tam.ToString(CultureInfo.InvariantCulture)} Tf {color} rg 1 0 0 1 {N(x)} {N(AltoPagina - y)} Tm <{Hex(s)}> Tj ET\n");

    private void Linea(double y, string color = "0.88 0.89 0.93") =>
        _flujo.Append($"{color} RG 0.6 w {Margen.ToString(CultureInfo.InvariantCulture)} {N(AltoPagina - y)} m {N(AnchoPagina - Margen)} {N(AltoPagina - y)} l S\n");

    private void CerrarPagina()
    {
        if (_flujo.Length == 0) return;
        Linea(AltoPagina - 42);
        Texto(_pie, Margen, AltoPagina - 26, 8, false, ColorSuave);
        Texto(_pagina.ToString(CultureInfo.InvariantCulture), AnchoPagina - Margen - 12, AltoPagina - 26, 8);
        _paginas.Add(_flujo.ToString());
        _flujo.Clear();
    }

    private void NuevaPagina()
    {
        CerrarPagina();
        _pagina++;
        _y = 48;
        Texto("KEM", Margen, _y, 16, true, ColorPrimario);
        Texto(_etiqueta, Margen + 65, _y, 9, true, ColorSuave);
        Linea(_y + 13);
        _y += 40;
    }

    /// <summary>Salta de página si no caben <paramref name="alto"/> puntos (reserva 62 pt para el pie).</summary>
    public void Asegurar(double alto)
    {
        if (_y + alto > AltoPagina - 62) NuevaPagina();
    }

    /// <summary>Línea separadora en la posición actual y avance (registro por función).</summary>
    public void Separador(double avance)
    {
        Linea(_y);
        _y += avance;
    }

    public void Espacio(double avance) => _y += avance;

    private static List<string> Ajustar(string s, double tam, bool negrita, double maximo)
    {
        var lineas = new List<string>();
        foreach (var parrafo in Seguro(s).Split('\n').Select(p => p.TrimEnd('\r')))
        {
            if (parrafo.Trim().Length == 0) { lineas.Add(""); continue; }
            var actual = "";
            foreach (var palabra in parrafo.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (AnchoTexto(palabra, tam, negrita) > maximo)
                {
                    if (actual.Length > 0) { lineas.Add(actual); actual = ""; }
                    var parte = "";
                    foreach (var r in palabra.EnumerateRunes())
                    {
                        var ch = r.ToString();
                        if (AnchoTexto(parte + ch, tam, negrita) > maximo) { lineas.Add(parte); parte = ""; }
                        parte += ch;
                    }
                    actual = parte;
                }
                else if (actual.Length > 0 && AnchoTexto(actual + " " + palabra, tam, negrita) > maximo)
                {
                    lineas.Add(actual);
                    actual = palabra;
                }
                else actual = actual.Length > 0 ? actual + " " + palabra : palabra;
            }
            if (actual.Length > 0) lineas.Add(actual);
        }
        return lineas;
    }

    public void Parrafo(string s, double tam = 10, bool negrita = false, string color = ColorTexto, double separacion = 6, double sangria = 0)
    {
        foreach (var t in Ajustar(s, tam, negrita, Ancho - sangria))
        {
            Asegurar(tam * 1.45);
            Texto(t, Margen + sangria, _y, tam, negrita, color);
            _y += tam * 1.45;
        }
        _y += separacion;
    }

    public void Seccion(string s)
    {
        Asegurar(42);
        _y += 7;
        Parrafo(s, 12, true, ColorPrimario, 9);
    }

    public void Campo(string etiqueta, string? valor)
    {
        Asegurar(48);
        Parrafo(etiqueta, 8, true, ColorSuave, 1);
        Parrafo(string.IsNullOrEmpty(valor) ? "No consignado" : valor, 10, separacion: 10);
    }

    /// <summary>Cierra la última página y serializa el documento (objetos, xref y trailer como el prototipo).</summary>
    public byte[] Documento()
    {
        CerrarPagina();
        var objetos = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            $"<< /Type /Pages /Kids [{string.Join(' ', _paginas.Select((_, i) => $"{5 + i * 2} 0 R"))}] /Count {_paginas.Count} >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>",
        };
        var mb = $"[0 0 {AnchoPagina.ToString(CultureInfo.InvariantCulture)} {AltoPagina.ToString(CultureInfo.InvariantCulture)}]";
        for (var i = 0; i < _paginas.Count; i++)
        {
            objetos.Add($"<< /Type /Page /Parent 2 0 R /MediaBox {mb} /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {6 + i * 2} 0 R >>");
            objetos.Add($"<< /Length {_paginas[i].Length} >>\nstream\n{_paginas[i]}endstream");
        }
        var pdf = new StringBuilder("%PDF-1.4\n");
        var desplazamientos = new List<int>();
        for (var i = 0; i < objetos.Count; i++)
        {
            desplazamientos.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objetos[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {objetos.Count + 1}\n0000000000 65535 f \n");
        foreach (var o in desplazamientos) pdf.Append(o.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        pdf.Append($"trailer\n<< /Size {objetos.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
}
