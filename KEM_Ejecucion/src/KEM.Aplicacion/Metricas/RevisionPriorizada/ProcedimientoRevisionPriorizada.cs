using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Errores;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Puertos;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.RevisionPriorizada;
using static KEM.Aplicacion.Metricas.Procedimientos.FichaHtml;

namespace KEM.Aplicacion.Metricas.RevisionPriorizada;

/// <summary>
/// Casos de uso comunes de UAp-2-S, UAp-3-S, ULe-3-S y UOp-2-G (incremento 7). Alcance y catálogo se leen de
/// <c>datos-demostracion/{MetricaId}/</c> (extraídos del prototipo sin modificar su contenido). La extracción y la
/// clasificación de los prototipos son precalculadas: aquí solo se consultan.
/// </summary>
public abstract class ProcedimientoRevisionPriorizada(DependenciasProcedimiento d, ReglasRevision reglas)
    : ProcedimientoMetrica<EvaluacionRevisionPriorizada, EstadoRevisionPriorizada, EvaluacionRevisionDto>(d),
      IProcedimientoConAcciones<EvaluacionRevisionDto, AccionRevision>, IProcedimientoExportable, IProcedimientoConCatalogo
{
    private const string ArchivoAlcance = "alcance.json", ArchivoCatalogo = "catalogo.json";

    protected ReglasRevision Reglas { get; } = reglas;
    public override string MetricaId => Reglas.MetricaId;
    protected override int VersionEsquema => 1;

    /// <summary>Propiedad del catálogo que contiene los elementos.</summary>
    protected virtual string ListaCatalogo => "items";
    protected virtual int TamanoPagina => 15;
    protected abstract string NombreArchivo { get; }
    protected abstract string Titulo { get; }

    private sealed record Alcance(string? Metrica, string? Etiqueta, bool Ilustrativo, bool Sintetico, string? Sistema, List<string>? Prioridades);

    private async Task<(RecursoDemostracion<Alcance> Alcance, string Huella, List<JsonElement> Catalogo)?> LeerAsync(CancellationToken ct)
    {
        var a = await D.Recursos.ObtenerAsync<Alcance>(MetricaId, ArchivoAlcance, ct);
        if (a is null) return null;
        if (!string.Equals(a.Datos.Metrica, MetricaId, StringComparison.Ordinal))
            throw new ErrorDominio($"El alcance '{a.Fuente}' no corresponde a la métrica {MetricaId}.");
        var c = await D.Recursos.ObtenerAsync<JsonObject>(MetricaId, ArchivoCatalogo, ct)
                ?? throw new ErrorDominio($"Falta el catálogo configurado (datos-demostracion/{MetricaId}/{ArchivoCatalogo}).");
        if (c.Datos[ListaCatalogo] is not JsonArray lista)
            throw new ErrorDominio($"El catálogo '{c.Fuente}' no contiene la lista «{ListaCatalogo}».");
        var elementos = lista.Select(n => JsonSerializer.SerializeToElement(n)).ToList();
        return (a, a.Huella + c.Huella, elementos);
    }

    /// <summary>Preguntas que aplican al elemento (UOp-2-G: según sus funciones de comunicación).</summary>
    protected virtual IReadOnlyList<string> PreguntasDe(JsonElement elemento) => Reglas.Preguntas.Select(p => p.Id).ToList();

    private static string Cadena(JsonElement e, string campo) =>
        e.TryGetProperty(campo, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    protected override async Task<EvaluacionRevisionPriorizada> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        if (await LeerAsync(ct) is not { } r) return EvaluacionRevisionPriorizada.Crear(Reglas, ejecucionId, "", null, []);
        var porId = r.Catalogo.ToDictionary(e => Cadena(e, "id"), StringComparer.Ordinal);
        var items = (r.Alcance.Datos.Prioridades ?? []).Select(id => porId.TryGetValue(id, out var e)
            ? new ItemRevision(id, PreguntasDe(e), e)
            : throw new ErrorDominio($"El elemento priorizado '{id}' no está en el catálogo.")).ToList();
        var a = r.Alcance.Datos;
        return EvaluacionRevisionPriorizada.Crear(Reglas, ejecucionId, a.Sistema ?? "",
            new OrigenAlcance(a.Etiqueta ?? "Alcance de demostración", r.Alcance.Fuente, r.Huella, a.Ilustrativo || a.Sintetico), items);
    }

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) => (await LeerAsync(ct))?.Huella;
    protected override EvaluacionRevisionPriorizada Rehidratar(EstadoRevisionPriorizada estado) => EvaluacionRevisionPriorizada.Rehidratar(Reglas, estado);
    protected override EstadoRevisionPriorizada Instantanea(EvaluacionRevisionPriorizada e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionRevisionPriorizada e) => e.Estado.Origen;
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionRevisionPriorizada e) => e.Evidencias();

    // ───────────── Acciones ─────────────

    public Task<EvaluacionRevisionDto> EjecutarAsync(Guid ejecucionId, AccionRevision accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        // «Nueva evaluación» del prototipo: estado inicial (las indicaciones vuelven a mostrarse).
        if (accion is RvReiniciar or RvCargarAlcance) return ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, async c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case RvIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case RvCargar: e.Cargar(); break;
                case RvPriorizar: e.Priorizar(); break;
                case RvSeleccionar a: e.Seleccionar(a.ItemId, a.Incluir); break;
                case RvSeleccionarTodos: e.SeleccionarTodos(); break;
                case RvLimpiarSeleccion: e.LimpiarSeleccion(); break;
                case RvConfirmar a: e.Confirmar(a.Confirmada); break;
                case RvComenzar: e.Comenzar(); break;
                case RvNavegar a: e.Navegar(a.Paso, a.ItemId); break;
                case RvResponder a: return e.Responder(a.ItemId, a.PreguntaId, a.Valor);
                case RvAnotar a: e.Anotar(a.ItemId, a.Justificacion, a.Observacion); break;
                case RvDejarPendiente a: return e.DejarPendiente(a.ItemId);
                case RvAdjuntarEvidencia a:
                {
                    if (imagen?.Contenido.LongLength > 5 * 1024 * 1024) throw new ErrorDominio("La imagen debe pesar como máximo 5 MB.");
                    var id = await GuardarImagenAsync(c, imagen, RolDocumento.EvidenciaVerificacion, ct);
                    var nombre = string.IsNullOrWhiteSpace(a.Nombre) ? imagen?.Nombre ?? "captura.png" : a.Nombre.Trim();
                    return e.AdjuntarEvidencia(a.ItemId, new EvidenciaRevision(id, nombre.Length > 200 ? nombre[..200] : nombre));
                }
                case RvQuitarEvidencia a: return e.QuitarEvidencia(a.ItemId);
                default: return await AccionAdicionalAsync(e, accion, ct);
            }
            return [];
        });
    }

    /// <summary>Acciones propias de una métrica (UOp-3-S: «Guardar acceso» y «+ Añadir función»).</summary>
    protected virtual Task<IReadOnlyList<Guid>> AccionAdicionalAsync(EvaluacionRevisionPriorizada e, AccionRevision accion, CancellationToken ct) =>
        throw new ErrorDominio("Acción no válida.");

    /// <summary>Dirección del ambiente que la interfaz usa para abrir las funciones (solo UOp-3-S).</summary>
    protected virtual Task<string?> AccesoAsync(EvaluacionRevisionPriorizada e, CancellationToken ct) => Task.FromResult<string?>(null);

    protected virtual string ArchivoCsv => $"{NombreArchivo}_Resultados.csv";
    protected virtual string ArchivoJson => $"{NombreArchivo}_Evaluacion.json";

    protected override string MensajeImagenNoValida => "Usa una imagen PNG, JPG o WEBP.";

    protected override async Task<EvaluacionRevisionDto> ADtoAsync(ContextoProcedimiento<EvaluacionRevisionPriorizada> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var acceso = await AccesoAsync(c.Evaluacion, ct);
        var e = c.Evaluacion;
        var s = e.Estado;
        var sel = e.Seleccionados().ToList();
        var (a, b) = e.Conteos();
        if (s.Items.Count == 0) c.Mensaje ??= $"El alcance está vacío: revisa datos-demostracion/{MetricaId}/.";
        return new EvaluacionRevisionDto(encabezado, s.Sistema, s.Items, Reglas.Preguntas, s.Cargas, Reglas.Cargas,
            s.Priorizada, s.Seleccion, s.Confirmada, s.Paso, s.ItemActual, s.Respuestas, s.IndicacionesVistas,
            Enumerable.Range(0, 4).Select(e.Permitido).ToList(), sel.Where(e.Contestado).Select(i => i.Id).ToList(),
            sel.Where(e.Cumple).Select(i => i.Id).ToList(), a, b, sel.Count(e.Excluido),
            e.Resultado() is { } r ? AResultado(r) : null, c.Mensaje, acceso);
    }

    /// <summary>Formato de los prototipos: X con toFixed(3) y porcentaje con un decimal; B = 0 → «No calculable».</summary>
    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? FormatoMedida.Fijo(x, 3) : "No calculable",
        r.X is { } y ? FormatoMedida.Fijo(y * 100, 1) + " %" : "Ningún elemento del conjunto requiere evaluarse");

    // ───────────── Catálogo de consulta ─────────────

    protected virtual bool EnCategoria(JsonElement elemento, string categoria, IReadOnlySet<string> prioritarios) => categoria switch
    {
        "PRIORITY" => prioritarios.Contains(Cadena(elemento, "id")),
        "ALL" or "" => true,
        _ => Cadena(elemento, "category") == categoria
    };

    protected virtual string[] CamposBusqueda => ["id", "text", "expression", "module"];

    public async Task<CatalogoRevisionDto> ObtenerCatalogoAsync(Guid ejecucionId, string? categoria, string? texto, int pagina, CancellationToken ct)
    {
        var estado = await ObtenerAsync(ejecucionId, ct); // valida la ejecución y la selección de la métrica
        var catalogo = (await LeerAsync(ct))?.Catalogo ?? [];
        var prioritarios = estado.Items.Select(i => i.Id).ToHashSet();
        var q = (texto ?? "").Trim();
        var filtrados = catalogo.Where(e => EnCategoria(e, categoria ?? "", prioritarios)
                                            && (q.Length == 0 || string.Join(" ", CamposBusqueda.Select(f => Cadena(e, f)))
                                                .Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
        var paginas = Math.Max(1, (filtrados.Count + TamanoPagina - 1) / TamanoPagina);
        pagina = Math.Clamp(pagina, 0, paginas - 1);
        return new CatalogoRevisionDto(
            filtrados.Skip(pagina * TamanoPagina).Take(TamanoPagina).Select(e => new ItemRevision(Cadena(e, "id"), PreguntasDe(e), e)).ToList(),
            filtrados.Count, pagina, paginas,
            catalogo.GroupBy(e => Cadena(e, "category")).ToDictionary(g => g.Key, g => g.Count()));
    }

    // ───────────── Exportaciones y ficha ─────────────

    protected static readonly JsonSerializerOptions JsonLegible = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>Informe JSON con los mismos campos que <c>report()</c> del prototipo.</summary>
    protected abstract Task<JsonObject> InformeAsync(ContextoProcedimiento<EvaluacionRevisionPriorizada> c, CancellationToken ct);

    /// <summary>Filas del CSV con las mismas columnas que el prototipo.</summary>
    protected abstract IEnumerable<IEnumerable<object?>> FilasCsv(EvaluacionRevisionPriorizada e);

    public async Task<ArchivoDescargable> ExportarAsync(Guid ejecucionId, string formato, CancellationToken ct)
    {
        if (formato == "srs") return await SrsAsync(ct);
        if (formato is not ("json" or "csv")) throw new RecursoNoEncontrado("El formato de exportación no existe.");
        var c = await ContextoCompletoAsync(ejecucionId, ct);
        return formato == "csv"
            ? Exportacion.Csv(ArchivoCsv, FilasCsv(c.Evaluacion))
            : new ArchivoDescargable(ArchivoJson, "application/json; charset=utf-8",
                Encoding.UTF8.GetBytes((await InformeAsync(c, ct)).ToJsonString(JsonLegible)));
    }

    protected virtual Task<ArchivoDescargable> SrsAsync(CancellationToken ct) => throw new RecursoNoEncontrado("Esta métrica no incluye un SRS.");

    protected static string? Numero(decimal? x) => x is { } v ? ((double)v).ToString(CultureInfo.InvariantCulture) : null;

    protected static JsonObject Original(ItemRevision i) => (JsonObject)JsonNode.Parse(i.Datos.GetRawText())!;

    protected static string TextoRespuesta(EvaluacionRevisionPriorizada e, ItemRevision i, string pregunta) =>
        !i.Preguntas.Contains(pregunta) ? "No aplica"
        : e.Reglas.Preguntas.First(p => p.Id == pregunta).Opciones.FirstOrDefault(o => o.Valor == e.RespuestaDe(i.Id).Valor(pregunta))?.Texto ?? "Pendiente";

    /// <summary>Encabezados y celdas de la tabla de resultados de la ficha.</summary>
    protected abstract IReadOnlyList<string> Columnas { get; }
    protected abstract IReadOnlyList<string> Celdas(EvaluacionRevisionPriorizada e, ItemRevision i);

    protected override async Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionRevisionPriorizada> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var r = AResultado(e.Resultado()!);
        var sb = new StringBuilder();
        sb.Append($"<main><header><span class=\"eyebrow\">KEM · Ficha de evaluación · {E(MetricaId)}</span><h1>{E(Titulo)}</h1>")
          .Append($"<p class=\"muted\">{E(e.Estado.Sistema)} · {E(c.Ejecucion.Contexto.ProductoSoftware)} · {E(FechaHoraLima(D.Reloj.Ahora))} (Lima)</p></header>")
          .Append("<button onclick=\"window.print()\">Imprimir / guardar PDF</button><div class=\"cards\">")
          .Append($"<div class=\"card primary\"><span>X · Proporción</span><strong>{E(r.Valor)}</strong><span>{E(r.Detalle)}</span></div>")
          .Append($"<div class=\"card\"><span class=\"muted\">A</span><strong>{r.A}</strong></div><div class=\"card\"><span class=\"muted\">B</span><strong>{r.B}</strong></div></div>")
          .Append($"<p class=\"formula\">{E(r.B == 0 ? "X = A / B · B = 0: no se calcula un cociente." : $"X = A / B = {r.A} / {r.B} = {r.Valor}")}</p>")
          .Append("<h2>Respuestas y cálculo</h2><table><thead><tr>");
        foreach (var h in Columnas) sb.Append($"<th>{E(h)}</th>");
        if (Reglas.AdmiteEvidencia) sb.Append("<th>Captura</th>");
        sb.Append("</tr></thead><tbody>");
        foreach (var i in e.Seleccionados())
        {
            sb.Append("<tr>");
            foreach (var celda in Celdas(e, i)) sb.Append($"<td>{E(celda)}</td>");
            if (Reglas.AdmiteEvidencia)
            {
                var img = e.RespuestaDe(i.Id).Evidencia is { } ev ? await DataUriAsync(c.Ejecucion.Id, ImagenRef.DeEvidencia(ev.Id), ct) : null;
                sb.Append(img is null ? "<td>—</td>" : $"<td><img class=\"evidencia\" src=\"{img}\" alt=\"Evidencia\"></td>");
            }
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table></main>");
        return Documento($"{NombreArchivo}_Ficha.html", $"KEM · {MetricaId}", sb.ToString());
    }

    private async Task<ContextoProcedimiento<EvaluacionRevisionPriorizada>> ContextoCompletoAsync(Guid ejecucionId, CancellationToken ct)
    {
        var c = await CargarParaLecturaAsync(ejecucionId, ct);
        if (!c.Evaluacion.Completa) throw new ErrorDominio(MensajeFichaIncompleta);
        return c;
    }
}
