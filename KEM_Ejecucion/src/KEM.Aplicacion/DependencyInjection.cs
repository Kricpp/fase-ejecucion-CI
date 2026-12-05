using KEM.Aplicacion.Metricas;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Metricas.RevisionPriorizada;
using KEM.Aplicacion.Metricas.ValoresPredeterminados;
using KEM.Aplicacion.Servicios;
using Microsoft.Extensions.DependencyInjection;

namespace KEM.Aplicacion;

public static class DependencyInjection
{
    public static IServiceCollection AddKemAplicacion(this IServiceCollection services)
    {
        // Métricas implementadas en .NET (incremento 3). Registrar su estrategia las marca como «Implementada» (D-07).
        foreach (var estrategia in EstrategiasRevisionFunciones.Todas)
            services.AddSingleton<IEstrategiaMetrica>(estrategia);

        // Incrementos 4–6: procedimientos de medición propios (D-31). Cada estrategia marca su métrica «Implementada».
        services.AddScoped<DependenciasProcedimiento>();
        services.AddScoped<RegistroProcedimientos>();
        AgregarProcedimiento<ProcedimientoValoresPredeterminados>(services, ProcedimientoValoresPredeterminados.Estrategia);
        AgregarProcedimiento<KEM.Aplicacion.Metricas.InterfazAutoexplicativa.ProcedimientoInterfazAutoexplicativa>(services,
            KEM.Aplicacion.Metricas.InterfazAutoexplicativa.ProcedimientoInterfazAutoexplicativa.Estrategia);
        AgregarProcedimiento<KEM.Aplicacion.Metricas.PersonalizacionInterfaz.ProcedimientoPersonalizacionInterfaz>(services,
            KEM.Aplicacion.Metricas.PersonalizacionInterfaz.ProcedimientoPersonalizacionInterfaz.Estrategia);
        AgregarProcedimiento<KEM.Aplicacion.Metricas.MonitoreoEstado.ProcedimientoMonitoreoEstado>(services,
            KEM.Aplicacion.Metricas.MonitoreoEstado.ProcedimientoMonitoreoEstado.Estrategia);
        AgregarProcedimiento<KEM.Aplicacion.Metricas.CapacidadDeshacer.ProcedimientoCapacidadDeshacer>(services,
            KEM.Aplicacion.Metricas.CapacidadDeshacer.ProcedimientoCapacidadDeshacer.Estrategia);
        AgregarProcedimiento<KEM.Aplicacion.Metricas.Categorizacion.ProcedimientoCategorizacion>(services,
            KEM.Aplicacion.Metricas.Categorizacion.ProcedimientoCategorizacion.Estrategia);
        AgregarProcedimiento<KEM.Aplicacion.Metricas.ConsistenciaApariencia.ProcedimientoConsistenciaApariencia>(services,
            KEM.Aplicacion.Metricas.ConsistenciaApariencia.ProcedimientoConsistenciaApariencia.Estrategia);
        AgregarProcedimiento<KEM.Aplicacion.Metricas.SoporteEntrada.ProcedimientoSoporteEntrada>(services,
            KEM.Aplicacion.Metricas.SoporteEntrada.ProcedimientoSoporteEntrada.Estrategia);

        // Incremento 7
        AgregarProcedimiento<ProcedimientoDemostraciones>(services, ProcedimientoDemostraciones.Estrategia);
        AgregarProcedimiento<ProcedimientoPuntosEntrada>(services, ProcedimientoPuntosEntrada.Estrategia);
        AgregarProcedimiento<ProcedimientoComprensionErrores>(services, ProcedimientoComprensionErrores.Estrategia);
        AgregarProcedimiento<ProcedimientoClaridadMensajes>(services, ProcedimientoClaridadMensajes.Estrategia);
        AgregarProcedimiento<ProcedimientoPersonalizacionFuncional>(services, ProcedimientoPersonalizacionFuncional.Estrategia);
        AgregarProcedimiento<KEM.Aplicacion.Metricas.Incremento7.ProcedimientoConsistenciaOperativa>(services,
            KEM.Aplicacion.Metricas.Incremento7.ProcedimientoConsistenciaOperativa.Estrategia);
        AgregarProcedimiento<KEM.Aplicacion.Metricas.Incremento7.ProcedimientoEsteticaInterfaz>(services,
            KEM.Aplicacion.Metricas.Incremento7.ProcedimientoEsteticaInterfaz.Estrategia);

        services.AddSingleton<IRegistroEstrategiasMetrica, RegistroEstrategiasMetrica>();
        services.AddScoped<ServicioCatalogo>();
        services.AddScoped<ServicioEjecuciones>();
        // Incremento 9: integración con la fase previa (Framework) y con los módulos integrados.
        services.AddScoped<KEM.Aplicacion.Integracion.ServicioIntegracion>();
        services.AddScoped<ServicioRevisionFunciones>();
        return services;
    }

    private static void AgregarProcedimiento<T>(IServiceCollection services, EstrategiaProcedimiento estrategia)
        where T : class, IProcedimientoMetrica
    {
        services.AddSingleton<IEstrategiaMetrica>(estrategia);
        services.AddScoped<T>();
        services.AddScoped<IProcedimientoMetrica>(sp => sp.GetRequiredService<T>());
    }
}
