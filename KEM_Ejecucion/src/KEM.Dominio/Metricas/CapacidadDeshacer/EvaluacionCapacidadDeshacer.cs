using System.Globalization;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.CapacidadDeshacer;

/// <summary>Módulo del inventario previo (id y nombre únicos).</summary>
public sealed record ModuloDeshacer(string Id, string Nombre);

/// <summary>
/// Tarea priorizada (unidad de evaluación). Respuestas: <c>undo</c> (permite deshacer), <c>confirm</c> (pide confirmar
/// antes de ejecutar) y <c>need</c> (debería tener protección; solo cuando ambas son No). El procedimiento se consulta en
/// el manual (<c>ManualUrl</c> específico o, si no hay, el repositorio general buscando <c>Consulta</c>); pasos,
/// criticidad y frecuencia pueden no estar definidos.
/// </summary>
public sealed record TareaDeshacer(
    string Id, string Modulo, string Nombre, string Criticidad, string Frecuencia, IReadOnlyList<string> Pasos,
    ImagenRef? Captura, bool CapturaReferencia, bool? Deshacer, bool? Confirmar, bool? Necesita, string Observacion,
    string? ManualUrl = null, string? Consulta = null);

public sealed record EstadoCapacidadDeshacer(
    Guid EjecucionId,
    string MetricaId,
    string Sistema,
    string Fuente,
    string Evaluador,
    string Fecha,
    OrigenAlcance? Origen,
    IReadOnlyList<ModuloDeshacer> Modulos,
    IReadOnlyList<TareaDeshacer> Tareas,
    int Paso,
    bool IndicacionesVistas,
    bool Modificado);

/// <summary>Tarea tal como llega del inventario previo (antes de <c>normalizeScope</c>).</summary>
public sealed record DatosTareaDeshacer(
    string? Id, string? Modulo, string? Nombre, string? Criticidad, string? Frecuencia, bool? Priorizada,
    IReadOnlyList<string?>? Pasos, ImagenRef? Captura, bool CapturaReferencia, string? ManualUrl = null, string? Consulta = null);

/// <summary>Pregunta que se responde en una tarea.</summary>
public enum PreguntaDeshacer { Deshacer, Confirmar, Necesita }

/// <summary>
/// UOp-6-S · Undo capability (prototipo M6). Unidad: tarea priorizada. A = tareas que permiten deshacer o piden
/// confirmación; B = A + tareas sin ninguna opción que deberían tenerla; X = A/B; B = 0 → «No aplica». Criticidad y
/// frecuencia ordenan la revisión, no ponderan.
/// </summary>
public sealed class EvaluacionCapacidadDeshacer : IEvaluacionMetrica
{
    public const int PasoEvaluacion = 0, PasoResultados = 1;
    public const int MaximoTareas = 1000, MaximoTexto = 200, MaximoObservacion = 3000;
    public static readonly string[] Niveles = ["Alta", "Media", "Baja"];

    public const string MensajeInventarioIncompleto = "El inventario debe incluir system, modules y tasks.";
    public const string MensajeModulos = "Los módulos no son válidos.";
    public const string MensajeTarea = "Cada tarea necesita un identificador único, módulo, nombre y pasos o referencia al manual; criticidad y frecuencia, si se indican, deben ser Alta, Media o Baja.";
    public const string MensajeSinTareas = "Cargue el inventario previo para continuar.";
    public const string MensajeResponderAnteriores = "Responda las dos preguntas anteriores.";

    private EstadoCapacidadDeshacer _e;

    private EvaluacionCapacidadDeshacer(EstadoCapacidadDeshacer e) => _e = e;

    public EstadoCapacidadDeshacer Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => _e.MetricaId;

    /// <summary>Evaluación sin inventario (no hay alcance configurado).</summary>
    public static EvaluacionCapacidadDeshacer Vacia(Guid ejecucionId, string metricaId, string fecha) =>
        new(new EstadoCapacidadDeshacer(ejecucionId, metricaId, "", "", "", ValidarFecha(fecha), null, [], [], PasoEvaluacion, false, false));

