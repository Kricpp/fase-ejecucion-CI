using KEM.Aplicacion.Metricas;
using KEM.Infraestructura.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace KEM.Pruebas.Integracion;

/// <summary>
/// Host en memoria de KEM.Api sobre PostgreSQL: cada fábrica crea una base temporal propia (kem_pruebas_*), aplica las
/// migraciones al arrancar y la elimina al finalizar. La cadena base se toma de la variable de entorno
/// ConnectionStrings__Kem o de los user secrets de KEM.Api (los crea scripts/kem.ps1 pg-init); nunca del código.
/// </summary>
public class FabricaApiKem : WebApplicationFactory<Program>
{
    private const string IdSecretosApi = "kem-ejecucion-api";

    private readonly string cadenaPruebas;
    private readonly bool eliminarBaseAlFinal = true;

    /// <summary>Cadena de la base temporal (para reabrir la API sobre los mismos datos en CP-07).</summary>
    public string CadenaPruebas => cadenaPruebas;

    /// <summary>Reabre la API sobre una base temporal existente (simula cerrar y volver a abrir la aplicación).</summary>
    protected FabricaApiKem(string cadenaExistente)
    {
        cadenaPruebas = cadenaExistente;
        eliminarBaseAlFinal = false;
    }

    public FabricaApiKem()
    {
        var configuracion = new ConfigurationBuilder()
            .AddUserSecrets(IdSecretosApi)
            .AddEnvironmentVariables()
            .Build();
        var cadenaBase = configuracion.GetConnectionString("Kem");
        if (string.IsNullOrWhiteSpace(cadenaBase) || !cadenaBase.Contains("Password", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Las pruebas de integración requieren PostgreSQL. Ejecuta './scripts/kem.ps1 pg-init' (o pg-start) o define " +
                "la variable de entorno ConnectionStrings__Kem con una cadena que incluya credenciales.");

        cadenaPruebas = new NpgsqlConnectionStringBuilder(cadenaBase)
        {
            Database = $"kem_pruebas_{Guid.NewGuid():N}",
            // Sin agrupación para poder eliminar la base temporal al terminar sin conexiones colgadas.
            Pooling = false
        }.ConnectionString;
    }

    /// <summary>Directorio de recursos de demostración de prueba (fixtures sintéticos); null = sin recursos.</summary>
    protected virtual string? RutaDatosDemostracion => null;

    protected virtual void RegistrarServiciosDePrueba(IServiceCollection services) { }

    /// <summary>"true"/"false" fuerza el modo; "" deja la regla por defecto (sin clave de integración = manual).</summary>
    protected virtual string CreacionManual => "true";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Kem", cadenaPruebas);
        builder.UseSetting("Kem:DatosDemostracion:Ruta", RutaDatosDemostracion ?? Path.Combine(Path.GetTempPath(), $"kem-sin-demo-{Guid.NewGuid():N}"));
        // Determinista frente a variables de entorno del equipo: las pruebas generales usan la creación manual.
        builder.UseSetting("Kem:CreacionManual", CreacionManual);
        builder.ConfigureTestServices(RegistrarServiciosDePrueba);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing || !eliminarBaseAlFinal) return;
        try
        {
            using var db = new KemDbContext(new DbContextOptionsBuilder<KemDbContext>().UseNpgsql(cadenaPruebas).Options);
            db.Database.EnsureDeleted();
        }
        catch (NpgsqlException) { /* limpieza best-effort de la base temporal */ }
    }
}

/// <summary>
/// Variante con estrategias falsas para ULe-4-S y UOp-5-S (métricas aún no implementadas): permite probar el núcleo de
/// ejecución genérico sin depender de los flujos reales de ULe-1-G y UAp-1-G (no altera el catálogo ni las fórmulas).
/// </summary>
public sealed class FabricaApiKemConEstrategias : FabricaApiKem
{
    protected override void RegistrarServiciosDePrueba(IServiceCollection services)
    {
        foreach (var id in new[] { "ULe-4-S", "UOp-5-S" })
            if (!services.Any(d => d.ServiceType == typeof(IEstrategiaMetrica) && d.ImplementationInstance is IEstrategiaMetrica e && e.MetricaId == id))
                services.AddSingleton<IEstrategiaMetrica>(new EstrategiaFalsa(id));
    }

    private sealed record EstrategiaFalsa(string MetricaId) : IEstrategiaMetrica
    {
        public string Version => "prueba";
    }
}
