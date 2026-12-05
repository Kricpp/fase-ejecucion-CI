using KEM.Aplicacion.Puertos;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using Microsoft.EntityFrameworkCore;

namespace KEM.Infraestructura.Persistencia;

/// <summary>Adaptador EF Core del puerto <see cref="IRepositorioEjecuciones"/>.</summary>
public sealed class RepositorioEjecucionesEf(KemDbContext db) : IRepositorioEjecuciones
{
    public async Task AgregarAsync(Ejecucion ejecucion, CancellationToken ct)
    {
        var registro = new EjecucionRegistro { Id = ejecucion.Id };
        Copiar(ejecucion, registro);
        registro.Progreso.AddRange(ejecucion.Progreso.Select(p => ARegistro(ejecucion.Id, p)));
        db.Ejecuciones.Add(registro);
        await db.SaveChangesAsync(ct);
    }

    public async Task<Ejecucion?> ObtenerAsync(Guid id, CancellationToken ct)
    {
        var r = await Consulta().FirstOrDefaultAsync(x => x.Id == id, ct);
        return r is null ? null : ADominio(r);
    }

    public async Task<IReadOnlyList<Ejecucion>> ListarRecientesAsync(int limite, CancellationToken ct)
    {
        var registros = await Consulta().OrderByDescending(x => x.ActualizadaEn).Take(limite).ToListAsync(ct);
        return registros.Select(ADominio).ToList();
    }

    /// <summary>
    /// Persiste contexto y selección. El avance de las métricas NO se toca aquí (incidencia I-01): antes se reescribía
    /// completo desde la copia cargada al inicio de la solicitud y podía pisar el avance de otra métrica.
    /// </summary>
    public async Task ActualizarAsync(Ejecucion ejecucion, CancellationToken ct)
    {
        var registro = await db.Ejecuciones
            .Include(x => x.Subcaracteristicas)
            .Include(x => x.Metricas)
            .FirstOrDefaultAsync(x => x.Id == ejecucion.Id, ct)
            ?? throw new InvalidOperationException($"La ejecución '{ejecucion.Id}' no existe.");
        Copiar(ejecucion, registro);
        // La fecha solo avanza: otra operación concurrente pudo registrar una posterior.
        db.Entry(registro).Property(x => x.ActualizadaEn).IsModified = false;
        await db.SaveChangesAsync(ct);
        await AdelantarFechaAsync(ejecucion.Id, ejecucion.ActualizadaEn, ct);
    }