    /// <summary>
    /// <c>normalizeScope</c> + <c>fresh</c>: valida el inventario previo, descarta las tareas con <c>prioritized:false</c>
    /// y abre una evaluación sin respuestas.
    /// </summary>
    public static EvaluacionCapacidadDeshacer Crear(Guid ejecucionId, string metricaId, string? sistema, string? fuente, OrigenAlcance? origen,
        IReadOnlyList<ModuloDeshacer>? modulos, IReadOnlyList<DatosTareaDeshacer>? tareas, string fecha)
    {
        if (sistema is null || modulos is null || tareas is null) throw new ErrorDominio(MensajeInventarioIncompleto);
        if (!modulos.All(m => m is not null && !string.IsNullOrEmpty(m.Id) && !string.IsNullOrWhiteSpace(m.Nombre))
            || modulos.Select(m => m.Id).Distinct(StringComparer.Ordinal).Count() != modulos.Count)
            throw new ErrorDominio(MensajeModulos);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var lista = new List<TareaDeshacer>();
        foreach (var t in tareas.Where(t => t is null || t.Priorizada != false))
        {
            var manual = UrlWeb(t?.ManualUrl);
            var consulta = string.IsNullOrWhiteSpace(t?.Consulta) ? null : t.Consulta.Trim();
            var pasos = t?.Pasos ?? [];
            if (t is null || string.IsNullOrEmpty(t.Id) || ids.Contains(t.Id) || string.IsNullOrWhiteSpace(t.Nombre)
                || !modulos.Any(m => m.Id == t.Modulo) || !NivelValido(t.Criticidad) || !NivelValido(t.Frecuencia)
                || (pasos.Count == 0 && manual is null && consulta is null) || !pasos.All(p => !string.IsNullOrWhiteSpace(p)))
                throw new ErrorDominio(MensajeTarea);
            ids.Add(t.Id);
            lista.Add(new TareaDeshacer(t.Id, t.Modulo!, Texto.Opcional(t.Nombre, MaximoTexto), t.Criticidad ?? "", t.Frecuencia ?? "",
                pasos.Select(p => p!.Trim()).ToList(), t.Captura, t.Captura is not null && t.CapturaReferencia, null, null, null, "",
                manual, consulta));
        }
        if (lista.Count > MaximoTareas) throw new ErrorDominio("El inventario supera el máximo de tareas admitidas.");
        var f = string.IsNullOrWhiteSpace(fuente) ? "Inventario previo" : fuente.Trim();
        return new(new EstadoCapacidadDeshacer(ejecucionId, metricaId, Texto.Opcional(sistema, MaximoTexto), f, "", ValidarFecha(fecha), origen,
            modulos.Select(m => new ModuloDeshacer(m.Id, m.Nombre.Trim())).ToList(), lista, PasoEvaluacion, false, false));
    }

    public static EvaluacionCapacidadDeshacer Rehidratar(EstadoCapacidadDeshacer e) =>
        new(e ?? throw new ErrorDominio("Estado de UOp-6-S vacío."));

    // ───────────── Reglas por tarea ─────────────

    /// <summary><c>complete(t)</c>: deshacer y confirmar respondidas y, si ambas son No, la necesidad.</summary>
    public static bool TareaCompleta(TareaDeshacer t) =>
        t.Deshacer is not null && t.Confirmar is not null && (!(t.Deshacer == false && t.Confirmar == false) || t.Necesita is not null);

    /// <summary><c>protectedTask(t)</c>: permite deshacer o pide confirmación (cuenta en A).</summary>
    public static bool Protegida(TareaDeshacer t) => t.Deshacer == true || t.Confirmar == true;

    /// <summary><c>included(t)</c>: cuenta en B.</summary>
    public static bool Incluida(TareaDeshacer t) => Protegida(t) || t.Necesita == true;

    // ───────────── Consultas ─────────────

    /// <summary><c>stats()</c>.</summary>
    public (int Total, int Respondidas, int Pendientes, int A, int B, int SinProteccion, int FueraDeB) Conteos()
    {
        var ts = _e.Tareas;
        var hechas = ts.Where(TareaCompleta).ToList();
        var a = hechas.Count(Protegida);
        var b = hechas.Count(Incluida);
        return (ts.Count, hechas.Count, ts.Count - hechas.Count, a, b, b - a, hechas.Count(t => !Incluida(t)));
    }

