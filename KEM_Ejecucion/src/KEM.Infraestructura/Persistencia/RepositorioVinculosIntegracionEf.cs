using KEM.Aplicacion.Puertos;
using KEM.Dominio.Integracion;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KEM.Infraestructura.Persistencia;

/// <summary>Vínculo (sistema de origen, ID externo) → ejecución KEM y evaluaciones de los módulos (incremento 9).</summary>
public sealed class VinculoIntegracionRegistro
{
    public string SistemaOrigen { get; set; } = "";
    public string EvaluacionExternaId { get; set; } = "";
    public Guid EjecucionId { get; set; }
    /// <summary>IDs de medidas solicitadas por la fase previa, separados por coma.</summary>
    public string MetricasSolicitadas { get; set; } = "";
    public string? EvaluacionAccesibilidadId { get; set; }
    public string? EvaluacionProteccionErroresId { get; set; }
    public string? UrlRetorno { get; set; }
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}

public sealed class RepositorioVinculosIntegracionEf(KemDbContext db) : IRepositorioVinculosIntegracion
{
    public async Task<VinculoIntegracion?> ObtenerAsync(string sistemaOrigen, string evaluacionExternaId, CancellationToken ct)
    {
        var r = await db.VinculosIntegracion.AsNoTracking()
            .FirstOrDefaultAsync(x => x.SistemaOrigen == sistemaOrigen && x.EvaluacionExternaId == evaluacionExternaId, ct);
        return r is null ? null : ADominio(r);
    }

    public async Task<VinculoIntegracion?> ObtenerPorEjecucionAsync(Guid ejecucionId, CancellationToken ct)
    {
        var r = await db.VinculosIntegracion.AsNoTracking().FirstOrDefaultAsync(x => x.EjecucionId == ejecucionId, ct);
        return r is null ? null : ADominio(r);
    }

    public async Task<IReadOnlyList<VinculoIntegracion>> ListarRecientesAsync(int limite, CancellationToken ct)
    {
        var lista = await db.VinculosIntegracion.AsNoTracking()
            .OrderByDescending(x => x.ActualizadoEn).Take(limite).ToListAsync(ct);
        return lista.Select(ADominio).ToList();
    }

    public async Task<bool> AgregarAsync(VinculoIntegracion vinculo, CancellationToken ct)
    {
        var registro = ARegistro(vinculo, new VinculoIntegracionRegistro());
        db.VinculosIntegracion.Add(registro);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.Entry(registro).State = EntityState.Detached;
            return false;
        }
    }

    public async Task ActualizarAsync(VinculoIntegracion vinculo, CancellationToken ct)
    {
        var r = await db.VinculosIntegracion
            .FirstOrDefaultAsync(x => x.SistemaOrigen == vinculo.SistemaOrigen && x.EvaluacionExternaId == vinculo.EvaluacionExternaId, ct)
            ?? throw new InvalidOperationException("El vínculo de integración no existe.");
        ARegistro(vinculo, r);
        await db.SaveChangesAsync(ct);
    }

    private static VinculoIntegracionRegistro ARegistro(VinculoIntegracion v, VinculoIntegracionRegistro r)
    {
        r.SistemaOrigen = v.SistemaOrigen;
        r.EvaluacionExternaId = v.EvaluacionExternaId;
        r.EjecucionId = v.EjecucionId;
        r.MetricasSolicitadas = string.Join(',', v.MetricasSolicitadas);
        r.EvaluacionAccesibilidadId = v.EvaluacionAccesibilidadId;
        r.EvaluacionProteccionErroresId = v.EvaluacionProteccionErroresId;
        r.UrlRetorno = v.UrlRetorno;
        r.CreadoEn = v.CreadoEn;
        r.ActualizadoEn = v.ActualizadoEn;
        return r;
    }

    private static VinculoIntegracion ADominio(VinculoIntegracionRegistro r) => new(
        r.SistemaOrigen, r.EvaluacionExternaId, r.EjecucionId,
        r.MetricasSolicitadas.Split(',', StringSplitOptions.RemoveEmptyEntries), r.CreadoEn,
        r.EvaluacionAccesibilidadId, r.EvaluacionProteccionErroresId, r.ActualizadoEn,
        VinculoIntegracion.NormalizarUrlRetornoSegura(r.UrlRetorno));
}
