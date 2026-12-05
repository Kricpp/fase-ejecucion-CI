using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KEM.Aplicacion.Contratos.V1;

namespace KEM.Aplicacion.Metricas.Procedimientos;

/// <summary>Exportaciones adicionales a la ficha (JSON, CSV y documentos incluidos en el prototipo).</summary>
public interface IProcedimientoExportable : IProcedimientoMetrica
{
    Task<ArchivoDescargable> ExportarAsync(Guid ejecucionId, string formato, CancellationToken ct);
}

/// <summary>Catálogo de consulta paginado (mensajes o tareas incorporados en el prototipo).</summary>
public interface IProcedimientoConCatalogo : IProcedimientoMetrica
{
    Task<CatalogoRevisionDto> ObtenerCatalogoAsync(Guid ejecucionId, string? categoria, string? texto, int pagina, CancellationToken ct);
}

public static class Exportacion
{
    /// <summary>CSV de los prototipos del incremento 7: BOM, separador «,», CRLF, comillas y protección =+@-.</summary>
    public static ArchivoDescargable Csv(string nombreArchivo, IEnumerable<IEnumerable<object?>> filas)
    {
        static string Celda(object? v)
        {
            var s = Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
            if (v is string && Regex.IsMatch(s, @"^[=+@-]")) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        var texto = "﻿" + string.Join("\r\n", filas.Select(f => string.Join(",", f.Select(Celda))));
        return new ArchivoDescargable(nombreArchivo, "text/csv; charset=utf-8", Encoding.UTF8.GetBytes(texto));
    }

    public static string FechaIso(DateTimeOffset instante) =>
        instante.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
}
