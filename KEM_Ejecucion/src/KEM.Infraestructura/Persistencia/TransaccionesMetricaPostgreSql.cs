using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using KEM.Aplicacion.Puertos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace KEM.Infraestructura.Persistencia;

/// <summary>
/// Adaptador de <see cref="ITransaccionesMetrica"/> sobre PostgreSQL (incidencia I-01): abre una transacción en el
/// <see cref="KemDbContext"/> de la solicitud y toma un bloqueo consultivo de transacción
/// (<c>pg_advisory_xact_lock</c>) cuya clave deriva de (ejecución, métrica). Dos operaciones sobre la misma métrica se
/// ejecutan una tras otra; las de métricas distintas no se esperan. El bloqueo se libera al confirmar o revertir.
/// </summary>
public sealed class TransaccionesMetricaPostgreSql(KemDbContext db) : ITransaccionesMetrica
{
    public async Task<IAmbitoTransaccionMetrica> IniciarAsync(Guid ejecucionId, string metricaId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(metricaId);
        var transaccion = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var clave = Clave(ejecucionId, metricaId);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({clave})", ct);
            return new Ambito(transaccion);
        }
        catch
        {
            await transaccion.DisposeAsync();
            throw;
        }
    }

    /// <summary>Clave estable de 64 bits (SHA-256 de «ejecución/métrica»); no depende del proceso ni de la plataforma.</summary>
    public static long Clave(Guid ejecucionId, string metricaId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"KEM/{ejecucionId:N}/{metricaId}"));
        return BinaryPrimitives.ReadInt64BigEndian(hash);
    }

    private sealed class Ambito(IDbContextTransaction transaccion) : IAmbitoTransaccionMetrica
    {
        public Task ConfirmarAsync(CancellationToken ct) => transaccion.CommitAsync(ct);
        public ValueTask DisposeAsync() => transaccion.DisposeAsync(); // sin confirmar → ROLLBACK
    }
}
