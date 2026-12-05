using System.Globalization;
using System.Net;
using System.Text;
using KEM.Aplicacion.Contratos.V1;

namespace KEM.Aplicacion.Metricas.Procedimientos;

/// <summary>
/// Utilidades para las fichas HTML autocontenidas de los procedimientos (mismo contenido y estructura que las fichas
/// descargadas por cada prototipo; estilos KEM: primario #4f46e5, texto #182238).
/// </summary>
public static class FichaHtml
{
    public static readonly CultureInfo Peru = CultureInfo.GetCultureInfo("es-PE");
    private static readonly TimeZoneInfo Lima = BuscarLima();

    public const string EstilosBase =
        "body{font:14px system-ui,-apple-system,'Segoe UI',Inter,sans-serif;color:#182238;margin:40px;line-height:1.6}" +
        "h1{font-size:25px;margin:6px 0}h2{font-size:19px;color:#4f46e5;margin-top:30px}p{line-height:1.7}" +
        ".eyebrow{font-size:11px;letter-spacing:.08em;text-transform:uppercase;color:#6b7280;font-weight:700}" +
        ".muted{color:#68758b}table{border-collapse:collapse;width:100%;font-size:12px;margin-top:12px}" +
        "td,th{border:1px solid #dfe3ee;padding:10px;text-align:left;vertical-align:top}th{background:#f3f2ff}" +
        "ol{padding-left:18px;margin:4px 0}.cards{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:14px;margin:20px 0}" +
        ".card{border:1px solid #e5e9f2;border-radius:12px;padding:16px}.card strong{display:block;font-size:28px;margin:8px 0}" +
        ".card.primary{background:#4f46e5;color:#fff;border-color:#4f46e5}.card.primary span{color:#fff}" +
        ".bar{display:flex;height:14px;border-radius:10px;overflow:hidden;background:#edf0f5;margin:16px 0}" +
        ".bar span{height:100%}.legend{display:flex;gap:20px;flex-wrap:wrap;font-size:12px;color:#68758b}" +
        ".legend i{display:inline-block;width:10px;height:10px;border-radius:50%;margin-right:6px}" +
        ".formula{padding:16px;background:#f3f2ff;border-radius:8px}img.evidencia{max-width:260px;max-height:200px;border:1px solid #ddd;border-radius:6px}" +
        "button{padding:10px 16px;background:#4f46e5;color:#fff;border:0;border-radius:7px;cursor:pointer}" +
        "@media print{button{display:none}body{margin:12px}tr{break-inside:avoid}thead{display:table-header-group}}";

    public static string E(string? texto) => WebUtility.HtmlEncode(texto ?? "");

    /// <summary>Documento HTML completo con los estilos base más los propios de la ficha.</summary>
    public static ArchivoDescargable Documento(string nombreArchivo, string titulo, string cuerpo, string? estilosExtra = null)
    {
        var html = $"<!doctype html><html lang=\"es\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
                   $"<title>{E(titulo)}</title><style>{EstilosBase}{estilosExtra}</style></head><body>{cuerpo}</body></html>";
        return new ArchivoDescargable(nombreArchivo, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html));
    }

    /// <summary>Fecha y hora de Lima (America/Lima), como <c>toLocaleString('es-PE',{timeZone:'America/Lima'})</c>.</summary>
    public static string FechaHoraLima(DateTimeOffset instante) =>
        TimeZoneInfo.ConvertTime(instante, Lima).ToString("d/M/yyyy, HH:mm:ss", Peru);

    /// <summary>Fecha larga de Lima («4 de diciembre de 2026»).</summary>
    public static string FechaLargaLima(DateTimeOffset instante) =>
        TimeZoneInfo.ConvertTime(instante, Lima).ToString("d 'de' MMMM 'de' yyyy", Peru);

    /// <summary>Fecha ISO de Lima (yyyy-MM-dd), como el campo «Fecha» de los prototipos.</summary>
    public static string FechaIsoLima(DateTimeOffset instante) =>
        TimeZoneInfo.ConvertTime(instante, Lima).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>CSV con BOM, separador «;», CRLF, comillas y protección contra inyección de fórmulas (=+@-).</summary>
    public static ArchivoDescargable Csv(string nombreArchivo, IEnumerable<IEnumerable<object?>> filas)
    {
        static string Celda(object? v)
        {
            var s = v switch
            {
                null => "",
                decimal d => d.ToString(CultureInfo.InvariantCulture),
                double d => d.ToString(CultureInfo.InvariantCulture),
                _ => v.ToString() ?? ""
            };
            if (v is string && System.Text.RegularExpressions.Regex.IsMatch(s, @"^\s*[=+@-]")) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        var texto = "﻿" + string.Join("\r\n", filas.Select(f => string.Join(";", f.Select(Celda))));
        return new ArchivoDescargable(nombreArchivo, "text/csv; charset=utf-8", Encoding.UTF8.GetBytes(texto));
    }

    private static TimeZoneInfo BuscarLima()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("America/Lima"); }
        catch (TimeZoneNotFoundException)
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time"); }
            catch (TimeZoneNotFoundException) { return TimeZoneInfo.CreateCustomTimeZone("Lima", TimeSpan.FromHours(-5), "Lima", "Lima"); }
        }
    }
}
