using System.Security.Cryptography;
using KEM.Aplicacion.Puertos;
using KEM.Dominio.Metricas.RevisionFunciones;
using Microsoft.EntityFrameworkCore;

namespace KEM.Infraestructura.Persistencia;

/// <summary>Adaptador EF Core del puerto <see cref="IRepositorioEvaluacionesFunciones"/>.</summary>
public sealed class RepositorioEvaluacionesFuncionesEf(KemDbContext db) : IRepositorioEvaluacionesFunciones
{
    public async Task<EvaluacionRevisionFunciones?> ObtenerAsync(Guid ejecucionId, string metricaId, ReglasRevisionFunciones reglas, CancellationToken ct)
    {
        var r = await db.EvaluacionesFunciones.AsNoTracking().Include(x => x.Funciones)
            .FirstOrDefaultAsync(x => x.EjecucionId == ejecucionId && x.MetricaId == metricaId, ct);
        if (r is null) return null;
        return EvaluacionRevisionFunciones.Rehidratar(
            r.EjecucionId, r.MetricaId, reglas,
            r.Funciones.OrderBy(f => f.Orden).Select(f => FuncionInventario.Rehidratar(
                f.Id, f.Nombre, f.Referencia, Enum.Parse<OrigenFuncion>(f.Origen), f.Implementada,
                Enum.Parse<RevisionFuncion>(f.Revision), f.Observacion)),
            r.DocumentoId is { } d ? new DocumentoVinculado(d, r.DocumentoNombre ?? "") : null,
            r.DocumentoConfirmado,
            r.SrsExtraccionId is { } s ? new DocumentoVinculado(s, r.SrsExtraccionNombre ?? "") : null,
            r.EtiquetaDemostracion, r.Paso, r.IndiceRevision, r.IndicacionesVistas, r.ActualizadaEn,
            Enum.TryParse<ModalidadDocumentacion>(r.ModalidadDocumentacion, out var modalidad) ? modalidad : null,
            Enlace(r.EnlaceDocumentacionNombre, r.EnlaceDocumentacionUrl));
    }

    /// <summary>El enlace se vuelve a validar al leerlo (una fila alterada a mano no llega a la interfaz).</summary>
    private static EnlaceDocumentacion? Enlace(string? nombre, string? url)
    {
        if (url is null) return null;
        try { return EnlaceDocumentacion.Crear(nombre, url); }
        catch (KEM.Dominio.ErrorDominio) { return null; }
    }

    public async Task GuardarAsync(EvaluacionRevisionFunciones e, CancellationToken ct)
    {
        var r = await db.EvaluacionesFunciones.Include(x => x.Funciones)
            .FirstOrDefaultAsync(x => x.EjecucionId == e.EjecucionId && x.MetricaId == e.MetricaId, ct);
        if (r is null)
        {
            r = new EvaluacionFuncionesRegistro { EjecucionId = e.EjecucionId, MetricaId = e.MetricaId };
            db.EvaluacionesFunciones.Add(r);
        }

        r.DocumentoId = e.Documento?.Id;
        r.DocumentoNombre = e.Documento?.Nombre;
        r.DocumentoConfirmado = e.DocumentoConfirmado;
        r.SrsExtraccionId = e.SrsExtraccion?.Id;
        r.SrsExtraccionNombre = e.SrsExtraccion?.Nombre;
        r.EtiquetaDemostracion = e.EtiquetaDemostracion;
        r.ModalidadDocumentacion = e.Modalidad?.ToString();
        r.EnlaceDocumentacionNombre = e.Enlace?.Nombre;
        r.EnlaceDocumentacionUrl = e.Enlace?.Url;
        r.Paso = e.Paso;
        r.IndiceRevision = e.IndiceRevision;
        r.IndicacionesVistas = e.IndicacionesVistas;
        r.ActualizadaEn = e.ActualizadaEn;

        var deseadas = e.Funciones.Select(f => f.Id).ToHashSet();
        r.Funciones.RemoveAll(f => !deseadas.Contains(f.Id));
        for (var i = 0; i < e.Funciones.Count; i++)
        {
            var f = e.Funciones[i];
            var fr = r.Funciones.FirstOrDefault(x => x.Id == f.Id);
            if (fr is null)
            {
                fr = new FuncionInventarioRegistro { Id = f.Id, EjecucionId = e.EjecucionId, MetricaId = e.MetricaId };
                r.Funciones.Add(fr);
            }
            fr.Orden = i;
            fr.Nombre = f.Nombre;
            fr.Referencia = f.Referencia;
            fr.Origen = f.Origen.ToString();
            fr.Implementada = f.Implementada;
            fr.Revision = f.Revision.ToString();
            fr.Observacion = f.Observacion;
        }
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Adaptador del puerto <see cref="IAlmacenEvidencias"/> sobre PostgreSQL (bytea), con huella SHA-256.</summary>
public sealed class AlmacenEvidenciasEf(KemDbContext db) : IAlmacenEvidencias
{
    public async Task<EvidenciaDocumental> GuardarAsync(Guid id, Guid ejecucionId, string metricaId, RolDocumento rol,
        string nombre, string extension, byte[] contenido, DateTimeOffset ahora, CancellationToken ct)
    {
        var r = new EvidenciaRegistro
        {
            Id = id, EjecucionId = ejecucionId, MetricaId = metricaId, Rol = rol.ToString(), Nombre = nombre,
            Extension = extension, Tamano = contenido.LongLength, Sha256 = Convert.ToHexStringLower(SHA256.HashData(contenido)),
            Contenido = contenido, CargadaEn = ahora
        };
        db.Evidencias.Add(r);
        await db.SaveChangesAsync(ct);
        db.Entry(r).State = EntityState.Detached; // no retener el contenido en el contexto
        return AMeta(r);
    }

    public async Task<EvidenciaDocumental?> ObtenerAsync(Guid id, CancellationToken ct)
    {
        var r = await db.Evidencias.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new EvidenciaRegistro
            {
                Id = x.Id, EjecucionId = x.EjecucionId, MetricaId = x.MetricaId, Rol = x.Rol, Nombre = x.Nombre,
                Extension = x.Extension, Tamano = x.Tamano, Sha256 = x.Sha256, CargadaEn = x.CargadaEn
            })
            .FirstOrDefaultAsync(ct);
        return r is null ? null : AMeta(r);
    }

    public Task<byte[]?> LeerContenidoAsync(Guid id, CancellationToken ct) =>
        db.Evidencias.AsNoTracking().Where(x => x.Id == id).Select(x => x.Contenido).FirstOrDefaultAsync(ct)!;

    public Task EliminarAsync(Guid id, CancellationToken ct) =>
        db.Evidencias.Where(x => x.Id == id).ExecuteDeleteAsync(ct);

    private static EvidenciaDocumental AMeta(EvidenciaRegistro r) =>
        new(r.Id, r.EjecucionId, r.MetricaId, Enum.Parse<RolDocumento>(r.Rol), r.Nombre, r.Extension, r.Tamano, r.Sha256, r.CargadaEn);
}
