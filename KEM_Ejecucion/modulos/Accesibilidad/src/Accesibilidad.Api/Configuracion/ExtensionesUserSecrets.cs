using Microsoft.Extensions.Configuration.Json;

namespace Accesibilidad.Api.Configuracion;

public static class ExtensionesUserSecrets
{
    /// <summary>
    /// En Development garantiza que los user-secrets (UserSecretsId "accesibilidad-api-tesis") estén cargados,
    /// respetando la precedencia estándar:
    /// línea de comandos &gt; variables de entorno &gt; user-secrets &gt; appsettings.Development.json &gt; appsettings.json.
    /// <para>
    /// WebApplication.CreateBuilder ya los agrega en ese lugar cuando el ensamblado tiene UserSecretsId; en ese caso
    /// no se hace nada. Si faltan, la fuente se <b>inserta</b> justo después de los appsettings: un
    /// <c>AddUserSecrets</c> al final la pondría por encima de las variables de entorno y la línea de comandos.
    /// </para>
    /// Fuera de Development no se cargan user-secrets (en producción la clave llega por variable de entorno).
    /// </summary>
    public static WebApplicationBuilder AgregarUserSecretsEnDesarrollo(this WebApplicationBuilder builder)
    {
        if (!builder.Environment.IsDevelopment())
            return builder;

        var fuentes = ((IConfigurationBuilder)builder.Configuration).Sources;
        if (fuentes.Any(EsUserSecrets))
            return builder;

        var fuente = new ConfigurationBuilder().AddUserSecrets<Program>(optional: true).Sources.Single();
        var ultimaAppSettings = -1;
        for (var i = 0; i < fuentes.Count; i++)
            if (fuentes[i] is JsonConfigurationSource { Path: { } ruta } && EsAppSettings(ruta))
                ultimaAppSettings = i;

        fuentes.Insert(ultimaAppSettings + 1, fuente);
        return builder;
    }

    /// <summary>AddUserSecrets usa un JsonConfigurationSource con Path "secrets.json" (fuera del repositorio).</summary>
    internal static bool EsUserSecrets(IConfigurationSource fuente) =>
        fuente is JsonConfigurationSource { Path: "secrets.json" };

    internal static bool EsAppSettings(string ruta) =>
        Path.GetFileName(ruta).StartsWith("appsettings", StringComparison.OrdinalIgnoreCase);
}
