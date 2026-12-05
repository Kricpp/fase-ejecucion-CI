using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Infraestructura.Analisis;
using Accesibilidad.Infraestructura.Seguridad;
using Microsoft.AspNetCore.DataProtection;
using Accesibilidad.Infraestructura.Extraccion;
using Microsoft.Extensions.Options;
using Accesibilidad.Infraestructura.Catalogo;
using Accesibilidad.Infraestructura.Importacion;
using Accesibilidad.Infraestructura.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Accesibilidad.Infraestructura;

public static class ExtensionesInfraestructura
{
    public const string SeccionBaseDatos = "BaseDatos";
    public const string NombreCadenaConexion = "Accesibilidad";

    /// <summary>
    /// Registra persistencia, catálogo, importador y analizador.
    /// BaseDatos:Proveedor = "Sqlite" (por defecto), "SqlServer" o "PostgreSql"; cadena en ConnectionStrings:Accesibilidad.
    /// Catalogo:Ruta = ruta del JSON del catálogo (relativa a la carpeta de la aplicación).
    /// </summary>
    public static IServiceCollection AgregarInfraestructura(this IServiceCollection services, IConfiguration config)
    {
        var proveedor = config[$"{SeccionBaseDatos}:Proveedor"] ?? "Sqlite";
        var cadena = config.GetConnectionString(NombreCadenaConexion) ?? "Data Source=accesibilidad.db";

        services.AddDbContext<AccesibilidadDbContext>(o =>
        {
            switch (proveedor.Trim().ToLowerInvariant())
            {
                case "sqlite": o.UseSqlite(cadena); break;
                case "sqlserver": o.UseSqlServer(cadena); break;
                // Integración con KEM: misma instancia PostgreSQL que KEM, base propia (p. ej. kem_accesibilidad).
                case "postgresql": o.UseNpgsql(cadena); break;
                default:
                    throw new InvalidOperationException(
                        $"BaseDatos:Proveedor '{proveedor}' no soportado. Use 'Sqlite', 'SqlServer' o 'PostgreSql'.");
            }
        });
        services.AddScoped<IRepositorioEvaluaciones, RepositorioEvaluaciones>();

        var rutaCatalogo = config["Catalogo:Ruta"] ?? Path.Combine("Datos", "criterios_catalogo.json");
        if (!Path.IsPathRooted(rutaCatalogo)) rutaCatalogo = Path.Combine(AppContext.BaseDirectory, rutaCatalogo);
        services.AddSingleton<ICatalogoCriterios>(_ => CatalogoCriteriosJson.CargarDesdeArchivo(rutaCatalogo));

        services.AddSingleton<IFuentesFunciones, ImportadorFuncionesJson>();
        services.AddSingleton<IAnalizadorAutomatico, AnalizadorAutomaticoNulo>();

        // Credenciales del ambiente de prueba: Data Protection viene en el framework compartido de ASP.NET Core.
        services.AddDataProtection();
        services.AddSingleton<IProtectorCredenciales, ProtectorCredencialesDataProtection>();

        AgregarExtraccionFunciones(services, config);
        return services;
    }

    /// <summary>
    /// Vía automática del paso 2. Bandera ExtractorLlm:ProveedorNombre: "Groq" → ExtractorFuncionesGroq
    /// (cliente tipado vía IHttpClientFactory); cualquier otro valor → ExtractorFuncionesNulo (501).
    /// </summary>
    private static void AgregarExtraccionFunciones(IServiceCollection services, IConfiguration config)
    {
        services.AddSingleton<ILectorDocumento, LectorDocumentoDocx>();
        services.AddSingleton<ILectorDocumento, LectorDocumentoPdf>();

        var opciones = new OpcionesExtractorLlm();
        config.GetSection(OpcionesExtractorLlm.Seccion).Bind(opciones);
        if (opciones.UsaGroq)
        {
            services.AddHttpClient<GroqHttpClient>((sp, http) =>
            {
                var o = sp.GetRequiredService<IOptions<OpcionesExtractorLlm>>().Value;
                http.BaseAddress = new Uri(o.UrlBase.TrimEnd('/') + "/");
                http.Timeout = TimeSpan.FromSeconds(o.TimeoutSegundos);
            });
            services.AddTransient<IExtractorFuncionesDesdeDocumento, ExtractorFuncionesGroq>();
        }
        else
        {
            services.AddSingleton<IExtractorFuncionesDesdeDocumento, ExtractorFuncionesNulo>();
        }
    }

    /// <summary>
    /// Crea el esquema si no existe. Se usa EnsureCreated (no migraciones) para que el esquema no dependa
    /// del proveedor elegido; ver README.
    /// </summary>
    public static void InicializarBaseDatos(IServiceProvider servicios)
    {
        using var scope = servicios.CreateScope();
        scope.ServiceProvider.GetRequiredService<AccesibilidadDbContext>().Database.EnsureCreated();
        // Fuerza la carga del catálogo al iniciar: si el archivo es inválido, la aplicación no arranca.
        _ = scope.ServiceProvider.GetRequiredService<ICatalogoCriterios>();
    }
}
