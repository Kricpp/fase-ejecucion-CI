using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Accesibilidad.Infraestructura.Persistencia;

public sealed class RepositorioEvaluaciones : IRepositorioEvaluaciones
{
    private readonly AccesibilidadDbContext _db;

    public RepositorioEvaluaciones(AccesibilidadDbContext db) => _db = db;

    public Task<Evaluacion?> ObtenerAsync(Guid id, CancellationToken ct) =>
        _db.Evaluaciones
            .Include(e => e.Funciones)
            .Include(e => e.Idiomas)
            .Include(e => e.Respuestas)
            .AsSplitQuery()
            .FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task AgregarAsync(Evaluacion evaluacion, CancellationToken ct) =>
        await _db.Evaluaciones.AddAsync(evaluacion, ct);

    public Task GuardarCambiosAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}
