using System.Globalization;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.InterfazAutoexplicativa;

/// <summary>Resultado de un paso (objeto <c>statuses</c> del prototipo L_M4).</summary>
public enum ResultadoPaso
{
    /// <summary>solo · «Sin ayuda» (único que cuenta en A).</summary>
    SinAyuda,
    /// <summary>help · «Con ayuda».</summary>
    ConAyuda,
    /// <summary>incomplete · «No completado».</summary>
    NoCompletado
}

public sealed record ModuloTareas(string Id, string Nombre);

/// <summary>
/// Tarea priorizada con sus pasos y, opcionalmente, un dato, una captura de referencia y el enlace a la página de soporte
/// que se ofrece como ayuda (<see cref="Ayuda"/>; se abre en una pestaña nueva).
/// </summary>
public sealed record TareaPasos(
    string Id, string Modulo, string Nombre, string Criticidad, string Frecuencia,
    IReadOnlyList<string> Pasos, string? Dato, ImagenRef? Captura, string? Ayuda = null,
    IReadOnlyList<AyudaPaso>? AyudasPaso = null);

/// <summary>
/// Ayuda específica de un paso: texto, identificador y las imágenes preparadas para ese paso (las referidas que no
/// estén disponibles se identifican por su nombre). Solo se muestra después de registrar que se utilizó.
/// </summary>
public sealed record AyudaPaso(string Texto, string? CapturaUrl = null, string? Id = null,
    IReadOnlyList<ImagenRef>? Imagenes = null, IReadOnlyList<string>? ImagenesFaltantes = null);

/// <summary>
/// Registro del evaluador por tarea: resultado por paso (null = «Pendiente de observar»), ayuda consultada por paso
/// (permanente) y observaciones. Se conserva aunque la tarea se deseleccione (como el prototipo).
/// </summary>
public sealed record RegistroTareaPasos(
    string TareaId, IReadOnlyList<ResultadoPaso?> Resultados, IReadOnlyList<bool> AyudaConsultada, string Observacion);

/// <summary>Instantánea persistida (D-31).</summary>
public sealed record EstadoInterfazAutoexplicativa(
    Guid EjecucionId,
    string MetricaId,
    string Sistema,
    string Fuente,
    OrigenAlcance? Origen,
    IReadOnlyList<ModuloTareas> Modulos,
    IReadOnlyList<TareaPasos> Tareas,
    IReadOnlyList<string> Seleccionadas,
    string Participante,
    string Evaluador,
    string Fecha,
    bool PrimeraExperiencia,
    IReadOnlyList<RegistroTareaPasos> Registros,
    int Paso,
    int Indice,
    bool IndicacionesVistas,
    bool Modificado,
    string? SistemaUrl = null,
    string? SoporteUrl = null);

/// <summary>
/// ULe-4-S · Interfaz autoexplicativa (L_M4). Unidad de conteo: pasos de las tareas seleccionadas.
/// A = pasos «Sin ayuda»; B = total de pasos; X = A/B. Revelar la ayuda de un paso la marca como consultada de forma
/// permanente y borra un «Sin ayuda» previo; un paso con ayuda consultada no admite «Sin ayuda».
/// </summary>
public sealed class EvaluacionInterfazAutoexplicativa : IEvaluacionMetrica
{
    public const int PasoPreparacion = 0, PasoEvaluacion = 1, PasoResultados = 2;
    public const int MaximoTareas = 200, MaximoPasos = 50, MaximoTexto = 200, MaximoObservacion = 3000;

    public const string MensajeInicio = "Selecciona tareas y confirma que es la primera experiencia del participante.";
    public const string MensajeCalculo = "Completa el registro de todos los pasos antes de calcular.";
    public const string MensajeAyudaConsultada = "Las instrucciones consultadas no pueden marcarse como «Sin ayuda».";

    private EstadoInterfazAutoexplicativa _e;

    private EvaluacionInterfazAutoexplicativa(EstadoInterfazAutoexplicativa e) => _e = e;

    public EstadoInterfazAutoexplicativa Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => _e.MetricaId;