    public bool Completa => _e.Tareas.Count > 0 && _e.Tareas.All(TareaCompleta);

    public bool TieneDatos => _e.Modificado || _e.Evaluador.Length > 0
        || _e.Tareas.Any(t => t.Deshacer is not null || t.Confirmar is not null || t.Observacion.Length > 0);

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var c = Conteos();
        return ResultadoMedida.Proporcion(c.A, c.B);
    }

    public TareaDeshacer Tarea(string id) =>
        _e.Tareas.FirstOrDefault(t => t.Id == id) ?? throw new ErrorDominio("La tarea no existe.");

    // ───────────── Acciones ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    /// <summary><c>go(step)</c>: Resultados exige tareas y todas respondidas.</summary>
    public void Navegar(int paso)
    {
        if (paso is not (PasoEvaluacion or PasoResultados)) throw new ErrorDominio("La etapa no existe.");
        if (paso == PasoResultados)
        {
            var c = Conteos();
            if (c.Total == 0) throw new ErrorDominio(MensajeSinTareas);
            if (c.Pendientes > 0) throw new ErrorDominio($"Responda las {c.Pendientes} tareas que faltan antes de continuar.");
        }
        _e = _e with { Paso = paso };
    }

    /// <summary>Evaluador y fecha; <c>null</c> conserva el valor actual. El sistema proviene del inventario (solo lectura).</summary>
    public void DefinirDatos(string? evaluador, string? fecha) =>
        _e = _e with
        {
            Evaluador = evaluador is null ? _e.Evaluador : Texto.Opcional(evaluador, MaximoTexto),
            Fecha = fecha is null ? _e.Fecha : ValidarFecha(fecha),
            Modificado = true
        };

    /// <summary>
    /// Respuesta Sí/No. Si deshacer y confirmar dejan de ser ambas No, se borra la necesidad. La necesidad solo se
    /// pregunta cuando ambas son No.
    /// </summary>
    public void Responder(string tareaId, PreguntaDeshacer pregunta, bool valor)
    {
        var t = Tarea(tareaId);
        t = pregunta switch
        {
            PreguntaDeshacer.Deshacer => t with { Deshacer = valor },
            PreguntaDeshacer.Confirmar => t with { Confirmar = valor },
            PreguntaDeshacer.Necesita when t.Deshacer == false && t.Confirmar == false => t with { Necesita = valor },
            PreguntaDeshacer.Necesita => throw new ErrorDominio(MensajeResponderAnteriores),
            _ => throw new ErrorDominio("Pregunta no válida.")
        };
        if (t.Deshacer != false || t.Confirmar != false) t = t with { Necesita = null };
        Reemplazar(t);
        if (_e.Paso == PasoResultados && !Completa) _e = _e with { Paso = PasoEvaluacion };
    }

    public void Observar(string tareaId, string? observacion) =>
        Reemplazar(Tarea(tareaId) with { Observacion = Texto.Opcional(observacion, MaximoObservacion) });

    /// <summary>
    /// «Nueva evaluación»: borra respuestas, observaciones y datos del evaluador; conserva tareas, capturas y pasos.
    /// </summary>
    public void NuevaEvaluacion(string fecha) =>
        _e = _e with
        {
            Evaluador = "", Fecha = ValidarFecha(fecha), Paso = PasoEvaluacion, Modificado = false,
            Tareas = _e.Tareas.Select(t => t with { Deshacer = null, Confirmar = null, Necesita = null, Observacion = "" }).ToList()
        };

    private static bool NivelValido(string? nivel) => string.IsNullOrEmpty(nivel) || Niveles.Contains(nivel);

    private static string? UrlWeb(string? url) =>
        Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp)
            ? u.OriginalString : null;

    private static string ValidarFecha(string fecha)
    {
        var f = (fecha ?? "").Trim();
        if (f.Length == 0) return "";
        if (!DateOnly.TryParseExact(f, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ErrorDominio("La fecha no es válida.");
        return f;
    }

    private void Reemplazar(TareaDeshacer t) =>
        _e = _e with { Tareas = _e.Tareas.Select(x => x.Id == t.Id ? t : x).ToList(), Modificado = true };
}
