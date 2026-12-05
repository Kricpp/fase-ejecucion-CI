using System.Text.Json;
using System.Text.Json.Nodes;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Errores;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Puertos;
using KEM.Dominio.Metricas.RevisionPriorizada;

namespace KEM.Aplicacion.Metricas.RevisionPriorizada;

// Preguntas, opciones, reglas de cálculo y columnas de exportación: literales de cada prototipo.

/// <summary>UAp-2-S · Cobertura de demostraciones (prototipo UAp-2-S_Demonstration_Coverage_SIGES).</summary>
public sealed class ProcedimientoDemostraciones(DependenciasProcedimiento d, IFuenteDatosDemostracion datos)
    : ProcedimientoRevisionPriorizada(d, Definicion)
{
    public const string Id = "UAp-2-S";

    public static readonly ReglasRevision Definicion = new(Id,
    [
        new("demo", "¿Esta tarea tiene una demostración?",
        [
            new("covered", "Sí, tiene demostración.", CuentaA: true),
            new("missing", "No tiene, pero debería tenerla."),
            new("not_needed", "No necesita demostración.", ExcluyeB: true),
        ]),
    ], Cargas: 1, ExigePriorizar: true, ConfirmaAlComenzar: false, AnotacionSoloFavorable: false, AdmiteEvidencia: false);

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1", PermiteNoAplicable: true,
        JustificacionNoAplica: "Ninguna tarea del conjunto fue marcada como necesaria para una demostración (B = 0, regla del prototipo UAp-2-S).");

    protected override string ListaCatalogo => "tasks";
    protected override int TamanoPagina => 100;
    protected override string NombreArchivo => "KEM_UAp-2-S";
    protected override string Titulo => "Cobertura de demostraciones";
    protected override string[] CamposBusqueda => ["id", "task_id", "task", "module"];

    protected override bool EnCategoria(JsonElement elemento, string categoria, IReadOnlySet<string> prioritarios) =>
        categoria != "PRIORITY" || prioritarios.Contains(elemento.GetProperty("id").GetString()!);

    protected override async Task<ArchivoDescargable> SrsAsync(CancellationToken ct)
    {
        var srs = await datos.ObtenerSrsReferenciaAsync(Id, ct) ?? throw new RecursoNoEncontrado("No se encontró el SRS de referencia configurado.");
        return new ArchivoDescargable(srs.Nombre, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", srs.Contenido);
    }

    protected override async Task<JsonObject> InformeAsync(ContextoProcedimiento<EvaluacionRevisionPriorizada> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var r = e.Resultado()!;
        var origen = (await D.Recursos.ObtenerAsync<JsonObject>(Id, "catalogo.json", ct))?.Datos;
        var total = e.Seleccionados().Count();
        var items = new JsonArray();
        foreach (var i in e.Seleccionados())
        {
            var choice = e.RespuestaDe(i.Id).Valor("demo");
            items.Add(new JsonObject
            {
                ["id"] = i.Id, ["task_id"] = i.Texto("task_id"), ["task"] = i.Texto("task"), ["module"] = i.Texto("module"),
                ["manual_url"] = i.Texto("manual_url"), ["manual_index_url"] = i.Texto("manual_index_url"),
                ["response"] = TextoRespuesta(e, i, "demo"), ["choice"] = choice, ["note"] = e.RespuestaDe(i.Id).Observacion,
                ["benefits_from_demonstration"] = choice != "not_needed",
                ["has_demonstration"] = choice == "covered" ? true : choice == "missing" ? false : null,
                ["in_A"] = e.Cumple(i), ["in_B"] = !e.Excluido(i)
            });
        }
        return new JsonObject
        {
            ["metric"] = Id, ["title"] = Titulo, ["product"] = (string?)origen?["product"],
            ["source_document"] = (string?)origen?["source_document"], ["source_document_id"] = (string?)origen?["document_id"],
            ["source_version"] = (string?)origen?["document_version"], ["exported_at"] = Exportacion.FechaIso(D.Reloj.Ahora),
            ["scope"] = "Conjunto de tareas priorizadas del SRS de referencia",
            ["A"] = r.A, ["B"] = r.B, ["X"] = r.X is { } x ? (double)x : null, ["selected"] = total, ["completed"] = total,
            ["pending"] = 0, ["excluded"] = total - r.B, ["items"] = items
        };
    }

    protected override IEnumerable<IEnumerable<object?>> FilasCsv(EvaluacionRevisionPriorizada e)
    {
        var r = e.Resultado()!;
        var total = e.Seleccionados().Count();
        yield return ["Métrica", "Producto", "A", "B", "X", "Seleccionadas", "Excluidas"];
        yield return [Id, "SIGES Gestión Comercial", r.A, r.B, Numero(r.X), total, total - r.B];
        yield return [];
        yield return ["ID", "Tarea", "Módulo", "Respuesta", "En A", "En B", "Observación", "Manual"];
        foreach (var i in e.Seleccionados())
            yield return [i.Id, i.Texto("task"), i.Texto("module"), TextoRespuesta(e, i, "demo"), e.Cumple(i) ? 1 : 0, e.Excluido(i) ? 0 : 1,
                e.RespuestaDe(i.Id).Observacion, i.Texto("manual_url") is { Length: > 0 } m ? m : i.Texto("manual_index_url")];
    }

    protected override IReadOnlyList<string> Columnas => ["Tarea", "Respuesta", "A", "B", "Observación"];

    protected override IReadOnlyList<string> Celdas(EvaluacionRevisionPriorizada e, ItemRevision i) =>
        [$"{i.Id} · {i.Texto("task")}", TextoRespuesta(e, i, "demo"), e.Cumple(i) ? "1" : "0", e.Excluido(i) ? "0" : "1",
         e.RespuestaDe(i.Id).Observacion is { Length: > 0 } o ? o : "—"];
}