    /// <summary>
    /// <c>setScope</c>: valida el inventario (ids únicos, nombre, ≥ 1 paso) y selecciona las tareas priorizadas.
    /// </summary>
    public static EvaluacionInterfazAutoexplicativa Crear(Guid ejecucionId, string metricaId, string sistema, string fuente,
        OrigenAlcance? origen, IEnumerable<ModuloTareas> modulos, IEnumerable<(TareaPasos Tarea, bool Priorizada)> tareas, string fechaHoy,
        string? sistemaUrl = null, string? soporteUrl = null)
    {
        var mods = (modulos ?? []).ToList();
        if (mods.Any(m => string.IsNullOrWhiteSpace(m.Id) || string.IsNullOrWhiteSpace(m.Nombre))
            || mods.Select(m => m.Id).Distinct(StringComparer.Ordinal).Count() != mods.Count)
            throw new ErrorDominio("Inventario no válido");
        var lista = new List<TareaPasos>();
        var priorizadas = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (t, prioritaria) in tareas ?? [])
        {
            if (string.IsNullOrWhiteSpace(t.Id) || !ids.Add(t.Id) || string.IsNullOrWhiteSpace(t.Nombre)
                || t.Pasos is null || t.Pasos.Count == 0 || t.Pasos.Count > MaximoPasos || t.Pasos.Any(string.IsNullOrWhiteSpace))
                throw new ErrorDominio("Inventario no válido");
            if (t.AyudasPaso is { } ay && (ay.Count != t.Pasos.Count || ay.Any(x => x is null || string.IsNullOrWhiteSpace(x.Texto))))
                throw new ErrorDominio("La ayuda por paso debe tener un texto para cada paso de la tarea.");
            lista.Add(t with
            {
                Nombre = t.Nombre.Trim(), Modulo = (t.Modulo ?? "").Trim(), Criticidad = (t.Criticidad ?? "").Trim(),
                Frecuencia = (t.Frecuencia ?? "").Trim(), Pasos = t.Pasos.Select(p => p.Trim()).ToList(),
                Dato = string.IsNullOrWhiteSpace(t.Dato) ? null : t.Dato.Trim(),
                Ayuda = UrlWeb(t.Ayuda),
                AyudasPaso = t.AyudasPaso?.Select(x => x with { Texto = x.Texto.Trim(), CapturaUrl = UrlWeb(x.CapturaUrl) }).ToList()
            });
            if (prioritaria) priorizadas.Add(t.Id);
        }
        if (lista.Count > MaximoTareas) throw new ErrorDominio("El alcance supera el máximo de tareas admitidas.");
        var e = new EstadoInterfazAutoexplicativa(ejecucionId, metricaId, (sistema ?? "").Trim(), (fuente ?? "").Trim(), origen,
            mods, lista, priorizadas, "", "", ValidarFecha(fechaHoy), true, RegistrosVacios(lista),
            PasoPreparacion, 0, false, false, UrlWeb(sistemaUrl), UrlWeb(soporteUrl));
        return new(e);
    }

    public static EvaluacionInterfazAutoexplicativa Rehidratar(EstadoInterfazAutoexplicativa e) =>
        new(e ?? throw new ErrorDominio("Estado de ULe-4-S vacío."));

    private static List<RegistroTareaPasos> RegistrosVacios(IEnumerable<TareaPasos> tareas) =>
        tareas.Select(t => new RegistroTareaPasos(t.Id, t.Pasos.Select(_ => (ResultadoPaso?)null).ToList(),
            t.Pasos.Select(_ => false).ToList(), "")).ToList();

    // ───────────── Consultas ─────────────

    /// <summary><c>tasks()</c>: tareas seleccionadas en el orden del alcance.</summary>
    public IReadOnlyList<TareaPasos> TareasSeleccionadas() =>
        _e.Tareas.Where(t => _e.Seleccionadas.Contains(t.Id)).ToList();

    public RegistroTareaPasos Registro(string tareaId) =>
        _e.Registros.FirstOrDefault(r => r.TareaId == tareaId) ?? throw new ErrorDominio("La tarea no existe.");

    /// <summary><c>stats()</c>: A (sin ayuda), B (pasos), con ayuda, no completados y pendientes.</summary>
    public (int A, int B, int ConAyuda, int NoCompletados, int Pendientes) Conteos()
    {
        int a = 0, b = 0, h = 0, n = 0, p = 0;
        foreach (var t in TareasSeleccionadas())
            foreach (var r in Registro(t.Id).Resultados)
            {
                b++;
                switch (r)
                {
                    case ResultadoPaso.SinAyuda: a++; break;
                    case ResultadoPaso.ConAyuda: h++; break;
                    case ResultadoPaso.NoCompletado: n++; break;
                    default: p++; break;
                }
            }
        return (a, b, h, n, p);
    }

    /// <summary>Reglas de <c>go(stage)</c>.</summary>
    public bool Permitido(int paso) => paso switch
    {
        PasoPreparacion => true,
        PasoEvaluacion => _e.Seleccionadas.Count > 0 && _e.PrimeraExperiencia,
        PasoResultados => Conteos() is { Pendientes: 0, B: > 0 },
        _ => false
    };

    public bool Completa => Conteos() is { Pendientes: 0, B: > 0 };

    public bool TieneDatos => _e.Modificado || _e.Participante.Length > 0 || _e.Evaluador.Length > 0
        || _e.Registros.Any(r => r.Resultados.Any(x => x is not null) || r.AyudaConsultada.Any(x => x) || r.Observacion.Length > 0);

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var c = Conteos();
        return ResultadoMedida.Proporcion(c.A, c.B);
    }

    // ───────────── Preparación ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    /// <summary>Datos de la evaluación; un valor <c>null</c> conserva el actual (cada campo se guarda por separado).</summary>
    public void DefinirDatos(string? participante, string? evaluador, string? fecha) =>
        _e = _e with
        {
            Participante = participante is null ? _e.Participante : Texto.Opcional(participante, MaximoTexto),
            Evaluador = evaluador is null ? _e.Evaluador : Texto.Opcional(evaluador, MaximoTexto),
            Fecha = fecha is null ? _e.Fecha : ValidarFecha(fecha),
            Modificado = true
        };

    public void DefinirPrimeraExperiencia(bool valor) => _e = _e with { PrimeraExperiencia = valor, Modificado = true };

    /// <summary>Cambiar la selección reinicia el índice a 0 (como el prototipo); las respuestas se conservan.</summary>
    public void Seleccionar(string tareaId, bool seleccionada)
    {
        if (_e.Tareas.All(t => t.Id != tareaId)) throw new ErrorDominio("La tarea no existe.");
        var sel = _e.Seleccionadas.Where(id => id != tareaId).ToList();
        if (seleccionada) sel.Add(tareaId);
        _e = _e with { Seleccionadas = sel, Indice = 0, Modificado = true };
        if (_e.Paso == PasoEvaluacion && sel.Count == 0) _e = _e with { Paso = PasoPreparacion };
        if (_e.Paso == PasoResultados && !Permitido(PasoResultados)) _e = _e with { Paso = PasoEvaluacion };
    }

    // ───────────── Evaluación ─────────────

    /// <summary><c>go(stage)</c> e índice de tarea (selector, anterior/siguiente).</summary>
    public void Navegar(int paso, int? indice)
    {
        if (!Permitido(paso)) throw new ErrorDominio(paso == PasoResultados ? MensajeCalculo : MensajeInicio);
        var i = indice ?? _e.Indice;
        if (i < 0 || i >= Math.Max(1, TareasSeleccionadas().Count)) throw new ErrorDominio("La tarea no existe.");
        _e = _e with { Paso = paso, Indice = i };
    }

    /// <summary>Selector «Pendiente de observar / Sin ayuda / Con ayuda / No completado».</summary>
    public void Responder(string tareaId, int paso, ResultadoPaso? resultado)
    {
        var (_, r) = TareaActiva(tareaId, paso);
        if (resultado is { } v && !Enum.IsDefined(v)) throw new ErrorDominio("Selecciona un resultado válido.");
        if (resultado == ResultadoPaso.SinAyuda && r.AyudaConsultada[paso]) throw new ErrorDominio(MensajeAyudaConsultada);
        Reemplazar(r with { Resultados = r.Resultados.Select((x, i) => i == paso ? resultado : x).ToList() });
    }

    /// <summary>
    /// <c>reveal(i)</c> («Mostrar ayuda de este paso»): la ayuda queda consultada y el paso se registra automáticamente
    /// como «Con ayuda» si estaba pendiente o «Sin ayuda»; «Con ayuda» y «No completado» se conservan.
    /// </summary>
    public void MostrarAyuda(string tareaId, int paso)
    {
        var (_, r) = TareaActiva(tareaId, paso);
        // Pedir ayuda no es completar el paso: solo se retira un «Sin ayuda» previo; el evaluador registra lo observado.
        var resultados = r.Resultados.Select((x, i) => i == paso && x == ResultadoPaso.SinAyuda ? null : x).ToList();
        Reemplazar(r with { Resultados = resultados, AyudaConsultada = r.AyudaConsultada.Select((x, i) => x || i == paso).ToList() });
    }

    /// <summary>
    /// «Necesito ayuda» (vista del participante): revela la ayuda del primer paso sin registrar. Devuelve su índice o
    /// null si todos están registrados («El evaluador revisará contigo el punto donde necesitas ayuda.»).
    /// </summary>
    public int? SolicitarAyuda(string tareaId)
    {
        var r = Registro(TareaSeleccionada(tareaId).Id);
        var i = r.Resultados.ToList().FindIndex(x => x is null);
        if (i < 0) return null;
        MostrarAyuda(tareaId, i);
        return i;
    }

    public void Observar(string tareaId, string? observacion)
    {
        var r = Registro(TareaSeleccionada(tareaId).Id);
        Reemplazar(r with { Observacion = Texto.Opcional(observacion, MaximoObservacion) });
    }

    /// <summary>
    /// «Nueva evaluación»: borra el registro (participante, respuestas, ayudas, observaciones) y conserva el alcance con
    /// todas sus tareas seleccionadas (comportamiento de <c>confirm-reset</c>).
    /// </summary>
    public void NuevaEvaluacion(string fechaHoy) =>
        _e = _e with
        {
            Seleccionadas = _e.Tareas.Select(t => t.Id).ToList(),
            Participante = "", Evaluador = "", Fecha = ValidarFecha(fechaHoy), PrimeraExperiencia = true,
            Registros = RegistrosVacios(_e.Tareas), Paso = PasoPreparacion, Indice = 0, Modificado = false
        };

    // ───────────── Auxiliares ─────────────

    private TareaPasos TareaSeleccionada(string tareaId)
    {
        var t = _e.Tareas.FirstOrDefault(x => x.Id == tareaId) ?? throw new ErrorDominio("La tarea no existe.");
        if (!_e.Seleccionadas.Contains(t.Id)) throw new ErrorDominio("La tarea no está seleccionada.");
        return t;
    }

    private (TareaPasos Tarea, RegistroTareaPasos Registro) TareaActiva(string tareaId, int paso)
    {
        var t = TareaSeleccionada(tareaId);
        if (paso < 0 || paso >= t.Pasos.Count) throw new ErrorDominio("El paso no existe.");
        return (t, Registro(t.Id));
    }

    private void Reemplazar(RegistroTareaPasos r) =>
        _e = _e with { Registros = _e.Registros.Select(x => x.TareaId == r.TareaId ? r : x).ToList(), Modificado = true };

    /// <summary>Solo enlaces http(s) absolutos; cualquier otro valor se descarta (no se abre).</summary>
    private static string? UrlWeb(string? url) =>
        Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp)
            ? u.OriginalString : null;

    private static string ValidarFecha(string? fecha)
    {
        var f = (fecha ?? "").Trim();
        if (f.Length == 0) return "";
        if (!DateOnly.TryParseExact(f, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw new ErrorDominio("Indica una fecha válida.");
        return f;
    }
}
