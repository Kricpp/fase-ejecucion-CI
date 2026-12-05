using KEM.Aplicacion.Puertos;
using KEM.Infraestructura.Catalogo;
using KEM.Infraestructura.Demostracion;
using KEM.Infraestructura.Documentos;
using KEM.Infraestructura.Modulos;
using KEM.Infraestructura.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KEM.Infraestructura;

public static class DependencyInjection
{
    public const string NombreCadenaConexion = "Kem";

    /// <param name="directorioContenido">Base para resolver rutas relativas de configuración (ContentRootPath).</param>
    public static IServiceCollection AddKemInfraestructura(this IServiceCollection services, IConfiguration configuration,
        string directorioContenido)
    {
        // PostgreSQL (D-03). La cadena completa (con contraseña) se obtiene de user secrets o variables de entorno
        // (ConnectionStrings__Kem); appsettings.json solo contiene una plantilla sin credenciales.
        var cadena = configuration.GetConnectionString(NombreCadenaConexion);
        if (string.IsNullOrWhiteSpace(cadena))
            throw new InvalidOperationException(
                "Falta la cadena de conexión 'ConnectionStrings:Kem' de PostgreSQL. Configúrala con user secrets o la variable " +
                "de entorno ConnectionStrings__Kem (ver README.md).");
        services.AddDbContext<KemDbContext>(o => o.UseNpgsql(cadena));
        services.AddScoped<IRepositorioEjecuciones, RepositorioEjecucionesEf>();
        services.AddScoped<IRepositorioEvaluacionesFunciones, RepositorioEvaluacionesFuncionesEf>();
        services.AddScoped<IAlmacenEvidencias, AlmacenEvidenciasEf>();
        services.AddScoped<ITransaccionesMetrica, TransaccionesMetricaPostgreSql>();
        services.AddScoped<IRepositorioEstadosMetrica, RepositorioEstadosMetricaEf>();
        services.AddSingleton<ICatalogoMetricas, CatalogoMetricasEstatico>();
        services.AddSingleton<ILectorDocumentos, LectorDocumentos>();

        // Recursos de demostración reemplazables (D-21) y extracción SIMULADA del inventario desde el SRS (D-22).
        var ruta = configuration["Kem:DatosDemostracion:Ruta"] ?? "";
        var opciones = new OpcionesDatosDemostracion
        {
            Ruta = string.IsNullOrWhiteSpace(ruta) ? "" : Path.GetFullPath(Path.Combine(directorioContenido, ruta))
        };
        services.AddSingleton(opciones);
        services.AddSingleton<IFuenteDatosDemostracion, FuenteDatosDemostracionArchivos>();
        services.AddSingleton<IExtractorFuncionesSrs, ExtractorFuncionesSrsSimulado>();
        // Incrementos 4–6: recursos por métrica (alcance, capturas) y detección de campos SIMULADA (sin OCR de terceros).
        services.AddSingleton<IFuenteRecursosMetrica, FuenteRecursosMetricaArchivos>();
        services.AddSingleton<IDetectorCamposCaptura, DetectorCamposSimulado>();

        // Incremento 9: integración con la fase previa (Framework) y con los módulos integrados.
        services.AddScoped<IRepositorioVinculosIntegracion, RepositorioVinculosIntegracionEf>();
        services.AddSingleton(LeerOpcionesIntegracion(configuration));
        var modulos = new OpcionesModulosIntegrados
        {
            AccesibilidadUrlApi = configuration["Modulos:Accesibilidad:UrlApi"] ?? "",
            AccesibilidadUrlWeb = configuration["Modulos:Accesibilidad:UrlWeb"] ?? "",
            ProteccionErroresUrl = configuration["Modulos:ProteccionErrores:Url"] ?? "",
            TiempoEsperaSegundos = int.TryParse(configuration["Modulos:TiempoEsperaSegundos"], out var seg) ? seg : 10
        };
        services.AddSingleton(modulos);
        services.AddSingleton<IModuloAccesibilidad, ModuloAccesibilidadHttp>();
        services.AddSingleton<IModuloProteccionErrores, ModuloProteccionErroresHttp>();

        services.AddSingleton<IReloj, RelojSistema>();
        services.AddSingleton<IGeneradorIdentificadores, GeneradorIdentificadores>();
        return services;
    }

    private static OpcionesIntegracion LeerOpcionesIntegracion(IConfiguration configuration)
    {
        var o = new OpcionesIntegracion();
        var seccion = configuration.GetSection("Kem:Integracion");
        if (!string.IsNullOrWhiteSpace(seccion["UrlWeb"])) o.UrlWeb = seccion["UrlWeb"]!.Trim();
        if (!string.IsNullOrWhiteSpace(seccion["NivelObjetivoAccesibilidad"])) o.NivelObjetivoAccesibilidad = seccion["NivelObjetivoAccesibilidad"]!.Trim();
        var perfiles = seccion.GetSection("PerfilesAccesibilidad").GetChildren()
            .Select(c => c.Value?.Trim()).Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!).ToList();
        if (perfiles.Count > 0) o.PerfilesAccesibilidad = perfiles;
        if (!string.IsNullOrWhiteSpace(seccion["NombreFasePrevia"])) o.NombreFasePrevia = seccion["NombreFasePrevia"]!.Trim();
        if (!string.IsNullOrWhiteSpace(seccion["UrlRetornoPredeterminada"])) o.UrlRetornoPredeterminada = seccion["UrlRetornoPredeterminada"]!.Trim();
        // Conectado (hay clave) = sin creación ni selección manual, salvo que «Kem:CreacionManual» diga lo contrario.
        o.CreacionManual = bool.TryParse(configuration["Kem:CreacionManual"], out var manual)
            ? manual
            : string.IsNullOrWhiteSpace(seccion["Clave"]);
        return o;
    }

    /// <summary>Aplica las migraciones EF Core pendientes (ver docs/DECISIONES.md, D-04).</summary>
    public static async Task InicializarBaseDatosAsync(this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KemDbContext>();
        await db.Database.MigrateAsync(ct);
    }
}

internal sealed class RelojSistema : IReloj
{
    public DateTimeOffset Ahora => DateTimeOffset.UtcNow;
}

internal sealed class GeneradorIdentificadores : IGeneradorIdentificadores
{
    public Guid Nuevo() => Guid.CreateVersion7();
}
