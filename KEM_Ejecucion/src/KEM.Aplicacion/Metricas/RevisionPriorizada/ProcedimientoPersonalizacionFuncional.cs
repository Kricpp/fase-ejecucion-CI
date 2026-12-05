using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.RevisionPriorizada;

namespace KEM.Aplicacion.Metricas.RevisionPriorizada;

/// <summary>
/// UOp-3-S · Personalización funcional (prototipo UOp-3-S_Functional_Customizability). Inventario propuesto del código
/// (precalculado en <c>datos-demostracion/UOp-3-S/catalogo.json</c>): el evaluador confirma o corrige cada propuesta.
/// Textos, reglas y exportaciones literales del prototipo.
/// </summary>
public sealed partial class ProcedimientoPersonalizacionFuncional(DependenciasProcedimiento d) : ProcedimientoRevisionPriorizada(d, Definicion)
{
    public const string Id = "UOp-3-S";
    public const string Pregunta = "custom";

    public static readonly ReglasRevision Definicion = new(Id,
    [
        new(Pregunta, "¿Cuál es la situación de esta función respecto a su personalización?",
        [
            new("yes", "Se puede personalizar.", CuentaA: true),
            new("should", "No se puede personalizar, pero debería poder hacerse."),
            new("no", "No necesita personalización.", ExcluyeB: true),
        ]),
    ], Cargas: 0, ExigePriorizar: false, ConfirmaAlComenzar: true, AnotacionSoloFavorable: false, AdmiteEvidencia: true,
        MensajeSinSeleccion: "Selecciona al menos una función.", ObservacionSalvoExcluida: true, EvidenciaSoloFavorable: true,
        PermiteAgregar: true);

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1", PermiteNoAplicable: true,
        JustificacionNoAplica: "Ninguna función fue marcada como necesaria para personalización (B = 0, regla del prototipo UOp-3-S).");

    protected override string ListaCatalogo => "functions";
    protected override string NombreArchivo => "KEM_UOp-3-S";
    protected override string ArchivoCsv => "KEM_UOp-3-S_Flota.csv";
    protected override string ArchivoJson => "KEM_UOp-3-S_Flota.json";
    protected override string Titulo => "Personalización funcional";
    protected override string[] CamposBusqueda => ["id", "title", "module", "short"];

    // ───────────── Acceso al ambiente (safeBase del prototipo) ─────────────

    [GeneratedRegex(@"/(?:private|public)(?:/.*)?$")] private static partial Regex RutaSpa();
    [GeneratedRegex(@"^/private(?:/[A-Za-z0-9_-]+)*$")] private static partial Regex RutaPrivada();

    /// <summary>Normaliza la dirección del ambiente: http/https, sin credenciales; añade «/#» (enrutamiento hash).</summary>
    public static string? BaseSegura(string? valor)
    {
        if (!Uri.TryCreate((valor ?? "").Trim(), UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")
            || u.UserInfo.Length > 0 || u.Host.Length == 0) return null;
        var ruta = RutaSpa().Replace(u.AbsolutePath, "").TrimEnd('/');
        return u.GetLeftPart(UriPartial.Authority) + ruta + "/#";
    }

    private async Task<string?> BaseCatalogoAsync(CancellationToken ct) =>
        (string?)(await D.Recursos.ObtenerAsync<JsonObject>(Id, "catalogo.json", ct))?.Datos["base_url"];

    protected override async Task<string?> AccesoAsync(EvaluacionRevisionPriorizada e, CancellationToken ct) =>
        BaseSegura(e.Estado.Acceso ?? await BaseCatalogoAsync(ct));

    /// <summary>«Nueva evaluación» conserva la dirección del ambiente, como el prototipo.</summary>
    protected override void ConservarAlReemplazar(EvaluacionRevisionPriorizada anterior, EvaluacionRevisionPriorizada nueva) =>
        nueva.FijarAcceso(anterior.Estado.Acceso);

    protected override async Task<IReadOnlyList<Guid>> AccionAdicionalAsync(EvaluacionRevisionPriorizada e, AccionRevision accion, CancellationToken ct)
    {
        switch (accion)
        {
            case RvGuardarAcceso a:
                e.FijarAcceso(BaseSegura(a.Direccion) ?? throw new ErrorDominio("Ingresa una dirección http o https válida."));
                return [];
            case RvAgregar a:
                e.Agregar(NuevaFuncion(e, a, await AccesoAsync(e, ct)));
                return [];
            default:
                throw new ErrorDominio("Acción no válida.");
        }
    }

    private static IEnumerable<string> Parametros(ItemRevision i) =>
        i.Datos.TryGetProperty("parameter_names", out var p) && p.ValueKind == JsonValueKind.Array
            ? p.EnumerateArray().Select(x => x.GetString() ?? "") : [];

    private ItemRevision NuevaFuncion(EvaluacionRevisionPriorizada e, RvAgregar a, string? baseAcceso)
    {
        string titulo = (a.Titulo ?? "").Trim(), modulo = (a.Modulo ?? "").Trim(), sentido = (a.Descripcion ?? "").Trim(),
            parametro = (a.Parametro ?? "").Trim(), enlace = (a.Enlace ?? "").Trim();
        if (titulo.Length == 0 || modulo.Length == 0 || sentido.Length == 0)
            throw new ErrorDominio("Completa el nombre, el módulo y qué se puede personalizar.");
        if (titulo.Length > 140 || modulo.Length > 70 || sentido.Length > 800 || parametro.Length > 120)
            throw new ErrorDominio("Revisa la longitud de los campos.");
        var ruta = "/private/parameter";
        if (enlace.Length > 0)
        {
            if (!Uri.TryCreate(enlace, UriKind.Absolute, out var u) || !Uri.TryCreate(baseAcceso, UriKind.Absolute, out var b)
                || u.GetLeftPart(UriPartial.Authority) != b.GetLeftPart(UriPartial.Authority) || u.UserInfo.Length > 0)
                throw new ErrorDominio("Usa un enlace a una función del mismo ambiente de Flota.");
            ruta = u.Fragment.StartsWith("#/private", StringComparison.Ordinal) ? u.Fragment[1..] : u.AbsolutePath;
            if (!RutaPrivada().IsMatch(ruta)) throw new ErrorDominio("Usa un enlace a una función del mismo ambiente de Flota.");
        }
        if (e.Estado.Items.Any(i => string.Equals(i.Texto("title"), titulo, StringComparison.CurrentCultureIgnoreCase)
                                    || (parametro.Length > 0 && Parametros(i).Any(p => string.Equals(p, parametro, StringComparison.CurrentCultureIgnoreCase)))))
            throw new ErrorDominio("Esa función o parámetro ya está en el inventario.");
        var n = D.Reloj.Ahora.ToUnixTimeMilliseconds();
        while (e.Estado.Items.Any(i => i.Id == $"U{n}")) n++;
        var f = new JsonObject
        {
            ["id"] = $"U{n}", ["title"] = titulo, ["module"] = modulo, ["short"] = sentido.Length > 160 ? sentido[..160] : sentido,
            ["description"] = "Personalizar: " + sentido, ["parameter_names"] = parametro.Length > 0 ? new JsonArray(parametro) : new JsonArray(),
            ["path"] = ruta, ["menu_path"] = modulo, ["cta"] = "Abrir función ↗", ["source"] = "user", ["suggested_choice"] = null,
            ["role"] = "Según tus permisos", ["images"] = new JsonArray(), ["manual_url"] = null,
            ["evidence_hint"] = "Propuesta añadida por el usuario; compruébala en SIGES.",
            ["steps"] = new JsonArray("Abre el enlace de la función.", "Localiza la opción o parámetro que describes.",
                "Comprueba si puedes guardar esa configuración y reutilizarla.")
        };
        return new ItemRevision($"U{n}", [Pregunta], JsonSerializer.SerializeToElement(f));
    }

    // ───────────── Exportaciones (report() y csv() del prototipo) ─────────────

    private static readonly Dictionary<string, string> Etiquetas = new()
    {
        ["yes"] = "Se puede personalizar.", ["should"] = "No se puede personalizar, pero debería poder hacerse.", ["no"] = "No necesita personalización."
    };

    private static string Etiqueta(string? v) => v is not null && Etiquetas.TryGetValue(v, out var t) ? t : "Pendiente";

    private static JsonNode? Nodo(ItemRevision i, string campo) =>
        i.Datos.TryGetProperty(campo, out var v) ? JsonNode.Parse(v.GetRawText()) : null;

    protected override async Task<JsonObject> InformeAsync(ContextoProcedimiento<EvaluacionRevisionPriorizada> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var r = e.Resultado()!;
        var acceso = await AccesoAsync(e, ct);
        var sel = e.Seleccionados().ToList();
        var items = new JsonArray();
        foreach (var i in sel)
        {
            var resp = e.RespuestaDe(i.Id);
            var v = resp.Valor(Pregunta);
            var usuario = i.Texto("source") == "user";
            var imagenes = new JsonArray();
            if (Nodo(i, "images") is JsonArray ims)
                foreach (var im in ims.OfType<JsonObject>()) { var copia = (JsonObject)im.DeepClone(); copia.Remove("file"); imagenes.Add(copia); }
            items.Add(new JsonObject
            {
                ["id"] = i.Id, ["title"] = i.Texto("title"), ["manual_url"] = i.Texto("manual_url") is { Length: > 0 } m ? m : null,
                ["source"] = usuario ? "user" : "code_scan", ["suggested_choice"] = i.Texto("suggested_choice") is { Length: > 0 } s ? s : null,
                ["confirmed_by_user"] = v is not null, ["parameter_names"] = Nodo(i, "parameter_names") ?? new JsonArray(),
                ["code_evidence"] = Nodo(i, "code_evidence"),
                ["function_url"] = acceso is null ? null : acceso + i.Texto("path"),
                ["test_steps"] = Nodo(i, "steps"),
                ["route_verification"] = usuario ? "Ruta aportada por el usuario; sin comprobación"
                    : "Ruta identificada en el frontend; acceso del ambiente requiere comprobación",
                ["evidence_scope"] = i.Texto("evidence_hint"), ["response"] = v, ["response_label"] = Etiqueta(v),
                ["benefits_from_customization"] = v is null ? null : v != "no",
                ["customizable"] = v == "yes" ? true : v == "should" ? false : null,
                ["in_A"] = v == "yes", ["in_B"] = v is not null && v != "no", ["note"] = v == "no" ? "" : resp.Observacion,
                ["screenshot"] = v == "yes" && resp.Evidencia is { } ev ? await DataUriAsync(c.Ejecucion.Id, ImagenRef.DeEvidencia(ev.Id), ct) : null,
                ["context_images"] = imagenes
            });
        }
        return new JsonObject
        {
            ["metric"] = Id, ["title"] = Titulo, ["system"] = e.Estado.Sistema, ["exported_at"] = Exportacion.FechaIso(D.Reloj.Ahora),
            ["scope"] = "Funciones seleccionadas por el evaluador", ["A"] = r.A, ["B"] = r.B, ["X"] = r.X is { } x ? (double)x : null,
            ["selected"] = sel.Count, ["pending"] = 0, ["excluded"] = sel.Count - r.B, ["items"] = items
        };
    }

    protected override IEnumerable<IEnumerable<object?>> FilasCsv(EvaluacionRevisionPriorizada e)
    {
        var r = e.Resultado()!;
        yield return ["Métrica", "Sistema", "A", "B", "X"];
        yield return [Id, e.Estado.Sistema, r.A, r.B, Numero(r.X)];
        yield return [];
        yield return ["ID", "Función", "Respuesta", "A", "B", "Observación", "Captura adicional", "Manual"];
        foreach (var i in e.Seleccionados())
        {
            var resp = e.RespuestaDe(i.Id);
            var v = resp.Valor(Pregunta);
            yield return [i.Id, i.Texto("title"), Etiqueta(v), v == "yes" ? 1 : 0, v is not null && v != "no" ? 1 : 0,
                v == "no" ? "" : resp.Observacion, v == "yes" && resp.Evidencia is not null ? "Sí" : "No", i.Texto("manual_url")];
        }
    }

    protected override IReadOnlyList<string> Columnas => ["Función", "Respuesta", "A", "B", "Observación"];

    protected override IReadOnlyList<string> Celdas(EvaluacionRevisionPriorizada e, ItemRevision i)
    {
        var resp = e.RespuestaDe(i.Id);
        var v = resp.Valor(Pregunta);
        return [i.Texto("title"), Etiqueta(v), v == "yes" ? "1" : "0", v == "no" ? "0" : "1", resp.Observacion is { Length: > 0 } o ? o : "—"];
    }
}
