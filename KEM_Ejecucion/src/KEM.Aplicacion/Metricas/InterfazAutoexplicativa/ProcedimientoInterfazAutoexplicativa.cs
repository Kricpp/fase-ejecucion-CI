using System.Globalization;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Puertos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.InterfazAutoexplicativa;
using static KEM.Aplicacion.Metricas.Procedimientos.FichaHtml;

namespace KEM.Aplicacion.Metricas.InterfazAutoexplicativa;

/// <summary>Casos de uso de ULe-4-S · Interfaz autoexplicativa (prototipo L_M4).</summary>
public sealed class ProcedimientoInterfazAutoexplicativa(DependenciasProcedimiento d)
    : ProcedimientoMetrica<EvaluacionInterfazAutoexplicativa, EstadoInterfazAutoexplicativa, EvaluacionInterfazAutoexplicativaDto>(d),
      IProcedimientoConAcciones<EvaluacionInterfazAutoexplicativaDto, AccionInterfazAutoexplicativa>
{
    public const string Id = "ULe-4-S";
    public const string ArchivoAlcance = "alcance.json";
    /// <summary>Contrato adicional opcional con la ayuda específica de cada paso (asociada por tarea y orden).</summary>
    public const string ArchivoAyudas = "ayudas-por-paso.json";

    /// <summary>B = 0 no llega a resultados en el prototipo: no hay «No aplica».</summary>
    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    public static readonly IReadOnlyDictionary<ResultadoPaso, string> Resultados = new Dictionary<ResultadoPaso, string>
    {
        [ResultadoPaso.SinAyuda] = "Sin ayuda",
        [ResultadoPaso.ConAyuda] = "Con ayuda",
        [ResultadoPaso.NoCompletado] = "No completado",
    };

    private int? ayudaRevelada;

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;

    private sealed record ArchivoAlcanceIa(string? Metrica, string? Etiqueta, bool Ilustrativo, bool Sintetico, string? Sistema,
        string? Fuente, List<ArchivoModulo>? Modulos, List<ArchivoTarea>? Tareas, string? SistemaUrl = null, string? SoporteUrl = null);
    private sealed record ArchivoModulo(string? Id, string? Nombre);
    private sealed record ArchivoTarea(string? Id, string? Modulo, string? Nombre, string? Criticidad, string? Frecuencia,
        bool? Priorizada, List<string>? Pasos, string? Dato, string? Captura, string? Ayuda = null, List<ArchivoAyudaPaso>? AyudasPasos = null);
    private sealed record ArchivoAyudaPaso(string? Texto, string? CapturaUrl);
    private sealed record ArchivoAyudasIa(string? Metrica, string? SistemaUrl, List<ArchivoAyudaTarea>? Tareas);
    private sealed record ArchivoAyudaTarea(string? Id, string? FuenteManual, List<ArchivoAyudaDetalle>? Pasos);
    private sealed record ArchivoAyudaDetalle(string? Id, int Orden, string? Ayuda, List<string>? Imagenes, List<string>? ImagenesExternasArchivos);

    protected override async Task<EvaluacionInterfazAutoexplicativa> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        var hoy = FechaIsoLima(D.Reloj.Ahora);
        var r = await D.Recursos.ObtenerAsync<ArchivoAlcanceIa>(Id, ArchivoAlcance, ct);
        if (r is null) return EvaluacionInterfazAutoexplicativa.Crear(ejecucionId, Id, "", "", null, [], [], hoy);
        var a = r.Datos;
        if (!string.Equals(a.Metrica, Id, StringComparison.Ordinal))
            throw new ErrorDominio($"El alcance '{r.Fuente}' no corresponde a la métrica {Id}.");
        var etiqueta = string.IsNullOrWhiteSpace(a.Etiqueta) ? "Alcance de demostración" : a.Etiqueta.Trim();
        var ayudas = await LeerAyudasAsync(ct);
        var porTarea = new Dictionary<string, (string? Manual, List<AyudaPaso> Pasos)>(StringComparer.Ordinal);
        foreach (var t in a.Tareas ?? [])
            if (ayudas?.Datos.Tareas?.FirstOrDefault(x => x.Id == t.Id) is { } h)
                porTarea[t.Id!] = (h.FuenteManual, await AyudasDeAsync(t.Id!, t.Pasos?.Count ?? 0, h, ct));
        return EvaluacionInterfazAutoexplicativa.Crear(ejecucionId, Id, a.Sistema ?? "", a.Fuente ?? "",
            new OrigenAlcance(etiqueta, r.Fuente, Huella(r.Huella, ayudas?.Huella), a.Ilustrativo || a.Sintetico),
            (a.Modulos ?? []).Select(m => new ModuloTareas(m.Id ?? "", m.Nombre ?? "")),
            (a.Tareas ?? []).Select(t => (new TareaPasos(t.Id ?? "", t.Modulo ?? "", t.Nombre ?? "", t.Criticidad ?? "", t.Frecuencia ?? "",
                t.Pasos ?? [], t.Dato, string.IsNullOrWhiteSpace(t.Captura) ? null : ImagenRef.DeDemostracion(t.Captura),
                porTarea.TryGetValue(t.Id ?? "", out var h) ? h.Manual : t.Ayuda,
                porTarea.ContainsKey(t.Id ?? "") ? h.Pasos : t.AyudasPasos?.Select(x => new AyudaPaso(x?.Texto ?? "", x?.CapturaUrl)).ToList()),
                t.Priorizada != false)),
            hoy, a.SistemaUrl ?? ayudas?.Datos.SistemaUrl, a.SoporteUrl);
    }

    private async Task<RecursoDemostracion<ArchivoAyudasIa>?> LeerAyudasAsync(CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<ArchivoAyudasIa>(Id, ArchivoAyudas, ct);
        if (r is not null && !string.Equals(r.Datos.Metrica, Id, StringComparison.Ordinal))
            throw new ErrorDominio($"Las ayudas '{r.Fuente}' no corresponden a la métrica {Id}.");
        return r;
    }

    private async Task<List<AyudaPaso>> AyudasDeAsync(string tareaId, int pasos, ArchivoAyudaTarea tarea, CancellationToken ct)
    {
        var ordenados = (tarea.Pasos ?? []).OrderBy(p => p.Orden).ToList();
        if (ordenados.Count != pasos || !ordenados.Select(p => p.Orden).SequenceEqual(Enumerable.Range(1, pasos)))
            throw new ErrorDominio($"Las ayudas de la tarea {tareaId} no coinciden con sus {pasos} pasos.");
        var lista = new List<AyudaPaso>();
        foreach (var p in ordenados)
        {
            var disponibles = new List<ImagenRef>();
            var faltantes = new List<string>();
            foreach (var nombre in (p.Imagenes ?? []).Concat(p.ImagenesExternasArchivos ?? []))
            {
                var referencia = ImagenRef.DeDemostracion(nombre);
                if (await D.Recursos.ObtenerImagenAsync(Id, nombre, ct) is null) faltantes.Add(nombre);
                else disponibles.Add(referencia);
            }
            lista.Add(new AyudaPaso(p.Ayuda ?? "", null, p.Id, disponibles, faltantes));
        }
        return lista;
    }

    private static string Huella(string alcance, string? ayudas) => ayudas is null ? alcance : $"{alcance}+{ayudas}";

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) =>
        await D.Recursos.ObtenerAsync<ArchivoAlcanceIa>(Id, ArchivoAlcance, ct) is { } r
            ? Huella(r.Huella, (await LeerAyudasAsync(ct))?.Huella) : null;

    protected override EvaluacionInterfazAutoexplicativa Rehidratar(EstadoInterfazAutoexplicativa estado) =>
        EvaluacionInterfazAutoexplicativa.Rehidratar(estado);

    protected override void ConservarAlReemplazar(EvaluacionInterfazAutoexplicativa anterior, EvaluacionInterfazAutoexplicativa nueva)
    {
        if (anterior.Estado.IndicacionesVistas) nueva.MarcarIndicacionesVistas();
    }

    protected override EstadoInterfazAutoexplicativa Instantanea(EvaluacionInterfazAutoexplicativa e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionInterfazAutoexplicativa e) => e.Estado.Origen;
    // El evaluador no carga capturas en L_M4: las capturas de apoyo son recursos de demostración reemplazables.
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionInterfazAutoexplicativa e) => [];

    // ───────────── Acciones ─────────────

    public Task<EvaluacionInterfazAutoexplicativaDto> EjecutarAsync(Guid ejecucionId, AccionInterfazAutoexplicativa accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (imagen is not null) throw new ErrorDominio("Esta métrica no admite capturas del evaluador.");
        if (accion is IaCargarAlcance) return ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case IaIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case IaNavegar n: e.Navegar(n.Paso, n.Indice); break;
                case IaDatos x: e.DefinirDatos(x.Participante, x.Evaluador, x.Fecha); break;
                case IaPrimeraExperiencia x: e.DefinirPrimeraExperiencia(x.Valor); break;
                case IaSeleccionar x: e.Seleccionar(x.TareaId, x.Seleccionada); break;
                case IaResponder x: e.Responder(x.TareaId, x.Paso, x.Resultado); break;
                case IaMostrarAyuda x: e.MostrarAyuda(x.TareaId, x.Paso); ayudaRevelada = x.Paso; break;
                case IaSolicitarAyuda x:
                    ayudaRevelada = e.SolicitarAyuda(x.TareaId);
                    if (ayudaRevelada is null) c.Mensaje = "El evaluador revisará contigo el punto donde necesitas ayuda.";
                    break;
                case IaObservar x: e.Observar(x.TareaId, x.Observacion); break;
                case IaNuevaEvaluacion: e.NuevaEvaluacion(FechaIsoLima(D.Reloj.Ahora)); break;
                default: throw new ErrorDominio("Acción no válida.");
            }
        });
    }

    // ───────────── DTO ─────────────

    protected override Task<EvaluacionInterfazAutoexplicativaDto> ADtoAsync(ContextoProcedimiento<EvaluacionInterfazAutoexplicativa> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var k = e.Conteos();
        return Task.FromResult(new EvaluacionInterfazAutoexplicativaDto(encabezado, s.Sistema, s.Fuente, s.Modulos, s.Tareas,
            s.Seleccionadas, s.Participante, s.Evaluador, s.Fecha, s.PrimeraExperiencia, s.Registros, s.Paso, s.Indice,
            s.IndicacionesVistas, Enumerable.Range(0, 3).Select(e.Permitido).ToList(),
            k.A, k.ConAyuda, k.NoCompletados, k.Pendientes, k.B,
            e.Resultado() is { } r ? AResultado(r) : null, ayudaRevelada, c.Mensaje, s.SistemaUrl, s.SoporteUrl));
    }

    /// <summary><c>(A/B).toFixed(2)</c>: proporción decimal 0–1 (no porcentaje), como el prototipo.</summary>
    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? FormatoMedida.Fijo(x, 2) : "—", $"{r.A} / {r.B}");

    // ───────────── Ficha (KEM_Interfaz_Autoexplicativa_Ficha.html) ─────────────

    protected override Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionInterfazAutoexplicativa> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var k = e.Conteos();
        var r = AResultado(e.Resultado()!);
        var tareas = e.TareasSeleccionadas();
        static string P(int n, int b) => (100.0 * n / b).ToString("0.###", CultureInfo.InvariantCulture) + "%";
        var sb = new StringBuilder();
        sb.Append("<main><header><span class=\"eyebrow\">KEM · Ficha de evaluación · Capacidad de aprendizaje · ULe-4-S</span>")
          .Append("<h1>Interfaz autoexplicativa</h1><p class=\"muted\">Pasos comprendidos sin ayuda durante la primera ejecución.</p>")
          .Append($"<p class=\"muted\">{E(c.Ejecucion.Contexto.ProductoSoftware)} · ULe-4-S v{Estrategia.Version} · {E(FechaHoraLima(D.Reloj.Ahora))} (Lima)</p></header>");
        sb.Append("<h2>Datos de la evaluación</h2><table><tbody>")
          .Append($"<tr><th>Participante</th><td>{E(s.Participante.Length > 0 ? s.Participante : "Participante sin identificar")}</td></tr>")
          .Append($"<tr><th>Evaluador</th><td>{E(s.Evaluador)}</td></tr><tr><th>Fecha</th><td>{E(s.Fecha)}</td></tr>")
          .Append($"<tr><th>Sistema</th><td>{E(s.Sistema)}</td></tr>")
          .Append($"<tr><th>Primera experiencia</th><td>{(s.PrimeraExperiencia ? "El participante no ha usado el sistema ni recibido capacitación previa." : "No confirmada")}</td></tr></tbody></table>");
        sb.Append("<div class=\"cards\">")
          .Append($"<div class=\"card primary\"><span>Proporción comprendida sin ayuda</span><strong>{E(r.Valor)}</strong><span>X = A / B</span></div>")
          .Append($"<div class=\"card\"><span class=\"muted\">A · Pasos comprendidos sin ayuda</span><strong>{k.A}</strong><span class=\"muted\">Completados correctamente sin consultar instrucciones.</span></div>")
          .Append($"<div class=\"card\"><span class=\"muted\">B · Pasos necesarios</span><strong>{k.B}</strong><span class=\"muted\">Total de pasos de las tareas seleccionadas.</span></div>")
          .Append($"<div class=\"card\"><span class=\"muted\">Tareas evaluadas</span><strong>{tareas.Count}</strong><span class=\"muted\">{E(s.Participante.Length > 0 ? s.Participante : "Participante sin identificar")}</span></div></div>");
        sb.Append("<h2>Comprensión de los pasos</h2><div class=\"bar\">")
          .Append($"<span style=\"width:{P(k.A, k.B)};background:#178365\"></span><span style=\"width:{P(k.ConAyuda, k.B)};background:#edac51\"></span>")
          .Append($"<span style=\"width:{P(k.NoCompletados, k.B)};background:#df6b80\"></span></div>")
          .Append($"<div class=\"legend\"><span><i style=\"background:#178365\"></i>Sin ayuda: {k.A}</span><span><i style=\"background:#edac51\"></i>Con ayuda: {k.ConAyuda}</span>")
          .Append($"<span><i style=\"background:#df6b80\"></i>No completados: {k.NoCompletados}</span></div>")
          .Append("<p class=\"muted\">Unidad de conteo: pasos de las tareas seleccionadas. Cada paso se cuenta una sola vez. Las capturas e instrucciones de apoyo no añaden unidades.</p>");
        sb.Append("<h2>Detalle de la evaluación</h2><table><thead><tr><th>Tarea</th><th>Paso</th><th>Resultado</th><th>Ayuda consultada</th></tr></thead><tbody>");
        foreach (var t in tareas)
        {
            var reg = e.Registro(t.Id);
            for (var i = 0; i < t.Pasos.Count; i++)
                sb.Append($"<tr><td>{E(t.Nombre)}</td><td>{i + 1}. {E(t.Pasos[i])}</td><td>{E(reg.Resultados[i] is { } x ? Resultados[x] : "")}</td>")
                  .Append($"<td>{(reg.AyudaConsultada[i] ? "Sí" : "No")}</td></tr>");
            if (reg.Observacion.Length > 0)
                sb.Append($"<tr><td colspan=\"4\"><b>Observaciones:</b> {E(reg.Observacion)}</td></tr>");
        }
        sb.Append("</tbody></table>")
          .Append($"<p class=\"muted\">{E(s.Evaluador)} · {E(s.Fecha)} · {E(s.Sistema)}</p></main>");
        return Task.FromResult(Documento("KEM_Interfaz_Autoexplicativa_Ficha.html", "KEM · Interfaz autoexplicativa", sb.ToString()));
    }

    protected override string MensajeFichaIncompleta => EvaluacionInterfazAutoexplicativa.MensajeCalculo;
}