/// <summary>UAp-3-S · Claridad de los puntos de entrada (prototipo UAp-3-S_Entry_Point_SIGES).</summary>
public sealed class ProcedimientoPuntosEntrada(DependenciasProcedimiento d) : ProcedimientoRevisionPriorizada(d, Definicion)
{
    public const string Id = "UAp-3-S";
    public const string PreguntaTexto = "¿Esta página explica para qué sirve el sitio o sistema?";

    public static readonly ReglasRevision Definicion = new(Id,
        [new("purpose", PreguntaTexto, [new("yes", "Sí", CuentaA: true), new("no", "No")])],
        Cargas: 0, ExigePriorizar: false, ConfirmaAlComenzar: true, AnotacionSoloFavorable: true, AdmiteEvidencia: true,
        MensajeSinSeleccion: "Selecciona al menos una página.");

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    protected override string NombreArchivo => "KEM_UAp-3-S";
    protected override string Titulo => "Claridad de los puntos de entrada";

    private static string Si(EvaluacionRevisionPriorizada e, ItemRevision i) => e.RespuestaDe(i.Id).Valor("purpose") == "yes" ? "Sí" : "No";

    protected override async Task<JsonObject> InformeAsync(ContextoProcedimiento<EvaluacionRevisionPriorizada> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var r = e.Resultado()!;
        var items = new JsonArray();
        foreach (var i in e.Seleccionados())
        {
            var resp = e.RespuestaDe(i.Id);
            var o = Original(i);
            o["response"] = resp.Valor("purpose");
            o["in_A"] = e.Cumple(i);
            o["in_B"] = true;
            o["screenshot"] = resp.Evidencia is { } ev
                ? await DataUriAsync(c.Ejecucion.Id, KEM.Dominio.Metricas.Comun.ImagenRef.DeEvidencia(ev.Id), ct) : null;
            o["observation"] = resp.Observacion;
            items.Add(o);
        }
        return new JsonObject
        {
            ["metric"] = Id, ["title"] = Titulo, ["system"] = e.Estado.Sistema, ["exported_at"] = Exportacion.FechaIso(D.Reloj.Ahora),
            ["scope"] = "Páginas seleccionadas por el evaluador", ["question"] = PreguntaTexto,
            ["A"] = r.A, ["B"] = r.B, ["X"] = (double)r.X!.Value, ["answered"] = r.B, ["pending"] = 0, ["items"] = items
        };
    }

    protected override IEnumerable<IEnumerable<object?>> FilasCsv(EvaluacionRevisionPriorizada e)
    {
        var r = e.Resultado()!;
        yield return ["Métrica", "Sistema", "A", "B", "X"];
        yield return [Id, e.Estado.Sistema, r.A, r.B, Numero(r.X)];
        yield return [];
        yield return ["ID", "Página", "URL", "Respuesta", "Captura adjunta", "Observación"];
        foreach (var i in e.Seleccionados())
            yield return [i.Id, i.Texto("title"), i.Texto("url"), Si(e, i), e.RespuestaDe(i.Id).Evidencia is null ? "No" : "Sí", e.RespuestaDe(i.Id).Observacion];
    }

    protected override IReadOnlyList<string> Columnas => ["Página", "URL", "Respuesta", "Observación"];

    protected override IReadOnlyList<string> Celdas(EvaluacionRevisionPriorizada e, ItemRevision i) =>
        [i.Texto("title"), i.Texto("url"), Si(e, i) == "Sí" ? "Sí · cuenta en A" : "No", e.RespuestaDe(i.Id).Observacion is { Length: > 0 } o ? o : "—"];
}