    /// <summary>
    /// Escribe únicamente la fila (EjecucionId, MetricaId) de <c>ProgresoMetricas</c> con una sentencia atómica
    /// (INSERT … ON CONFLICT / DELETE). No lee ni reescribe el avance de las demás métricas (incidencia I-01).
    /// </summary>
    public async Task GuardarProgresoMetricaAsync(Guid ejecucionId, string metricaId, ProgresoMetrica? progreso,
        DateTimeOffset actualizadaEn, CancellationToken ct)
    {
        if (progreso is not null && !string.Equals(progreso.MetricaId, metricaId, StringComparison.Ordinal))
            throw new ArgumentException("El avance no corresponde a la métrica indicada.", nameof(progreso));
        if (progreso is null)
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM \"ProgresoMetricas\" WHERE \"EjecucionId\" = {ejecucionId} AND \"MetricaId\" = {metricaId}", ct);
        }
        else
        {
            var estado = progreso.Estado.ToString();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO "ProgresoMetricas" ("EjecucionId", "MetricaId", "Estado", "VersionMetrica", "JustificacionNoAplica", "ActualizadoEn")
                VALUES ({ejecucionId}, {metricaId}, {estado}, {progreso.VersionMetrica}, {progreso.JustificacionNoAplica}, {progreso.ActualizadoEn})
                ON CONFLICT ("EjecucionId", "MetricaId") DO UPDATE SET
                    "Estado" = EXCLUDED."Estado",
                    "VersionMetrica" = EXCLUDED."VersionMetrica",
                    "JustificacionNoAplica" = EXCLUDED."JustificacionNoAplica",
                    "ActualizadoEn" = EXCLUDED."ActualizadoEn"
                """, ct);
        }
        await AdelantarFechaAsync(ejecucionId, actualizadaEn, ct);
    }

    private Task<int> AdelantarFechaAsync(Guid ejecucionId, DateTimeOffset fecha, CancellationToken ct) =>
        db.Ejecuciones.Where(x => x.Id == ejecucionId && x.ActualizadaEn < fecha)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ActualizadaEn, fecha), ct);

    private IQueryable<EjecucionRegistro> Consulta() => db.Ejecuciones.AsNoTracking()
        .Include(x => x.Subcaracteristicas)
        .Include(x => x.Metricas)
        .Include(x => x.Progreso)
        .AsSplitQuery();

    private static Ejecucion ADominio(EjecucionRegistro r)
    {
        var contexto = new ContextoEvaluacion(r.ProductoSoftware, r.Descripcion, r.Evaluador,
            Enum.Parse<OrigenContexto>(r.Origen));
        return Ejecucion.Rehidratar(r.Id, contexto, r.CreadaEn, r.ActualizadaEn, r.VersionCatalogo,
            r.Subcaracteristicas.Select(s => Enum.Parse<CodigoSubcaracteristica>(s.Codigo)),
            r.Metricas.Select(m => m.MetricaId),
            r.Progreso.Select(p => new ProgresoMetrica(p.MetricaId, Enum.Parse<EstadoProgreso>(p.Estado),
                p.VersionMetrica, p.JustificacionNoAplica, p.ActualizadoEn)));
    }

    private static ProgresoMetricaRegistro ARegistro(Guid ejecucionId, ProgresoMetrica p) => new()
    {
        EjecucionId = ejecucionId,
        MetricaId = p.MetricaId,
        Estado = p.Estado.ToString(),
        VersionMetrica = p.VersionMetrica,
        JustificacionNoAplica = p.JustificacionNoAplica,
        ActualizadoEn = p.ActualizadoEn
    };

    private static void Copiar(Ejecucion origen, EjecucionRegistro destino)
    {
        destino.ProductoSoftware = origen.Contexto.ProductoSoftware;
        destino.Descripcion = origen.Contexto.Descripcion;
        destino.Evaluador = origen.Contexto.Evaluador;
        destino.Origen = origen.Contexto.Origen.ToString();
        destino.CreadaEn = origen.CreadaEn;
        destino.ActualizadaEn = origen.ActualizadaEn;
        destino.VersionCatalogo = origen.VersionCatalogo;

        Sincronizar(destino.Subcaracteristicas, origen.Subcaracteristicas.Select(s => s.ToString()).ToHashSet(),
            r => r.Codigo, c => new SubcaracteristicaSeleccionadaRegistro { EjecucionId = origen.Id, Codigo = c });
        Sincronizar(destino.Metricas, origen.Metricas.ToHashSet(StringComparer.Ordinal),
            r => r.MetricaId, m => new MetricaSeleccionadaRegistro { EjecucionId = origen.Id, MetricaId = m });
        // El avance NO se copia aquí (incidencia I-01): se persiste por métrica con GuardarProgresoMetricaAsync.
    }

    /// <summary>Sincroniza una colección de claves sin borrar y reinsertar filas idénticas.</summary>
    private static void Sincronizar<T>(List<T> actuales, HashSet<string> deseadas, Func<T, string> clave, Func<string, T> crear)
    {
        actuales.RemoveAll(x => !deseadas.Contains(clave(x)));
        var existentes = actuales.Select(clave).ToHashSet();
        actuales.AddRange(deseadas.Where(d => !existentes.Contains(d)).Select(crear));
    }
}
