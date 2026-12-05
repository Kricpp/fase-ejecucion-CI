using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Configuracion;
using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Aplicacion.Metricas;
using Accesibilidad.Aplicacion.Reportes;
using Accesibilidad.Aplicacion.Servicios;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Accesibilidad.Aplicacion;

public static class ExtensionesServicios
{
    /// <summary>Registra los casos de uso y enlaza las secciones "Metricas" y "Evidencia" de appsettings.</summary>
    public static IServiceCollection AgregarAplicacion(this IServiceCollection services, IConfiguration config)
    {
        services.AddOptions<ConfiguracionMetricas>()
            .Bind(config.GetSection(ConfiguracionMetricas.Seccion))
            .Validate(c => c.AlcanceClasificacion == ConfiguracionMetricas.AlcancePorPerfil,
                "Metricas:AlcanceClasificacion: solo 'PorPerfil' está implementado (P2 por confirmar).")
            .Validate(c => c.DecimalesReporte is >= 2 and <= 10, "Metricas:DecimalesReporte debe estar entre 2 y 10.")
            .Validate(c => c.UmbralAprobadoPorPerfil is null || c.UmbralAprobadoPorPerfil.Values.All(v => v is >= 0 and <= 1),
                "Metricas:UmbralAprobadoPorPerfil: cada umbral debe estar entre 0 y 1.")
            .ValidateOnStart();
        services.AddOptions<ConfiguracionEvidencia>().Bind(config.GetSection(ConfiguracionEvidencia.Seccion));

        services.AddSingleton(sp => sp.GetRequiredService<IOptions<ConfiguracionMetricas>>().Value);
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<ConfiguracionEvidencia>>().Value);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<CalculadorMetricas>();
        services.AddSingleton<GeneradorReporte>();
        services.AddSingleton<ValidadorEvidencia>();
        services.AddSingleton<ServicioCatalogo>();
        services.AddScoped<ServicioEvaluaciones>();
        services.AddSingleton<Evaluaciones.EstimadorTiempoEvaluacion>();
        services.AddScoped<Evaluaciones.ConsultaTiempoEstimado>();

        // Vía automática del paso 2 (extractor LLM). La implementación del puerto la elige Infraestructura.
        services.AddOptions<OpcionesExtractorLlm>()
            .Bind(config.GetSection(OpcionesExtractorLlm.Seccion))
            .Validate(o => o.TimeoutSegundos is >= 1 and <= 300, "ExtractorLlm:TimeoutSegundos debe estar entre 1 y 300.")
            .Validate(o => o.MaxCaracteresDocumento is >= 1_000 and <= 1_000_000,
                "ExtractorLlm:MaxCaracteresDocumento debe estar entre 1000 y 1000000.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Modelo), "ExtractorLlm:Modelo es obligatorio.")
            .Validate(o => Uri.TryCreate(o.UrlBase, UriKind.Absolute, out var u) && u.Scheme is "https" or "http",
                "ExtractorLlm:UrlBase debe ser una URL absoluta.")
            .Validate(o => string.IsNullOrWhiteSpace(o.EsfuerzoRazonamiento) || OpcionesExtractorLlm.EsfuerzosValidos.Contains(o.EsfuerzoRazonamiento.Trim()),
                "ExtractorLlm:EsfuerzoRazonamiento debe ser low, medium, high, null o vacío.")
            .Validate(o => o.MaxTokensRespuesta is >= 256 and <= 131_072,
                "ExtractorLlm:MaxTokensRespuesta debe estar entre 256 y 131072.")
            .ValidateOnStart();
        services.AddScoped<ServicioExtraccionFunciones>();
        return services;
    }
}
