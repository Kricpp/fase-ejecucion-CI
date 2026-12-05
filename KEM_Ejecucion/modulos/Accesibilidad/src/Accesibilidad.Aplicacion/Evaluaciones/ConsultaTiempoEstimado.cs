using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Puertos;

namespace Accesibilidad.Aplicacion.Evaluaciones;

/// <summary>GET /evaluaciones/{id}/tiempo-estimado: perfiles y nivel objetivo de la evaluación → estimación del piloto.</summary>
public sealed class ConsultaTiempoEstimado
{
    private readonly IRepositorioEvaluaciones _repositorio;
    private readonly EstimadorTiempoEvaluacion _estimador;

    public ConsultaTiempoEstimado(IRepositorioEvaluaciones repositorio, EstimadorTiempoEvaluacion estimador)
    {
        _repositorio = repositorio;
        _estimador = estimador;
    }

    public async Task<Resultado<TiempoEstimadoDto>> ObtenerAsync(Guid id, CancellationToken ct)
    {
        var e = await _repositorio.ObtenerAsync(id, ct);
        if (e is null)
            return Resultado<TiempoEstimadoDto>.NoEncontrado($"No existe la evaluación {id}.");

        var perfiles = e.PerfilesEvaluados.Distinct().ToList();
        var desglose = perfiles
            .Select(p =>
            {
                var tramos = _estimador.DesglosePorPerfil(p, e.NivelObjetivo);
                var total = tramos[^1].Acumulado;
                return new DesglosePerfilDto(p, Segundos(total), EstimadorTiempoEvaluacion.FormatearTiempo(total),
                    tramos.Select(t => new TramoTiempoDto(t.Nivel, Segundos(t.Incremental), Segundos(t.Acumulado),
                        EstimadorTiempoEvaluacion.FormatearIncremento(t.Incremental))).ToList());
            })
            .ToList();
        var tiempo = _estimador.TiempoEstimado(perfiles, e.NivelObjetivo);

        return Resultado<TiempoEstimadoDto>.Ok(new TiempoEstimadoDto(
            Segundos(tiempo), EstimadorTiempoEvaluacion.FormatearTiempo(tiempo), EstimadorTiempoEvaluacion.FuentePiloto, desglose));
    }

    private static int Segundos(TimeSpan t) => (int)Math.Round(t.TotalSeconds);
}
