using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Errores;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Metricas.RevisionPriorizada;
using KEM.Aplicacion.Puertos;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.ConsistenciaOperativa;
using KEM.Dominio.Metricas.EsteticaInterfaz;
using static KEM.Aplicacion.Metricas.Procedimientos.FichaHtml;

namespace KEM.Aplicacion.Metricas.Incremento7;

internal static class JsonNodos
{
    public static string Cadena(JsonNode? n, string campo) => n?[campo] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
    public static int Entero(JsonNode? n, string campo) => n?[campo] is JsonValue v && v.TryGetValue<int>(out var i) ? i : 0;
    public static double Real(JsonNode? n, string campo) => n?[campo] is JsonValue v && v.TryGetValue<double>(out var d) ? d : double.NaN;
    public static bool Logico(JsonNode? n, string campo) => n?[campo] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
    public static IEnumerable<JsonNode> Lista(JsonNode? n, string campo) => (n?[campo] as JsonArray)?.OfType<JsonNode>() ?? [];

    public static readonly JsonSerializerOptions Legible = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static ArchivoDescargable Json(string nombre, JsonObject o) =>
        new(nombre, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(o.ToJsonString(Legible)));

    public static double? Real(decimal? x) => x is { } v ? (double)v : null;
}

/// <summary>
/// UOp-1-G · Consistencia operativa (prototipo Operability/UOp-1-G_Operational_Consistency). Tareas, pasos e imágenes
/// del manual extraídos sin cambios a <c>datos-demostracion/UOp-1-G/</c> (tareas.json + imagenes/T0n_nn.ext).
/// </summary>
public sealed class ProcedimientoConsistenciaOperativa(DependenciasProcedimiento d)
    : ProcedimientoMetrica<EvaluacionConsistenciaOperativa, EstadoConsistenciaOperativa, EvaluacionConsistenciaOperativaDto>(d),
      IProcedimientoConAcciones<EvaluacionConsistenciaOperativaDto, AccionConsistenciaOperativa>, IProcedimientoExportable
{
    public const string Id = EvaluacionConsistenciaOperativa.Id;
    public const string Titulo = "Consistencia operativa";
    private const string Archivo = "tareas.json";

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;

    /// <summary>«imagenes/T01/01.png» del prototipo → «T01_01.png» en la carpeta plana de recursos.</summary>
    public static string ArchivoPlano(string original)
    {
        var partes = original.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        return partes.Length >= 2 ? $"{partes[^2]}_{partes[^1]}" : original;
    }

    private async Task<(RecursoDemostracion<JsonObject> R, List<TareaOperativa> Tareas)?> LeerAsync(CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<JsonObject>(Id, Archivo, ct);
        if (r is null) return null;
        if (JsonNodos.Cadena(r.Datos, "metric") != Id) throw new ErrorDominio($"El recurso '{r.Fuente}' no corresponde a la métrica {Id}.");
        var tareas = JsonNodos.Lista(r.Datos, "tasks").Select(t => new TareaOperativa(
            JsonNodos.Cadena(t, "id"), JsonNodos.Cadena(t, "task"), JsonNodos.Cadena(t, "group"), JsonNodos.Cadena(t, "module"),
            JsonNodos.Cadena(t, "source_url"), JsonNodos.Lista(t, "notes").Select(n => n.GetValue<string>()).ToList(),
            JsonNodos.Lista(t, "steps").Select(s => new PasoOperativo(JsonNodos.Cadena(s, "id"), JsonNodos.Entero(s, "order"),
                JsonNodos.Cadena(s, "title"), JsonNodos.Cadena(s, "action"), s["branch"] is JsonValue b ? b.GetValue<string>() : null,
                JsonNodos.Logico(s, "optional"),
                JsonNodos.Lista(s, "images").Select(i => new ImagenPasoOperativo(ArchivoPlano(JsonNodos.Cadena(i, "file")),
                    JsonNodos.Entero(i, "width"), JsonNodos.Entero(i, "height"), JsonNodos.Cadena(i, "url"))).ToList())).ToList())).ToList();
        return (r, tareas);
    }

    protected override async Task<EvaluacionConsistenciaOperativa> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        if (await LeerAsync(ct) is not { } x) return EvaluacionConsistenciaOperativa.Crear(ejecucionId, "", null, []);
        var etiqueta = "Tareas y capturas del manual de SIGES Flota incorporadas en el prototipo UOp-1-G · "
                       + JsonNodos.Cadena(x.R.Datos, "evidence_scope");
        return EvaluacionConsistenciaOperativa.Crear(ejecucionId, JsonNodos.Cadena(x.R.Datos, "system"),
            new OrigenAlcance(etiqueta, x.R.Fuente, x.R.Huella, false), x.Tareas);
    }

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) => (await LeerAsync(ct))?.R.Huella;
    protected override EvaluacionConsistenciaOperativa Rehidratar(EstadoConsistenciaOperativa estado) => EvaluacionConsistenciaOperativa.Rehidratar(estado);
    protected override EstadoConsistenciaOperativa Instantanea(EvaluacionConsistenciaOperativa e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionConsistenciaOperativa e) => e.Estado.Origen;
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionConsistenciaOperativa e) => [];

    public Task<EvaluacionConsistenciaOperativaDto> EjecutarAsync(Guid ejecucionId, AccionConsistenciaOperativa accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (accion is CoReiniciar) return ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case CoIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case CoAsignar a: e.Asignar(a.TareaId, a.GrupoId); break;
                case CoRenombrar a: e.Renombrar(a.GrupoId, a.Nombre); break;
                case CoCrearGrupo: e.CrearGrupo(); break;
                case CoEliminarGrupo a: e.EliminarGrupo(a.GrupoId); break;
                case CoAgruparPorTipo: e.AgruparPorTipo(); break;
                case CoConfirmar: e.Confirmar(); break;
                case CoNavegar a: e.Navegar(a.Paso, a.Grupo); break;
                case CoResponder a: e.Responder(a.GrupoId, a.Eleccion); break;
                case CoMarcarAfectada a: e.MarcarAfectada(a.GrupoId, a.TareaId, a.Afectada); break;
                case CoAnotar a: e.Anotar(a.GrupoId, a.Nota); break;
                case CoDejarPendiente a: e.DejarPendiente(a.GrupoId); break;
                default: throw new ErrorDominio("Acción no válida.");
            }
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });
    }

    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? FormatoMedida.Fijo(x, 3) : "No calculable",
        r.X is { } y ? FormatoMedida.Fijo(y * 100, 1) + " %" : "Si B = 0, el resultado no es calculable.");

    protected override Task<EvaluacionConsistenciaOperativaDto> ADtoAsync(ContextoProcedimiento<EvaluacionConsistenciaOperativa> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var (a, b) = e.Conteos();
        if (s.Tareas.Count == 0) c.Mensaje ??= "El alcance está vacío: revisa datos-demostracion/UOp-1-G/.";
        return Task.FromResult(new EvaluacionConsistenciaOperativaDto(encabezado, s.Sistema, s.Tareas, s.Grupos, s.Asignacion, s.Respuestas,
            EvaluacionConsistenciaOperativa.Opciones, s.Confirmada, s.Actual, s.Paso, s.IndicacionesVistas,
            Enumerable.Range(0, 4).Select(e.Permitido).ToList(), e.GruposValidos, e.MaximoGrupos,
            s.Grupos.Where(e.Respondido).Select(g => g.Id).ToList(), e.Inconsistentes().ToList(), a, b,
            e.Resultado() is { } r ? AResultado(r) : null, c.Mensaje));
    }

    private static string Etiqueta(RespuestaGrupo? r) =>
        r is not null && EvaluacionConsistenciaOperativa.Opciones.TryGetValue(r.Eleccion, out var t) ? t : "Pendiente";

    private async Task<JsonObject> InformeAsync(EvaluacionConsistenciaOperativa e, CancellationToken ct)
    {
        var r = e.Resultado()!;
        var fuente = (await D.Recursos.ObtenerAsync<JsonObject>(Id, Archivo, ct))?.Datos;
        var inc = e.Inconsistentes();
        var grupos = new JsonArray();
        foreach (var g in e.Estado.Grupos)
        {
            var resp = e.Estado.Respuestas.GetValueOrDefault(g.Id);
            grupos.Add(new JsonObject
            {
                ["id"] = g.Id, ["name"] = g.Nombre, ["answer"] = resp?.Eleccion, ["answer_label"] = Etiqueta(resp),
                ["affected_tasks"] = new JsonArray((resp?.Afectadas ?? []).Select(x => (JsonNode)x).ToArray()), ["note"] = resp?.Nota ?? "",
                ["tasks"] = new JsonArray(e.Miembros(g.Id).Select(t => (JsonNode)new JsonObject
                {
                    ["id"] = t.Id, ["task"] = t.Tarea, ["source_url"] = t.UrlFuente, ["in_A"] = inc.Contains(t.Id), ["in_B"] = true
                }).ToArray())
            });
        }
        return new JsonObject
        {
            ["metric"] = Id, ["title"] = Titulo, ["system"] = e.Estado.Sistema, ["exported_at"] = Exportacion.FechaIso(D.Reloj.Ahora),
            ["scope"] = "Seis tareas de Flota agrupadas por el evaluador", ["formula"] = "X = 1 - A / B",
            ["A"] = r.A, ["B"] = r.B, ["X"] = JsonNodos.Real(r.X), ["pending_groups"] = e.GruposPendientes,
            ["source"] = JsonNodos.Cadena(fuente, "evidence_scope"), ["groups"] = grupos
        };
    }

    private static IEnumerable<IEnumerable<object?>> FilasCsv(EvaluacionConsistenciaOperativa e)
    {
        var r = e.Resultado()!;
        var inc = e.Inconsistentes();
        yield return ["Métrica", "Sistema", "A", "B", "X"];
        yield return [Id, e.Estado.Sistema, r.A, r.B, JsonNodos.Real(r.X)];
        yield return [];
        yield return ["Grupo", "Tarea", "Respuesta del grupo", "Inconsistente", "Observación"];
        foreach (var g in e.Estado.Grupos)
        {
            var resp = e.Estado.Respuestas.GetValueOrDefault(g.Id);
            foreach (var t in e.Miembros(g.Id))
                yield return [g.Nombre, t.Tarea, Etiqueta(resp), inc.Contains(t.Id) ? "Sí" : "No", resp?.Nota ?? ""];
        }
    }

    public async Task<ArchivoDescargable> ExportarAsync(Guid ejecucionId, string formato, CancellationToken ct)
    {
        if (formato is not ("json" or "csv")) throw new RecursoNoEncontrado("El formato de exportación no existe.");
        var c = await CargarParaLecturaAsync(ejecucionId, ct);
        if (!c.Evaluacion.Completa) throw new ErrorDominio(MensajeFichaIncompleta);
        return formato == "csv"
            ? Exportacion.Csv("KEM_UOp-1-G_Flota.csv", FilasCsv(c.Evaluacion))
            : JsonNodos.Json("KEM_UOp-1-G_Flota.json", await InformeAsync(c.Evaluacion, ct));
    }

    protected override Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionConsistenciaOperativa> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var r = AResultado(e.Resultado()!);
        var inc = e.Inconsistentes();
        var sb = new StringBuilder();
        sb.Append($"<main><header><span class=\"eyebrow\">KEM · Ficha de evaluación · {Id}</span><h1>{Titulo}</h1>")
          .Append($"<p class=\"muted\">{E(e.Estado.Sistema)} · {E(c.Ejecucion.Contexto.ProductoSoftware)} · {E(FechaHoraLima(D.Reloj.Ahora))} (Lima)</p></header>")
          .Append("<button onclick=\"window.print()\">Imprimir / guardar PDF</button><div class=\"cards\">")
          .Append($"<div class=\"card\"><span class=\"muted\">A · Tareas inconsistentes</span><strong>{r.A}</strong></div>")
          .Append($"<div class=\"card\"><span class=\"muted\">B · Tareas comparadas</span><strong>{r.B}</strong></div>")
          .Append($"<div class=\"card primary\"><span>X · Consistencia</span><strong>{E(r.Valor)}</strong><span>{E(r.Detalle)}</span></div></div>")
          .Append($"<p class=\"formula\">{E(r.B == 0 ? "Si B = 0, el resultado no es calculable." : $"X = 1 − A / B = 1 − {r.A} / {r.B} = {r.Valor}")}</p>")
          .Append($"<p>{r.B - r.A} de {r.B} tareas mantienen la consistencia según tu revisión. Cada tarea inconsistente cuenta una sola vez en A.</p>")
          .Append("<h2>Grupos y clasificación</h2><table><thead><tr><th>Grupo</th><th>Tarea</th><th>Respuesta del grupo</th><th>Clasificación</th><th>Observación</th></tr></thead><tbody>");
        foreach (var g in e.Estado.Grupos)
        {
            var resp = e.Estado.Respuestas.GetValueOrDefault(g.Id);
            foreach (var t in e.Miembros(g.Id))
                sb.Append($"<tr><td>{E(g.Nombre)}</td><td>{E(t.Id)} · {E(t.Tarea)}</td><td>{E(Etiqueta(resp))}</td>")
                  .Append($"<td>{(inc.Contains(t.Id) ? "Inconsistente" : "Consistente")}</td><td>{E(resp?.Nota is { Length: > 0 } n ? n : "—")}</td></tr>");
        }
        sb.Append("</tbody></table><p class=\"muted\">Evidencia: documentación y capturas del manual; no ejecución actual del sistema.</p></main>");
        return Task.FromResult(Documento("KEM_UOp-1-G_Ficha.html", $"KEM · {Id}", sb.ToString()));
    }
}

