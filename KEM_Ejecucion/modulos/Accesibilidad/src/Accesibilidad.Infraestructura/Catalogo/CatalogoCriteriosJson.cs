using System.Text.Json;
using System.Text.Json.Serialization;
using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Dominio;

namespace Accesibilidad.Infraestructura.Catalogo;

/// <summary>
/// Catálogo de criterios leído de Datos/criterios_catalogo.json al iniciar (sección 6 del encargo).
/// Es inmutable durante la vida del proceso.
/// </summary>
public sealed class CatalogoCriteriosJson : ICatalogoCriterios
{
    private readonly Dictionary<string, Criterio> _porId;

    private CatalogoCriteriosJson(IReadOnlyList<Criterio> criterios)
    {
        Todos = criterios;
        _porId = criterios.ToDictionary(c => c.Id);
    }

    public IReadOnlyList<Criterio> Todos { get; }

    public Criterio? Buscar(string id) => _porId.GetValueOrDefault(id);

    public static CatalogoCriteriosJson CargarDesdeArchivo(string ruta)
    {
        if (!File.Exists(ruta))
            throw new FileNotFoundException($"No se encontró el catálogo de criterios en '{ruta}'.", ruta);
        return CargarDesdeTexto(File.ReadAllText(ruta));
    }

    public static CatalogoCriteriosJson CargarDesdeTexto(string json)
    {
        List<CriterioJson>? filas;
        try
        {
            filas = JsonSerializer.Deserialize<List<CriterioJson>>(json, new JsonSerializerOptions
            {
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            });
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"El catálogo de criterios no es JSON válido: {ex.Message}", ex);
        }

        if (filas is null || filas.Count == 0) throw new InvalidDataException("El catálogo de criterios está vacío.");

        var errores = new List<string>();
        var criterios = new List<Criterio>();
        var ids = new HashSet<string>();
        foreach (var f in filas)
        {
            var id = f.Id?.Trim() ?? "";
            if (id.Length == 0) { errores.Add("Hay un criterio sin id."); continue; }
            if (!ids.Add(id)) errores.Add($"{id}: id repetido.");
            if (!TextoDominio.TryNivel(f.Nivel, out var nivel)) errores.Add($"{id}: nivel '{f.Nivel}' no válido.");
            var perfiles = new List<PerfilDiscapacidad>();
            foreach (var p in f.Perfiles ?? new List<string>())
            {
                if (TextoDominio.TryPerfil(p, out var perfil)) { if (!perfiles.Contains(perfil)) perfiles.Add(perfil); }
                else errores.Add($"{id}: perfil '{p}' no válido.");
            }
            if (perfiles.Count == 0) errores.Add($"{id}: sin perfiles.");
            if (string.IsNullOrWhiteSpace(f.Pregunta)) errores.Add($"{id}: sin pregunta.");

            criterios.Add(new Criterio(id, f.NombreEs ?? "", f.NombreEn ?? "", nivel, perfiles,
                f.Pregunta ?? "", f.ComoVerificar ?? "", f.Recomendacion ?? ""));
        }

        if (errores.Count > 0)
            throw new InvalidDataException("Catálogo de criterios inválido:\n - " + string.Join("\n - ", errores));
        return new CatalogoCriteriosJson(criterios);
    }

    /// <summary>Forma del archivo: nombres de campo en snake_case, tal como los define el encargo.</summary>
    private sealed class CriterioJson
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("nombre_es")] public string? NombreEs { get; set; }
        [JsonPropertyName("nombre_en")] public string? NombreEn { get; set; }
        [JsonPropertyName("nivel")] public string? Nivel { get; set; }
        [JsonPropertyName("perfiles")] public List<string>? Perfiles { get; set; }
        [JsonPropertyName("pregunta")] public string? Pregunta { get; set; }
        [JsonPropertyName("como_verificar")] public string? ComoVerificar { get; set; }
        [JsonPropertyName("recomendacion")] public string? Recomendacion { get; set; }
    }
}
