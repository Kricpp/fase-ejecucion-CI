using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Errores;
using KEM.Aplicacion.Metricas;
using KEM.Aplicacion.Puertos;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Seleccion;

namespace KEM.Aplicacion.Servicios;

/// <summary>
/// Casos de uso del núcleo de ejecución: crear con contexto provisional, consultar, listar para reanudar,
/// guardar selección (con protección de avance), panel y navegación por métrica, y registro de avance.
/// </summary>
public sealed class ServicioEjecuciones(
    IRepositorioEjecuciones repositorio,
    ServicioCatalogo catalogo,
    IRegistroEstrategiasMetrica estrategias,
    IReloj reloj,
    IGeneradorIdentificadores ids,
    OpcionesIntegracion integracion)
{
    public const int LimiteListadoMaximo = 50;

    public async Task<EjecucionDto> CrearAsync(CrearEjecucionSolicitud solicitud, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        if (!integracion.CreacionManual)
            throw new OperacionNoPermitida(
                $"KEM está conectado a {integracion.NombreFasePrevia}: las evaluaciones se inician desde allí, no se crean en KEM.");
        var contexto = new ContextoEvaluacion(
            solicitud.ProductoSoftware, solicitud.Descripcion, solicitud.Evaluador, OrigenContexto.IngresoProvisional);
        var ejecucion = new Ejecucion(ids.Nuevo(), contexto, reloj.Ahora, catalogo.VersionCatalogo);
        await repositorio.AgregarAsync(ejecucion, ct);
        return ADto(ejecucion);
    }

    public async Task<EjecucionDto> ObtenerAsync(Guid id, CancellationToken ct) =>
        ADto(await ObtenerEntidadAsync(id, ct));

    public async Task<IReadOnlyList<EjecucionResumenDto>> ListarRecientesAsync(int limite, CancellationToken ct)
    {
        var lista = await repositorio.ListarRecientesAsync(Math.Clamp(limite, 1, LimiteListadoMaximo), ct);
        var cat = catalogo.CatalogoSeleccionable();
        return lista.Select(e =>
        {
            var total = PanelEjecucion.Calcular(cat, e).Total;
            return new EjecucionResumenDto(e.Id, e.Contexto.ProductoSoftware, e.ActualizadaEn,
                total.Seleccionadas, total.Ejecutables, total.Completadas, e.Contexto.Origen);
        }).ToList();
    }

    public async Task<EjecucionDto> GuardarSeleccionAsync(Guid id, GuardarSeleccionSolicitud solicitud, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        var ejecucion = await ObtenerEntidadAsync(id, ct);
        // El proyecto y las medidas de una evaluación recibida los define la fase previa (incremento 9).
        if (ejecucion.Contexto.Origen == OrigenContexto.FasePrevia)
            throw new OperacionNoPermitida(
                "La selección de esta evaluación la define la fase previa; modifícala allí y vuelve a enviarla a KEM.");
        var seleccion = SeleccionEjecucion.Restaurar(
            catalogo.CatalogoSeleccionable(),
            solicitud.Subcaracteristicas ?? [],
            solicitud.Metricas ?? []);
        ejecucion.ActualizarSeleccion(seleccion, catalogo.VersionCatalogo, reloj.Ahora, solicitud.ConfirmarCambiosConResultados);
        await repositorio.ActualizarAsync(ejecucion, ct);
        return ADto(ejecucion);
    }

    public async Task<PanelEjecucionDto> ObtenerPanelAsync(Guid id, CancellationToken ct)
    {
        var e = await ObtenerEntidadAsync(id, ct);
        var panel = PanelEjecucion.Calcular(catalogo.CatalogoSeleccionable(), e);

        var subs = panel.PorSubcaracteristica.Select(ps => new SubcaracteristicaPanelDto(
            ps.Codigo,
            catalogo.NombreSubcaracteristica(ps.Codigo),
            ps.Progreso,
            panel.Metricas.Where(m => m.Subcaracteristica == ps.Codigo).Select(m =>
            {
                var def = catalogo.Definicion(m.MetricaId)!;
                return new MetricaPanelDto(m.MetricaId, def.Nombre, def.NombreIso, catalogo.Disponibilidad(def),
                    m.Estado, m.Ejecutable, m.TieneAvanceConservado, e.ProgresoDe(m.MetricaId)?.ActualizadoEn);
            }).ToList())).ToList();

        return new PanelEjecucionDto(e.Id, VersionContratos.Actual, AContexto(e), e.ActualizadaEn,
            panel.Total, subs, panel.OrdenNavegacion, panel.SugeridaParaReanudar);
    }

    public async Task<NavegacionMetricaDto> ObtenerNavegacionMetricaAsync(Guid id, string metricaId, CancellationToken ct)
    {
        var e = await ObtenerEntidadAsync(id, ct);
        var detalle = catalogo.ObtenerMetrica(metricaId); // 404 si no existe en el catálogo
        var panel = PanelEjecucion.Calcular(catalogo.CatalogoSeleccionable(), e);
        var estado = panel.Estado(metricaId);
        var posicion = panel.OrdenNavegacion.ToList().IndexOf(metricaId);

        return new NavegacionMetricaDto(e.Id, e.Contexto.ProductoSoftware, detalle, estado?.Estado,
            estado?.Ejecutable ?? false, panel.Anterior(metricaId), panel.Siguiente(metricaId),
            posicion < 0 ? 0 : posicion + 1, panel.OrdenNavegacion.Count);
    }

    /// <summary>
    /// Registra el avance de una métrica. Uso interno de los flujos de cada métrica implementada
    /// (incrementos 3+); no se expone como endpoint genérico para evitar estados sin evaluación real.
    /// </summary>
    public async Task RegistrarProgresoAsync(Guid id, string metricaId, EstadoProgreso estado, string? justificacion, CancellationToken ct)
    {
        var e = await ObtenerEntidadAsync(id, ct);
        var estrategia = estrategias.Obtener(metricaId)
                         ?? throw new KEM.Dominio.ErrorDominio($"La métrica '{metricaId}' no está implementada; no puede registrar avance.");
        e.RegistrarProgreso(metricaId, estado, estrategia.Version, estrategia.PermiteNoAplicable, justificacion, reloj.Ahora);
        await repositorio.GuardarProgresoMetricaAsync(id, metricaId, e.ProgresoDe(metricaId), e.ActualizadaEn, ct);
    }

    private async Task<Ejecucion> ObtenerEntidadAsync(Guid id, CancellationToken ct) =>
        await repositorio.ObtenerAsync(id, ct)
        ?? throw new RecursoNoEncontrado($"La ejecución '{id}' no existe.");

    private static ContextoDto AContexto(Ejecucion e) =>
        new(e.Contexto.ProductoSoftware, e.Contexto.Descripcion, e.Contexto.Evaluador, e.Contexto.Origen);

    private EjecucionDto ADto(Ejecucion e)
    {
        var seleccion = SeleccionEjecucion.Restaurar(catalogo.CatalogoSeleccionable(), e.Subcaracteristicas, e.Metricas);
        return new EjecucionDto(
            e.Id,
            VersionContratos.Actual,
            AContexto(e),
            e.CreadaEn,
            e.ActualizadaEn,
            e.VersionCatalogo,
            e.Subcaracteristicas.OrderBy(s => s).ToList(),
            e.Metricas.OrderBy(m => m, StringComparer.Ordinal).ToList(),
            seleccion.Resumen());
    }
}
