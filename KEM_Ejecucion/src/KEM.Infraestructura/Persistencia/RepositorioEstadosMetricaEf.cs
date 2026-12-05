using System.Text.Json;
using System.Text.Json.Serialization;
using KEM.Aplicacion.Puertos;
using KEM.Dominio;
using Microsoft.EntityFrameworkCore;

namespace KEM.Infraestructura.Persistencia;

/// <summary>
/// Estado de un procedimiento de medición (incrementos 4–6) por (ejecución, métrica): instantánea JSON del agregado del
/// dominio en una columna jsonb, con el tipo y la versión de esquema (D-31). Una fila por métrica: guardar una métrica
/// nunca toca las filas de otra (aislamiento I-01).
/// </summary>
public sealed class EstadoMetricaRegistro
{
    public Guid EjecucionId { get; set; }
    public string MetricaId { get; set; } = "";
    public string Tipo { get; set; } = "";
    public int VersionEsquema { get; set; }
    public string Datos { get; set; } = "{}";
    public DateTimeOffset ActualizadoEn { get; set; }
}

public sealed class RepositorioEstadosMetricaEf(KemDbContext db) : IRepositorioEstadosMetrica
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = false
    };

    public async Task<T?> ObtenerAsync<T>(Guid ejecucionId, string metricaId, CancellationToken ct) where T : class
    {
        var r = await db.EstadosMetrica.AsNoTracking()
            .FirstOrDefaultAsync(x => x.EjecucionId == ejecucionId && x.MetricaId == metricaId, ct);
        if (r is null) return null;
        if (!string.Equals(r.Tipo, typeof(T).Name, StringComparison.Ordinal))
            throw new ErrorDominio($"El estado guardado de {metricaId} no corresponde a su procedimiento ({r.Tipo}).");
        try { return JsonSerializer.Deserialize<T>(r.Datos, Json); }
        catch (JsonException) { throw new ErrorDominio($"El estado guardado de {metricaId} no se pudo leer."); }
    }

    public async Task GuardarAsync<T>(Guid ejecucionId, string metricaId, int versionEsquema, T estado, DateTimeOffset ahora, CancellationToken ct)
        where T : class
    {
        var datos = JsonSerializer.Serialize(estado, Json);
        var r = await db.EstadosMetrica.FirstOrDefaultAsync(x => x.EjecucionId == ejecucionId && x.MetricaId == metricaId, ct);
        if (r is null)
        {
            r = new EstadoMetricaRegistro { EjecucionId = ejecucionId, MetricaId = metricaId };
            db.EstadosMetrica.Add(r);
        }
        r.Tipo = typeof(T).Name;
        r.VersionEsquema = versionEsquema;
        r.Datos = datos;
        r.ActualizadoEn = ahora;
        await db.SaveChangesAsync(ct);
    }
}
