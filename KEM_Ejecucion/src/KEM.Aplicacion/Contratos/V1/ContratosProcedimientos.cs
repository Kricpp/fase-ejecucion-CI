using System.Globalization;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Aplicacion.Contratos.V1;

// Contratos comunes de los procedimientos de medición de los incrementos 4–6.
// Ruta base por métrica: /api/v1/ejecuciones/{id}/metricas/{metricaId}/procedimiento
//   GET  …/procedimiento                 estado de la evaluación (DTO propio de la métrica)
//   POST …/procedimiento/acciones        acción del evaluador (contrato polimórfico propio, campo «tipo»)
//   POST …/procedimiento/acciones/imagen acción con una captura (multipart: «accion» JSON + «archivo»)
//   GET  …/procedimiento/ficha           ficha descargable (formato del prototipo)
//   GET  …/procedimiento/imagenes/{origen}/{clave}  imagen de demostración o captura cargada

/// <summary>Datos comunes de cualquier procedimiento: ejecución, métrica, versión, estado en el panel y alcance.</summary>
public sealed record EncabezadoProcedimientoDto(
    Guid EjecucionId,
    string MetricaId,
    string VersionMetrica,
    EstadoMetricaEjecucion Estado,
    AlcanceProcedimientoDto? Alcance);

/// <summary>
/// Procedencia del alcance (inventario, pantallas, capturas) copiado a la evaluación. Si los recursos de demostración
/// cambian después, <c>ActualizacionDisponible</c> es true y el evaluador decide una actualización explícita.
/// </summary>
public sealed record AlcanceProcedimientoDto(string Etiqueta, string Fuente, bool Ilustrativo, bool ActualizacionDisponible, string? Aviso);

/// <summary>Resultado individual en su escala original. <c>Valor</c> reproduce el formato del prototipo.</summary>
public sealed record ResultadoMedidaDto(int A, int B, decimal? X, bool Aplica, TipoFormula Formula, string Valor, string Detalle);

/// <summary>Archivo generado (ficha HTML, CSV o PDF) o leído (imagen).</summary>
public sealed record ArchivoDescargable(string NombreArchivo, string TipoContenido, byte[] Contenido);

/// <summary>Formatos de resultado de cada prototipo (cultura es-PE; Intl.NumberFormat / toFixed del JS original).</summary>
public static class FormatoMedida
{
    private static readonly CultureInfo Peru = CultureInfo.GetCultureInfo("es-PE");

    /// <summary><c>Intl.NumberFormat('es-PE',{maximumFractionDigits:n}).format(x*100)</c> + sufijo.</summary>
    public static string Porcentaje(decimal x, int decimales, string sufijo = " %")
    {
        var patron = "#,##0" + (decimales > 0 ? "." + new string('#', decimales) : "");
        return Math.Round(x * 100, decimales, MidpointRounding.AwayFromZero).ToString(patron, Peru) + sufijo;
    }

    /// <summary><c>x.toFixed(n)</c> de JavaScript (punto decimal).</summary>
    public static string Fijo(decimal x, int decimales) =>
        Math.Round(x, decimales, MidpointRounding.AwayFromZero).ToString("F" + decimales, CultureInfo.InvariantCulture);
}
