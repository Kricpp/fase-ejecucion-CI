using Microsoft.Extensions.Configuration.CommandLine;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;

namespace Accesibilidad.Api.Configuracion;

/// <summary>Respuesta de GET /api/diagnostico/extractor-llm. Nunca contiene la clave completa.</summary>
public sealed record DiagnosticoExtractorLlm(
    string Proveedor,
    string Modelo,
    bool ClaveConfigurada,
    int LongitudClave,
    string? PrefijoClave,
    string OrigenProbable);

/// <summary>Inspecciona GROQ_API_KEY sin exponerla: longitud, 4 primeros caracteres y el origen que la aportó.</summary>
public static class DiagnosticoClaveLlm
{
    public const string ClaveConfiguracion = "GROQ_API_KEY";

    /// <summary>Por debajo de esta longitud no se devuelve prefijo: 4 caracteres serían casi toda la clave.</summary>
    public const int LongitudMinimaParaPrefijo = 8;

    public static class Origenes
    {
        public const string UserSecrets = "UserSecrets";
        public const string VariablesDeEntorno = "EnvironmentVariables";
        public const string AppSettings = "AppSettings";
        public const string LineaDeComandos = "CommandLine";
        public const string Otro = "Otro";
        public const string NoConfigurada = "NoConfigurada";
    }

    public static DiagnosticoExtractorLlm Diagnosticar(IConfiguration configuracion, string proveedor, string modelo)
    {
        var clave = configuracion[ClaveConfiguracion];
        var configurada = !string.IsNullOrEmpty(clave);
        return new DiagnosticoExtractorLlm(
            proveedor,
            modelo,
            configurada,
            clave?.Length ?? 0,
            configurada && clave!.Length >= LongitudMinimaParaPrefijo ? clave[..4] : null,
            configurada ? OrigenProbable(configuracion) : Origenes.NoConfigurada);
    }

    /// <summary>
    /// El último proveedor (el de mayor precedencia) que define la clave es el que la aporta.
    /// "Probable" porque solo se ve el tipo de proveedor, no de dónde lo leyó el sistema operativo.
    /// </summary>
    public static string OrigenProbable(IConfiguration configuracion)
    {
        if (configuracion is not IConfigurationRoot raiz)
            return Origenes.Otro;

        foreach (var proveedor in raiz.Providers.Reverse())
        {
            if (proveedor is ChainedConfigurationProvider { Configuration: var interna })
            {
                if (interna[ClaveConfiguracion] is { Length: > 0 })
                    return OrigenProbable(interna);
                continue;
            }

            if (!proveedor.TryGet(ClaveConfiguracion, out var valor))
                continue;
            if (string.IsNullOrEmpty(valor))
                return Origenes.NoConfigurada; // la fuente de mayor precedencia la deja vacía

            return proveedor switch
            {
                JsonConfigurationProvider { Source: var s } when ExtensionesUserSecrets.EsUserSecrets(s) => Origenes.UserSecrets,
                JsonConfigurationProvider { Source.Path: { } ruta } when ExtensionesUserSecrets.EsAppSettings(ruta) => Origenes.AppSettings,
                EnvironmentVariablesConfigurationProvider => Origenes.VariablesDeEntorno,
                CommandLineConfigurationProvider => Origenes.LineaDeComandos,
                _ => Origenes.Otro,
            };
        }

        return Origenes.NoConfigurada;
    }
}
