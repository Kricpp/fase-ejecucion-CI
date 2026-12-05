using System.Text;
using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Puertos;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.ValoresPredeterminados;
using static KEM.Aplicacion.Metricas.Procedimientos.FichaHtml;

namespace KEM.Aplicacion.Metricas.ValoresPredeterminados;

/// <summary>Casos de uso de ULe-2-S · Valores predeterminados de entrada (prototipo L_M2).</summary>
public sealed class ProcedimientoValoresPredeterminados(DependenciasProcedimiento d, IDetectorCamposCaptura detector)
    : ProcedimientoMetrica<EvaluacionValoresPredeterminados, EstadoValoresPredeterminados, EvaluacionValoresPredeterminadosDto>(d),
      IProcedimientoConAcciones<EvaluacionValoresPredeterminadosDto, AccionValoresPredeterminados>
{
    public const string Id = "ULe-2-S";
    public const string ArchivoAlcance = "alcance.json";

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1", PermiteNoAplicable: true,
        JustificacionNoAplica: "Ningún campo requiere un valor predeterminado (B = 0): el resultado no aplica (regla del prototipo L_M2).");

    public static readonly IReadOnlyDictionary<RespuestaLlenado, string> Respuestas = new Dictionary<RespuestaLlenado, string>
    {
        [RespuestaLlenado.Si] = "Sí",
        [RespuestaLlenado.No] = "No",
        [RespuestaLlenado.NoAplica] = "No aplica",
    };

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;

    // ───────────── Alcance configurado (datos-demostracion/ULe-2-S/alcance.json) ─────────────

    private sealed record ArchivoAlcanceVp(string? Metrica, string? Etiqueta, bool Ilustrativo, bool Sintetico, string? Sistema, bool Ejemplo,
        List<ArchivoPantalla>? Pantallas);
    private sealed record ArchivoPantalla(string? Id, string? Nombre, string? Tarea, string? Frecuencia, string? Criticidad,
        bool? Priorizada, bool? ConEntradaDatos, List<ArchivoCaptura>? Capturas, List<ArchivoCampo>? Campos);
    private sealed record ArchivoCaptura(string? Id, string? Nombre, string? Imagen);
    private sealed record ArchivoCampo(string? Id, string? Nombre, string? Seccion, string? Captura, double[]? Ubicacion);

    protected override async Task<EvaluacionValoresPredeterminados> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<ArchivoAlcanceVp>(Id, ArchivoAlcance, ct);
        if (r is null) return EvaluacionValoresPredeterminados.Crear(ejecucionId, Id, "", false, null, []);
        var a = r.Datos;
        if (!string.Equals(a.Metrica, Id, StringComparison.Ordinal))
            throw new ErrorDominio($"El alcance '{r.Fuente}' no corresponde a la métrica {Id}.");
        var pantallas = (a.Pantallas ?? []).Select(p => new PantallaAlcance(
            p.Id ?? "", p.Nombre ?? "", p.Tarea ?? "", p.Frecuencia ?? "", p.Criticidad ?? "",
            p.Priorizada != false, p.ConEntradaDatos != false,
            (p.Capturas ?? []).Select(c => new CapturaPantalla(c.Id ?? "", c.Nombre ?? "",
                ImagenRef.DeDemostracion(c.Imagen ?? ""), false)).ToList(),
            (p.Campos ?? []).Select(f => new CampoAlcance(f.Id ?? "", f.Captura, f.Nombre ?? "", f.Seccion,
                AUbicacion(f.Ubicacion, 0))).ToList())).ToList();
        var etiqueta = string.IsNullOrWhiteSpace(a.Etiqueta) ? "Alcance de demostración" : a.Etiqueta.Trim();
        return EvaluacionValoresPredeterminados.Crear(ejecucionId, Id, a.Sistema ?? "", a.Ejemplo,
            new OrigenAlcance(etiqueta, r.Fuente, r.Huella, a.Ilustrativo || a.Sintetico), pantallas);
    }

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) =>
        (await D.Recursos.ObtenerAsync<ArchivoAlcanceVp>(Id, ArchivoAlcance, ct))?.Huella;

    protected override EvaluacionValoresPredeterminados Rehidratar(EstadoValoresPredeterminados estado) =>
        EvaluacionValoresPredeterminados.Rehidratar(estado);

    protected override void ConservarAlReemplazar(EvaluacionValoresPredeterminados anterior, EvaluacionValoresPredeterminados nueva)
    {
        if (anterior.Estado.IndicacionesVistas) nueva.MarcarIndicacionesVistas();
    }

    protected override EstadoValoresPredeterminados Instantanea(EvaluacionValoresPredeterminados e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionValoresPredeterminados e) => e.Estado.Origen;
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionValoresPredeterminados e) => e.Evidencias();

    // ───────────── Acciones ─────────────

    public Task<EvaluacionValoresPredeterminadosDto> EjecutarAsync(Guid ejecucionId, AccionValoresPredeterminados accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (accion is VpCargarAlcance) return ImportarAlcanceAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, async c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case VpIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case VpNavegar n: e.Navegar(n.Paso, n.CampoId); break;
                case VpAgregarCaptura a:
                {
                    var id = await GuardarImagenAsync(c, imagen, RolDocumento.CapturaEvaluacion, ct);
                    var nombre = string.IsNullOrWhiteSpace(a.Nombre)
                        ? Path.GetFileNameWithoutExtension(imagen?.Nombre ?? "").Trim() : a.Nombre;
                    e.AgregarCapturas(a.PantallaId, [(NuevoId("cap"), nombre, ImagenRef.DeEvidencia(id))]);
                    break;
                }
                case VpEditarCaptura a:
                {
                    ImagenRef? nueva = imagen is null ? null : ImagenRef.DeEvidencia(await GuardarImagenAsync(c, imagen, RolDocumento.CapturaEvaluacion, ct));
                    return e.EditarCaptura(a.PantallaId, a.CapturaId, a.Nombre, nueva);
                }
                case VpQuitarCaptura a: return e.QuitarCaptura(a.PantallaId, a.CapturaId);
                case VpConfirmarCaptura a: e.ConfirmarCaptura(a.PantallaId, a.CapturaId); break;
                case VpAgregarCampo a: e.AgregarCampo(a.PantallaId, a.CapturaId, NuevoId("f"), a.Nombre, a.Seccion, AUbicacion(a.Ubicacion, 0.3)); break;
                case VpEditarCampo a: return e.EditarCampo(a.CampoId, a.Nombre, a.Seccion, AUbicacion(a.Ubicacion, 0.3));
                case VpQuitarCampo a: return e.QuitarCampo(a.CampoId);
                case VpDetectarEtiquetas a:
                {
                    var candidatos = await detector.DetectarAsync(Id, a.CapturaId, ct);
                    var n = e.AgregarCandidatos(a.PantallaId, a.CapturaId,
                        candidatos.Select(x => ((string?)x.Nombre, x.Seccion, AUbicacion(x.Ubicacion, 0))), () => NuevoId("f"));
                    c.Mensaje = n > 0 ? $"Campos sugeridos: {n}. Revisa la lista."
                        : $"No hay campos nuevos: los {candidatos.Count} identificados para esta captura ya están en el inventario.";
                    if (detector.EsSimulacion) c.Mensaje += " (Detección simulada: inventario precalculado, sin OCR ni IA.)";
                    break;
                }
                case VpImportarCampos a:
                {
                    var n = e.AgregarCandidatos(a.PantallaId, a.CapturaId, LeerCandidatos(a.Json), () => NuevoId("f"));
                    c.Mensaje = n > 0 ? $"Campos añadidos: {n}. Revisa la lista." : "No hay campos nuevos.";
                    break;
                }
                case VpVerificar a: e.Responder(a.CampoId, a.Respuesta); break;
                case VpObservar a: e.Observar(a.CampoId, a.Observacion); break;
                case VpAdjuntarEvidencia a:
                {
                    var id = await GuardarImagenAsync(c, imagen, RolDocumento.EvidenciaVerificacion, ct);
                    var nombre = string.IsNullOrWhiteSpace(a.Nombre) ? imagen?.Nombre ?? "Evidencia" : a.Nombre.Trim();
                    return e.AdjuntarEvidencia(a.CampoId, new EvidenciaCampo(id, nombre.Length > 200 ? nombre[..200] : nombre));
                }
                case VpQuitarEvidencia a: return e.QuitarEvidencia(a.CampoId);
                case VpReiniciar: return e.Reiniciar();
                default: throw new ErrorDominio("Acción no válida.");
            }
            return [];
        });
    }

    /// <summary>Importa el alcance configurado; si no aporta ninguna pantalla evaluable lo informa y no reemplaza nada.</summary>
    private async Task<EvaluacionValoresPredeterminadosDto> ImportarAlcanceAsync(Guid ejecucionId, CancellationToken ct)
    {
        if (await ProblemaAlcanceAsync(ct) is { } problema) throw new ErrorDominio(problema);
        return await ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
    }

    /// <summary>Motivo por el que el alcance configurado quedaría vacío; null si aporta al menos una pantalla.</summary>
    private async Task<string?> ProblemaAlcanceAsync(CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<ArchivoAlcanceVp>(Id, ArchivoAlcance, ct);
        if (r is null) return $"No se encontró el alcance configurado (datos-demostracion/{Id}/{ArchivoAlcance}).";
        var total = r.Datos.Pantallas?.Count ?? 0;
        if (total == 0) return $"El alcance configurado ({r.Fuente}) no contiene pantallas.";
        if ((await CrearNuevaAsync(Guid.Empty, ct)).Pantallas.Count > 0) return null;
        return $"No se importó ninguna pantalla: ninguna de las {total} del alcance ({r.Fuente}) cumple la selección del " +
               "procedimiento (priorizada, con entrada de datos y frecuencia y criticidad altas).";
    }

    /// <summary>JSON pegado del asistente de IA: arreglo (o {fields}) de {name, group, box}; admite bloques ```json.</summary>
    public static IReadOnlyList<(string? Nombre, string? Seccion, Ubicacion? Ubicacion)> LeerCandidatos(string? json)
    {
        var texto = (json ?? "").Trim();
        texto = System.Text.RegularExpressions.Regex.Replace(texto, @"^`{3}(?:json)?\s*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        texto = System.Text.RegularExpressions.Regex.Replace(texto, @"\s*`{3}$", "");
        JsonElement raiz;
        try { raiz = JsonDocument.Parse(texto).RootElement; }
        catch (JsonException) { throw new ErrorDominio("Revisa el formato JSON."); }
        if (raiz.ValueKind == JsonValueKind.Object && raiz.TryGetProperty("fields", out var fs)) raiz = fs;
        if (raiz.ValueKind != JsonValueKind.Array) throw new ErrorDominio("Se esperaba una lista JSON de campos.");
        const string invalido = "Cada campo requiere un nombre y, si se indica, una ubicación válida.";
        var lista = new List<(string?, string?, Ubicacion?)>();
        foreach (var f in raiz.EnumerateArray())
        {
            if (f.ValueKind != JsonValueKind.Object || !f.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(n.GetString()))
                throw new ErrorDominio(invalido);
            string? grupo = null;
            if (f.TryGetProperty("group", out var g) && g.ValueKind != JsonValueKind.Null)
                grupo = g.ValueKind == JsonValueKind.String ? g.GetString() : throw new ErrorDominio(invalido);
            Ubicacion? box = null;
            if (f.TryGetProperty("box", out var b) && b.ValueKind != JsonValueKind.Null)
            {
                if (b.ValueKind != JsonValueKind.Array || b.GetArrayLength() != 4 || b.EnumerateArray().Any(v => v.ValueKind != JsonValueKind.Number))
                    throw new ErrorDominio(invalido);
                var v = b.EnumerateArray().Select(x => x.GetDouble()).ToArray();
                try { box = Ubicacion.Crear(v[0], v[1], v[2], v[3]); }
                catch (ErrorDominio) { throw new ErrorDominio(invalido); }
            }
            lista.Add((n.GetString(), grupo, box));
        }
        return lista;
    }

    private static Ubicacion? AUbicacion(double[]? v, double minimo)
    {
        if (v is null) return null;
        if (v.Length != 4) throw new ErrorDominio("La ubicación marcada en la captura no es válida.");
        return Ubicacion.Crear(v[0], v[1], v[2], v[3], minimo);
    }

    private string NuevoId(string prefijo) => $"{prefijo}-{D.Ids.Nuevo():N}";

    // ───────────── DTO ─────────────

    protected override async Task<EvaluacionValoresPredeterminadosDto> ADtoAsync(ContextoProcedimiento<EvaluacionValoresPredeterminados> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        // Un inventario vacío nunca se presenta sin explicación.
        if (c.Evaluacion.Pantallas.Count == 0 && c.Mensaje is null)
        {
            try { c.Mensaje = await ProblemaAlcanceAsync(ct) ?? "El inventario está vacío. Usa «Importar alcance» para cargar las pantallas configuradas."; }
            catch (ErrorDominio ex) { c.Mensaje = ex.Message; }
        }
        var e = c.Evaluacion;
        var capturas = e.Pantallas.SelectMany(s => s.Capturas).ToList();
        var entradas = e.Entradas().ToList();
        return new EvaluacionValoresPredeterminadosDto(
            encabezado, e.Estado.Sistema, e.Estado.Ejemplo, e.Pantallas, e.Estado.Paso, e.Estado.CampoActual, e.Estado.IndicacionesVistas,
            Enumerable.Range(0, 4).Select(e.Permitido).ToList(),
            capturas.Count(x => x.Revisada), capturas.Count, e.Pantallas.Count(s => s.Confirmada),
            entradas.Count, entradas.Count(x => x.Campo.Respuesta is not null),
            entradas.Count(x => x.Campo.Respuesta == RespuestaLlenado.NoAplica),
            e.Resultado() is { } r ? AResultado(r) : null,
            detector.EsSimulacion, c.Mensaje);
    }

    /// <summary><c>(a/b).toLocaleString('es-PE',{style:'percent',maximumFractionDigits:2})</c>; B = 0 → «No aplica».</summary>
    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? FormatoMedida.Porcentaje(x, 2) : "No aplica",
        r.Aplica ? $"{r.A} / {r.B}" : "Ningún campo requiere un valor predeterminado");

    // ───────────── Ficha (KEM_Ficha_Valores_Predeterminados.html) ─────────────

    protected override async Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionValoresPredeterminados> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var r = AResultado(e.Resultado()!);
        var sb = new StringBuilder();
        sb.Append("<main><header><span class=\"eyebrow\">KEM · Ficha de evaluación</span><h1>Valores predeterminados de entrada</h1>")
          .Append($"<p class=\"muted\">{E(e.Estado.Sistema)}{(e.Estado.Ejemplo ? " · Datos de ejemplo" : "")}</p>")
          .Append($"<p class=\"muted\">{E(c.Ejecucion.Contexto.ProductoSoftware)} · ULe-2-S v{Estrategia.Version} · {E(FechaHoraLima(D.Reloj.Ahora))} (Lima)</p></header>");
        sb.Append("<div class=\"cards\">")
          .Append($"<div class=\"card primary\"><span>Resultado · X = A / B</span><strong>{E(r.Valor)}</strong><span>{E(r.Detalle)}</span></div>")
          .Append($"<div class=\"card\"><span class=\"muted\">A · Campos con valor ya seleccionado o escrito</span><strong>{r.A}</strong></div>")
          .Append($"<div class=\"card\"><span class=\"muted\">B · Campos que requieren un valor predeterminado</span><strong>{r.B}</strong></div></div>");
        sb.Append("<h2>Detalle por campo</h2><table><thead><tr><th>Pantalla y captura</th><th>Campo</th>")
          .Append("<th>¿Aparece con un valor?</th><th>Observación</th><th>Evidencia</th></tr></thead><tbody>");
        foreach (var (s, cap, f) in e.Entradas())
        {
            var evidencia = f.Evidencia is { } ev
                ? await DataUriAsync(c.Ejecucion.Id, ImagenRef.DeEvidencia(ev.Id), ct) : null;
            sb.Append($"<tr><td><b>{E(s.Nombre)}</b><div class=\"muted\">{E(cap.Nombre)}</div></td><td>{E(f.Nombre)}</td>")
              .Append($"<td>{E(f.Respuesta is { } resp ? Respuestas[resp] : "")}</td>")
              .Append($"<td>{(f.Observacion.Length > 0 ? E(f.Observacion) : "—")}</td>")
              .Append($"<td>{(evidencia is null ? "—" : $"<img class=\"evidencia\" src=\"{evidencia}\" alt=\"Evidencia de {E(f.Nombre)}\">")}</td></tr>");
        }
        sb.Append("</tbody></table>");
        if (r.B > 0)
        {
            var ratio = 100.0 * r.A / r.B;
            sb.Append("<h2>Distribución de B</h2><div class=\"bar\">")
              .Append($"<span style=\"width:{ratio.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}%;background:#4f46e5\"></span>")
              .Append($"<span style=\"width:{(100 - ratio).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}%;background:#edb85c\"></span></div>")
              .Append($"<div class=\"legend\"><span><i style=\"background:#4f46e5\"></i>Con valor ya seleccionado o escrito (A) · <b>{r.A}</b></span>")
              .Append($"<span><i style=\"background:#edb85c\"></i>Sin valor (B − A) · <b>{r.B - r.A}</b></span></div>");
        }
        sb.Append("</main>");
        return Documento("KEM_Ficha_Valores_Predeterminados.html", "KEM · Ficha de evaluación", sb.ToString());
    }

    protected override string MensajeFichaIncompleta => "Verifica el llenado de todos los campos para descargar la ficha.";
}
