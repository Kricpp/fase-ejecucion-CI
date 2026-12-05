using System.Text.Json;
using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Dominio;

namespace Accesibilidad.Infraestructura.Importacion;

/// <summary>
/// Lee y valida el contrato JSON de funciones (sección 7 del encargo). Sustituye, en esta etapa, a la
/// extracción con LLM. Validación estricta: campos desconocidos, campos faltantes y valores fuera de dominio
/// se reportan todos juntos, cada uno con la ruta JSON del problema.
/// </summary>
public sealed class ImportadorFuncionesJson : IFuentesFunciones
{
    public const int MaximoFunciones = 500;
    private const string CamposRaiz = "evaluacionId, funciones, idiomasRequeridos";
    private const string CamposFuncion = "id, nombre, descripcion, paginaFuente, estado";

    private static readonly JsonSerializerOptions Opciones = new()
    {
        AllowTrailingCommas = false,
        PropertyNameCaseInsensitive = false,
    };

    public ResultadoLecturaFunciones Leer(string contenido)
    {
        if (string.IsNullOrWhiteSpace(contenido))
            return ResultadoLecturaFunciones.Invalido(new[] { "$: el contenido está vacío; se esperaba el contrato JSON de funciones." });

        ImportacionFuncionesSolicitud? solicitud;
        try
        {
            solicitud = JsonSerializer.Deserialize<ImportacionFuncionesSolicitud>(contenido, Opciones);
        }
        catch (JsonException ex)
        {
            var ruta = string.IsNullOrEmpty(ex.Path) ? "$" : ex.Path;
            return ResultadoLecturaFunciones.Invalido(new[] { $"{ruta}: JSON mal formado o con un tipo no válido ({ex.Message})" });
        }

        return solicitud is null
            ? ResultadoLecturaFunciones.Invalido(new[] { "$: se esperaba un objeto." })
            : Validar(solicitud);
    }

    public ResultadoLecturaFunciones Validar(ImportacionFuncionesSolicitud s)
    {
        var errores = new List<string>();
        NoReconocidos(s.CamposNoReconocidos, "$", CamposRaiz, errores);

        var evaluacionId = Guid.Empty;
        if (s.EvaluacionId is null) errores.Add("$.evaluacionId: campo obligatorio.");
        else if (!Guid.TryParse(s.EvaluacionId, out evaluacionId)) errores.Add("$.evaluacionId: debe ser un GUID en texto.");

        var funciones = new List<FuncionImportada>();
        if (s.Funciones is null) errores.Add("$.funciones: campo obligatorio.");
        else if (s.Funciones.Count == 0) errores.Add("$.funciones: debe tener al menos una función.");
        else if (s.Funciones.Count > MaximoFunciones) errores.Add($"$.funciones: máximo {MaximoFunciones} funciones.");
        else
        {
            var ids = new HashSet<string>();
            for (var i = 0; i < s.Funciones.Count; i++)
            {
                var f = LeerFuncion(s.Funciones[i], $"$.funciones[{i}]", errores);
                if (f is null) continue;
                if (!ids.Add(f.Id)) errores.Add($"$.funciones[{i}].id: '{f.Id}' está repetido.");
                funciones.Add(f);
            }
        }

        var idiomas = new List<string>();
        if (s.IdiomasRequeridos is null) errores.Add("$.idiomasRequeridos: campo obligatorio (puede ser un arreglo vacío).");
        else
            for (var i = 0; i < s.IdiomasRequeridos.Count; i++)
            {
                var ruta = $"$.idiomasRequeridos[{i}]";
                var texto = s.IdiomasRequeridos[i];
                if (texto is null || !Formatos.CodigoIdioma().IsMatch(texto))
                {
                    errores.Add($"{ruta}: código de idioma no válido (ej.: es, en, pt-BR).");
                    continue;
                }
                var codigo = Formatos.NormalizarIdioma(texto);
                if (idiomas.Contains(codigo)) errores.Add($"{ruta}: '{codigo}' está repetido.");
                else idiomas.Add(codigo);
            }

        return errores.Count > 0
            ? ResultadoLecturaFunciones.Invalido(errores)
            : ResultadoLecturaFunciones.Valido(new ContratoFunciones(evaluacionId, funciones, idiomas));
    }

    private static FuncionImportada? LeerFuncion(FuncionImportacionSolicitud? f, string ruta, List<string> errores)
    {
        if (f is null)
        {
            errores.Add($"{ruta}: se esperaba un objeto.");
            return null;
        }
        var antes = errores.Count;
        NoReconocidos(f.CamposNoReconocidos, ruta, CamposFuncion, errores);

        var id = Texto(f.Id, "id", ruta, obligatorio: true, maximo: 50, errores);
        if (id is not null && id.Length > 0 && !Formatos.IdFuncion().IsMatch(id))
            errores.Add($"{ruta}.id: solo letras, dígitos, '.', '-' o '_' (máx. 50).");
        var nombre = Texto(f.Nombre, "nombre", ruta, obligatorio: true, maximo: 200, errores);
        var descripcion = Texto(f.Descripcion, "descripcion", ruta, obligatorio: false, maximo: 2000, errores) ?? "";
        var pagina = Texto(f.PaginaFuente, "paginaFuente", ruta, obligatorio: false, maximo: 100, errores) ?? "";
        var estadoTexto = Texto(f.Estado, "estado", ruta, obligatorio: false, maximo: 30, errores);

        var estado = EstadoFuncion.Propuesta;
        if (estadoTexto is not null && !TextoDominio.TryEstado(estadoTexto, out estado))
            errores.Add($"{ruta}.estado: '{estadoTexto}' no válido. Valores: {TextoDominio.Valores<EstadoFuncion>()}.");

        return errores.Count > antes ? null : new FuncionImportada(id!, nombre!, descripcion, pagina, estado);
    }

    private static string? Texto(string? valor, string campo, string ruta, bool obligatorio, int maximo, List<string> errores)
    {
        if (valor is null)
        {
            if (obligatorio) errores.Add($"{ruta}.{campo}: campo obligatorio.");
            return null;
        }
        var v = valor.Trim();
        if (obligatorio && v.Length == 0) errores.Add($"{ruta}.{campo}: no puede estar vacío.");
        if (v.Length > maximo) errores.Add($"{ruta}.{campo}: máximo {maximo} caracteres.");
        return v;
    }

    private static void NoReconocidos(Dictionary<string, JsonElement>? extra, string ruta, string permitidos, List<string> errores)
    {
        if (extra is null) return;
        foreach (var nombre in extra.Keys)
            errores.Add($"{ruta}.{nombre}: campo no reconocido. Permitidos: {permitidos}.");
    }
}
