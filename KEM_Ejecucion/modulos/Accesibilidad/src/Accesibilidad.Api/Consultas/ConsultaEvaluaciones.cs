using Accesibilidad.Dominio;
using Accesibilidad.Infraestructura.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Accesibilidad.Api.Consultas;

/// <summary>Fila resumida de GET /evaluaciones (solo lectura; sin funciones, idiomas ni respuestas).</summary>
public sealed record EvaluacionResumenDto(
    Guid Id,
    string Sistema,
    NivelWcag NivelObjetivo,
    IReadOnlyList<PerfilDiscapacidad> PerfilesEvaluados,
    string Evaluador,
    DateTime Fecha);

/// <summary>
/// Consulta de lectura para el listado de evaluaciones del frontend. Vive en la API para no modificar
/// Aplicación ni Infraestructura: es una proyección directa, sin reglas de negocio ni cálculos.
/// </summary>
public sealed class ConsultaEvaluaciones
{
    private readonly AccesibilidadDbContext _db;

    public ConsultaEvaluaciones(AccesibilidadDbContext db) => _db = db;

    public async Task<IReadOnlyList<EvaluacionResumenDto>> ListarAsync(CancellationToken ct)
    {
        var filas = await _db.Evaluaciones
            .AsNoTracking()
            .OrderByDescending(e => e.Fecha)
            .Select(e => new { e.Id, e.Sistema, e.NivelObjetivo, e.PerfilesEvaluados, e.Evaluador, e.Fecha })
            .ToListAsync(ct);

        return filas
            .Select(e => new EvaluacionResumenDto(e.Id, e.Sistema, e.NivelObjetivo, e.PerfilesEvaluados, e.Evaluador, e.Fecha))
            .ToList();
    }
}