/// <summary>Base de los dos prototipos de mensajes (ULe-3-S y UOp-2-G).</summary>
public abstract class ProcedimientoMensajes(DependenciasProcedimiento d, ReglasRevision reglas) : ProcedimientoRevisionPriorizada(d, reglas)
{
    protected abstract string Modo { get; }
    protected abstract string Ambito { get; }
    protected abstract string Inventario(int b);

    protected abstract JsonObject Respuesta(EvaluacionRevisionPriorizada e, ItemRevision i);

    protected override Task<JsonObject> InformeAsync(ContextoProcedimiento<EvaluacionRevisionPriorizada> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var r = e.Resultado()!;
        var items = new JsonArray();
        foreach (var i in e.Seleccionados())
        {
            var o = Original(i);
            o["answer"] = Respuesta(e, i);
            o["inA"] = e.Cumple(i);
            o["inB"] = true;
            items.Add(o);
        }
        return Task.FromResult(new JsonObject
        {
            ["metric"] = MetricaId, ["title"] = Titulo, ["mode"] = Modo, ["exportedAt"] = Exportacion.FechaIso(D.Reloj.Ahora),
            ["project"] = e.Estado.Sistema, ["evaluator"] = c.Ejecucion.Contexto.Evaluador ?? "", ["scope"] = Ambito,
            ["srsReference"] = "", ["srsFileName"] = "", ["inventory"] = Inventario(r.B),
            ["counting"] = "Textos extraídos agrupados exactamente; títulos y plantillas requieren verificación contextual.",
            ["A"] = r.A, ["B"] = r.B, ["X"] = (double)r.X!.Value, ["completed"] = r.B, ["pending"] = 0, ["items"] = items
        });
    }
}

/// <summary>ULe-3-S · Comprensibilidad de los mensajes de error (prototipo ULe-3-S_Error_Messages_Understandability).</summary>
public sealed class ProcedimientoComprensionErrores(DependenciasProcedimiento d) : ProcedimientoMensajes(d, Definicion)
{
    public const string Id = "ULe-3-S";

    public static readonly ReglasRevision Definicion = new(Id,
    [
        new("cause", "1. ¿El mensaje explica por qué ocurrió el error?", [new("yes", "Sí", CuentaA: true), new("no", "No")]),
        new("solution", "2. ¿El mensaje orienta sobre cómo resolver el error?",
            [new("yes", "Sí", CuentaA: true), new("no", "No"), new("na", "No es posible", CuentaA: true, RequiereJustificacion: true)]),
    ], Cargas: 2, ExigePriorizar: true, ConfirmaAlComenzar: false, AnotacionSoloFavorable: false, AdmiteEvidencia: false,
        MensajeSinSeleccion: "Selecciona al menos un mensaje.");

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    protected override string NombreArchivo => "KEM_ULe-3-S";
    protected override string Titulo => "Comprensibilidad de los mensajes de error";
    protected override string Modo => "Evaluación de mensajes priorizados";
    protected override string Ambito => "Backend aportado";
    protected override string Inventario(int b) => $"Selección priorizada de {b} errores del backend de SIGES Gestión Comercial.";

    protected override JsonObject Respuesta(EvaluacionRevisionPriorizada e, ItemRevision i)
    {
        var r = e.RespuestaDe(i.Id);
        return new JsonObject { ["cause"] = r.Valor("cause"), ["solution"] = r.Valor("solution"), ["naReason"] = r.Justificacion, ["observation"] = r.Observacion };
    }

    private static string Solucion(RespuestaItem r) => r.Valor("solution") switch { "yes" => "Sí", "no" => "No", _ => "No es posible" };

    protected override IEnumerable<IEnumerable<object?>> FilasCsv(EvaluacionRevisionPriorizada e)
    {
        var x = e.Resultado()!;
        yield return ["Métrica", "Modo", "Producto", "Alcance", "A", "B", "X"];
        yield return [Id, Modo, e.Estado.Sistema, Ambito, x.A, x.B, Numero(x.X)];
        yield return [];
        yield return ["ID", "Mensaje", "Módulo", "Explica causa", "Orienta solución", "Justificación de no posible", "Observación", "En A", "En B", "Archivo", "Línea"];
        foreach (var i in e.Seleccionados())
        {
            var r = e.RespuestaDe(i.Id);
            yield return [i.Id, i.Texto("text"), i.Texto("module"), r.Valor("cause") == "yes" ? "Sí" : "No", Solucion(r),
                r.Valor("solution") == "na" ? r.Justificacion : "", r.Observacion, e.Cumple(i) ? 1 : 0, 1, i.Texto("file"), i.Texto("line")];
        }
    }