/// <summary>
/// UIn-1-S · Estética de la interfaz (prototipo Aesthetics/A1_Estetica_CALISTA_Flota). Capturas y puntajes CALISTA
/// precalculados en <c>datos-demostracion/UIn-1-S/</c>; «Consultar resultados CALISTA» no ejecuta el modelo.
/// </summary>
public sealed class ProcedimientoEsteticaInterfaz(DependenciasProcedimiento d)
    : ProcedimientoMetrica<EvaluacionEsteticaInterfaz, EstadoEsteticaInterfaz, EvaluacionEsteticaInterfazDto>(d),
      IProcedimientoConAcciones<EvaluacionEsteticaInterfazDto, AccionEsteticaInterfaz>, IProcedimientoExportable
{
    public const string Id = EvaluacionEsteticaInterfaz.Id;
    public const string Titulo = "Estética de la interfaz";
    public const string EstadoUmbral = "Valor de referencia del prototipo independiente; no normativo";
    private const string Archivo = "alcance.json";
    private static readonly CultureInfo Peru = CultureInfo.GetCultureInfo("es-PE");

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;

    public static string Puntaje(double x) => x.ToString("#,##0.00", Peru);

    private async Task<RecursoDemostracion<JsonObject>?> LeerAsync(CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<JsonObject>(Id, Archivo, ct);
        if (r is not null && JsonNodos.Cadena(r.Datos, "metrica") != Id)
            throw new ErrorDominio($"El alcance '{r.Fuente}' no corresponde a la métrica {Id}.");
        return r;
    }

    protected override async Task<EvaluacionEsteticaInterfaz> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        var r = await LeerAsync(ct);
        if (r is null) return EvaluacionEsteticaInterfaz.Crear(ejecucionId, "", null, [], "B", new Dictionary<string, double> { ["B"] = 5 });
        var p = r.Datos;
        var pantallas = JsonNodos.Lista(p, "items").Select(i => new PantallaCalista(JsonNodos.Cadena(i, "id"), JsonNodos.Cadena(i, "title"),
            JsonNodos.Cadena(i, "file"), JsonNodos.Real(i, "score"), JsonNodos.Cadena(i, "sha256"), JsonNodos.Entero(i, "width"),
            JsonNodos.Entero(i, "height"))).ToList();
        var umbrales = (p["umbrales"] as JsonObject ?? []).ToDictionary(kv => kv.Key, kv => kv.Value!.GetValue<double>());
        var rigor = JsonNodos.Cadena(p, "rigor") is { Length: > 0 } x ? x : "B";
        return EvaluacionEsteticaInterfaz.Crear(ejecucionId, JsonNodos.Cadena(p, "sistema"),
            new OrigenAlcance(JsonNodos.Cadena(p, "etiqueta"), r.Fuente, r.Huella, JsonNodos.Logico(p, "ilustrativo") || JsonNodos.Logico(p, "sintetico")),
            pantallas, rigor, umbrales);
    }

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) => (await LeerAsync(ct))?.Huella;
    protected override EvaluacionEsteticaInterfaz Rehidratar(EstadoEsteticaInterfaz estado) => EvaluacionEsteticaInterfaz.Rehidratar(estado);
    protected override EstadoEsteticaInterfaz Instantanea(EvaluacionEsteticaInterfaz e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionEsteticaInterfaz e) => e.Estado.Origen;
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionEsteticaInterfaz e) => [];

    public Task<EvaluacionEsteticaInterfazDto> EjecutarAsync(Guid ejecucionId, AccionEsteticaInterfaz accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (accion is EiReiniciar) return ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case EiIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case EiSeleccionar a: e.Seleccionar(a.PantallaId, a.Incluir); break;
                case EiSeleccionarTodas: e.SeleccionarTodas(); break;
                case EiQuitarSeleccion: e.QuitarSeleccion(); break;
                case EiConfirmar: e.Confirmar(); break;
                case EiConsultar: e.Consultar(); break;
                case EiNavegar a: e.Navegar(a.Paso, a.Actual); break;
                default: throw new ErrorDominio("Acción no válida.");
            }
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });
    }

    protected override Task<EvaluacionEsteticaInterfazDto> ADtoAsync(ContextoProcedimiento<EvaluacionEsteticaInterfaz> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var (a, b) = e.Conteos();
        if (s.Pantallas.Count == 0) c.Mensaje ??= "El alcance está vacío: revisa datos-demostracion/UIn-1-S/.";
        return Task.FromResult(new EvaluacionEsteticaInterfazDto(encabezado, s.Sistema, s.Pantallas, s.Rigor, e.Umbral, EstadoUmbral,
            s.Seleccion, s.Confirmada, s.Consultada, s.Actual, s.Paso, s.IndicacionesVistas, Enumerable.Range(0, 4).Select(e.Permitido).ToList(),
            e.Seleccionadas().Where(e.Cumple).Select(p => p.Id).ToList(), a, b,
            e.Resultado() is { } r ? ProcedimientoRevisionPriorizada.AResultado(r) : null, c.Mensaje));
    }

    private async Task<JsonObject> InformeAsync(EvaluacionEsteticaInterfaz e, CancellationToken ct)
    {
        var r = e.Resultado()!;
        var fuente = (await LeerAsync(ct))?.Datos;
        var items = new JsonArray();
        foreach (var p in e.Seleccionadas())
            items.Add(new JsonObject
            {
                ["id"] = p.Id, ["title"] = p.Titulo, ["file"] = p.Archivo, ["score"] = p.Puntaje, ["sha256"] = p.Sha256,
                ["width"] = p.Ancho, ["height"] = p.Alto, ["complies"] = e.Cumple(p), ["in_A"] = e.Cumple(p), ["in_B"] = true
            });
        return new JsonObject
        {
            ["metric"] = Titulo, ["system"] = e.Estado.Sistema, ["exported_at"] = Exportacion.FechaIso(D.Reloj.Ahora),
            ["scope"] = "Pantallas seleccionadas", ["rigor"] = e.Estado.Rigor, ["threshold"] = e.Umbral,
            ["criterion_source"] = "standalone_default", ["threshold_status"] = EstadoUmbral,
            ["comparison"] = "score >= threshold; se usa el valor sin redondear",
            ["A"] = r.A, ["B"] = r.B, ["X"] = JsonNodos.Real(r.X), ["selected"] = e.Seleccionadas().Count, ["valid"] = r.B, ["pending"] = 0,
            ["source"] = fuente?["procedencia"]?.DeepClone(), ["items"] = items
        };
    }

    private static IEnumerable<IEnumerable<object?>> FilasCsv(EvaluacionEsteticaInterfaz e)
    {
        var r = e.Resultado()!;
        yield return ["Sistema", "Rigor", "Umbral", "A", "B", "X"];
        yield return [e.Estado.Sistema, e.Estado.Rigor, e.Umbral, r.A, r.B, JsonNodos.Real(r.X)];
        yield return [];
        yield return ["ID", "Pantalla", "Puntaje original", "Puntaje mostrado", "Cumple", "SHA256"];
        foreach (var p in e.Seleccionadas())
            yield return [p.Id, p.Titulo, p.Puntaje, p.Puntaje.ToString("F2", CultureInfo.InvariantCulture), e.Cumple(p) ? "Sí" : "No", p.Sha256];
    }

    public async Task<ArchivoDescargable> ExportarAsync(Guid ejecucionId, string formato, CancellationToken ct)
    {
        if (formato is not ("json" or "csv")) throw new RecursoNoEncontrado("El formato de exportación no existe.");
        var c = await CargarParaLecturaAsync(ejecucionId, ct);
        if (!c.Evaluacion.Completa) throw new ErrorDominio(MensajeFichaIncompleta);
        return formato == "csv"
            ? Exportacion.Csv("KEM_Estetica_Flota.csv", FilasCsv(c.Evaluacion))
            : JsonNodos.Json("KEM_Estetica_Flota.json", await InformeAsync(c.Evaluacion, ct));
    }

    protected override async Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionEsteticaInterfaz> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var r = ProcedimientoRevisionPriorizada.AResultado(e.Resultado()!);
        var sb = new StringBuilder();
        sb.Append($"<main><header><span class=\"eyebrow\">KEM · Ficha de evaluación · {Id}</span><h1>{Titulo}</h1>")
          .Append($"<p class=\"muted\">{E(e.Estado.Sistema)} · {E(c.Ejecucion.Contexto.ProductoSoftware)} · {E(FechaHoraLima(D.Reloj.Ahora))} (Lima)</p></header>")
          .Append("<button onclick=\"window.print()\">Imprimir / guardar PDF</button>")
          .Append($"<p><b>Rigor {E(e.Estado.Rigor)} · ≥ {Puntaje(e.Umbral)}</b> · {E(EstadoUmbral)}</p><div class=\"cards\">")
          .Append($"<div class=\"card\"><span class=\"muted\">A · Cumplen el criterio</span><strong>{r.A}</strong></div>")
          .Append($"<div class=\"card\"><span class=\"muted\">B · Pantallas evaluadas</span><strong>{r.B}</strong></div>")
          .Append($"<div class=\"card primary\"><span>X · Proporción</span><strong>{E(r.Valor)}</strong><span>{E(r.Detalle)}</span></div></div>")
          .Append($"<p class=\"formula\">X = A / B = {r.A} / {r.B} = {E(r.Valor)}</p>")
          .Append($"<p>{r.A} de {r.B} pantallas alcanzan el puntaje mínimo de {Puntaje(e.Umbral)}.</p>")
          .Append("<h2>Pantallas</h2><table><thead><tr><th>Pantalla</th><th>Captura</th><th>Puntaje / 7</th><th>Clasificación</th></tr></thead><tbody>");
        foreach (var p in e.Seleccionadas())
        {
            var img = await DataUriAsync(c.Ejecucion.Id, ImagenRef.DeDemostracion(p.Archivo), ct);
            sb.Append($"<tr><td>{E(p.Id)} · {E(p.Titulo)}</td><td>{(img is null ? "—" : $"<img class=\"evidencia\" src=\"{img}\" alt=\"{E(p.Titulo)}\">")}</td>")
              .Append($"<td>{Puntaje(p.Puntaje)}</td><td>{(e.Cumple(p) ? "Cumple" : "No cumple")}</td></tr>");
        }
        sb.Append("</tbody></table><p class=\"muted\">El resultado corresponde a las pantallas seleccionadas. Puntajes CALISTA precalculados (inferencia local registrada en la procedencia del prototipo).</p></main>");
        return Documento("KEM_UIn-1-S_Ficha.html", $"KEM · {Id}", sb.ToString());
    }
}