    protected override IReadOnlyList<string> Columnas => ["ID y mensaje", "Causa", "Solución", "Cuenta en A", "Observación / justificación"];

    protected override IReadOnlyList<string> Celdas(EvaluacionRevisionPriorizada e, ItemRevision i)
    {
        var r = e.RespuestaDe(i.Id);
        var nota = string.Join(" · ", new[] { r.Valor("solution") == "na" ? r.Justificacion : "", r.Observacion }.Where(s => s.Length > 0));
        return [$"{i.Id} · {i.Texto("text")}", r.Valor("cause") == "yes" ? "Sí" : "No",
            r.Valor("solution") == "na" ? "No es posible (justificado)" : Solucion(r), e.Cumple(i) ? "Sí" : "No", nota.Length > 0 ? nota : "—"];
    }
}

/// <summary>UOp-2-G · Claridad de los mensajes (prototipo M2_Message_Clarity).</summary>
public sealed class ProcedimientoClaridadMensajes(DependenciasProcedimiento d) : ProcedimientoMensajes(d, Definicion)
{
    public const string Id = "UOp-2-G";

    public static readonly ReglasRevision Definicion = new(Id,
    [
        new("outcome", "¿El mensaje te permite entender correctamente qué ocurrió?", [new("yes", "Sí", CuentaA: true), new("no", "No")]),
        new("instruction", "¿El mensaje te permite entender qué debes hacer o decidir?", [new("yes", "Sí", CuentaA: true), new("no", "No")]),
    ], Cargas: 2, ExigePriorizar: true, ConfirmaAlComenzar: false, AnotacionSoloFavorable: false, AdmiteEvidencia: false,
        MensajeSinSeleccion: "Selecciona al menos un mensaje.");

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    protected override string NombreArchivo => "KEM_UOp-2-G";
    protected override string Titulo => "Claridad de los mensajes";
    protected override string Modo => "Evaluación de claridad de mensajes priorizados";
    protected override string Ambito => "Mensajes del sistema";
    protected override string Inventario(int b) => $"Selección priorizada de {b} mensajes de distintas funciones.";

    private static IReadOnlyList<string> Funciones(JsonElement e) =>
        e.TryGetProperty("functions", out var f) && f.ValueKind == JsonValueKind.Array ? f.EnumerateArray().Select(x => x.GetString()!).ToList() : [];

    protected override IReadOnlyList<string> PreguntasDe(JsonElement elemento) => Funciones(elemento);

    protected override bool EnCategoria(JsonElement elemento, string categoria, IReadOnlySet<string> prioritarios) => categoria switch
    {
        "RECOVERED" => elemento.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String,
        "INSTRUCTION" => Funciones(elemento).Contains("instruction"),
        _ => base.EnCategoria(elemento, categoria, prioritarios)
    };

    protected override JsonObject Respuesta(EvaluacionRevisionPriorizada e, ItemRevision i)
    {
        var r = e.RespuestaDe(i.Id);
        var o = new JsonObject { ["observation"] = r.Observacion };
        foreach (var f in i.Preguntas) o[f] = r.Valor(f);
        return o;
    }

    protected override IEnumerable<IEnumerable<object?>> FilasCsv(EvaluacionRevisionPriorizada e)
    {
        var x = e.Resultado()!;
        yield return ["Métrica", "Producto", "A", "B", "X"];
        yield return [Id, e.Estado.Sistema, x.A, x.B, Numero(x.X)];
        yield return [];
        yield return ["ID", "Título", "Mensaje", "Situación de referencia", "Funciones", "Comunica resultado", "Comunica instrucciones", "Observación", "En A", "En B", "Archivo", "Línea"];
        foreach (var i in e.Seleccionados())
            yield return [i.Id, i.Texto("title"), i.Texto("text"), i.Texto("scenario"), string.Join(" / ", i.Preguntas),
                TextoRespuesta(e, i, "outcome"), TextoRespuesta(e, i, "instruction"), e.RespuestaDe(i.Id).Observacion,
                e.Cumple(i) ? 1 : 0, 1, i.Texto("file"), i.Texto("line")];
    }

    protected override IReadOnlyList<string> Columnas => ["ID y mensaje", "Resultado", "Instrucciones", "Cuenta en A", "Observación"];

    protected override IReadOnlyList<string> Celdas(EvaluacionRevisionPriorizada e, ItemRevision i) =>
        [$"{i.Id} · {i.Texto("text")}", TextoRespuesta(e, i, "outcome"), TextoRespuesta(e, i, "instruction"), e.Cumple(i) ? "Sí" : "No",
         e.RespuestaDe(i.Id).Observacion is { Length: > 0 } o ? o : "—"];
}
