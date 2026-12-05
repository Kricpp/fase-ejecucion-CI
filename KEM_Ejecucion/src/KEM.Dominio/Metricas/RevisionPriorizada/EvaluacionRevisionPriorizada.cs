using System.Text.Json;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.RevisionPriorizada;

// Incremento 7 · mecánica común de los prototipos UAp-2-S, UAp-3-S, ULe-3-S y UOp-2-G: preparar el alcance (consultar,
// priorizar, seleccionar, confirmar), responder cada elemento y calcular X = A / B. Lo propio de cada métrica
// (preguntas, opciones y qué opción cuenta en A, sale de B o exige justificación) llega en ReglasRevision.

public sealed record OpcionRevision(string Valor, string Texto, bool CuentaA = false, bool ExcluyeB = false, bool RequiereJustificacion = false);

public sealed record PreguntaRevision(string Id, string Texto, IReadOnlyList<OpcionRevision> Opciones);

/// <param name="Cargas">Consultas previas del alcance (p. ej. «Consultar mensajes» y «Consultar clasificación»).</param>
/// <param name="ExigePriorizar">La selección se crea con «Priorizar»; si no, el alcance llega preseleccionado.</param>
/// <param name="ConfirmaAlComenzar">«Confirmar y revisar» confirma la selección (UAp-3-S); si no, hay casilla de confirmación.</param>
/// <param name="AnotacionSoloFavorable">Observación y captura solo con una respuesta que cuenta en A (UAp-3-S).</param>
/// <param name="AdmiteEvidencia">Permite adjuntar una captura por elemento.</param>
/// <param name="ObservacionSalvoExcluida">La observación se admite salvo con una respuesta que excluye de B (UOp-3-S).</param>
/// <param name="EvidenciaSoloFavorable">La captura solo se admite con una respuesta que cuenta en A (UOp-3-S).</param>
/// <param name="PermiteAgregar">El evaluador puede añadir elementos al inventario (UOp-3-S «+ Añadir función»).</param>
public sealed record ReglasRevision(
    string MetricaId,
    IReadOnlyList<PreguntaRevision> Preguntas,
    int Cargas,
    bool ExigePriorizar,
    bool ConfirmaAlComenzar,
    bool AnotacionSoloFavorable,
    bool AdmiteEvidencia,
    string MensajeSinSeleccion = "Selecciona al menos un elemento.",
    bool ObservacionSalvoExcluida = false,
    bool EvidenciaSoloFavorable = false,
    bool PermiteAgregar = false);

/// <summary>Elemento priorizado. <c>Datos</c> conserva íntegro el objeto original del prototipo.</summary>
public sealed record ItemRevision(string Id, IReadOnlyList<string> Preguntas, JsonElement Datos)
{
    public string Texto(string campo) =>
        Datos.ValueKind == JsonValueKind.Object && Datos.TryGetProperty(campo, out var v)
            ? v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ValueKind == JsonValueKind.Null ? "" : v.GetRawText()
            : "";
}

public sealed record EvidenciaRevision(Guid Id, string Nombre);

public sealed record RespuestaItem(
    IReadOnlyDictionary<string, string> Valores,
    string Justificacion = "",
    string Observacion = "",
    EvidenciaRevision? Evidencia = null)
{
    public static RespuestaItem Vacia { get; } = new(new Dictionary<string, string>());
    public string? Valor(string pregunta) => Valores.TryGetValue(pregunta, out var v) ? v : null;
}

public sealed record EstadoRevisionPriorizada(
    Guid EjecucionId,
    string MetricaId,
    string Sistema,
    OrigenAlcance? Origen,
    IReadOnlyList<ItemRevision> Items,
    int Cargas,
    bool Priorizada,
    IReadOnlyList<string> Seleccion,
    bool Confirmada,
    int Paso,
    string? ItemActual,
    IReadOnlyDictionary<string, RespuestaItem> Respuestas,
    bool IndicacionesVistas,
    bool Modificado,
    string? Acceso = null);

public sealed class EvaluacionRevisionPriorizada : IEvaluacionMetrica
{
    public const int PasoAlcance = 1, PasoRevision = 2, PasoResultado = 3;
    public const int MaximoElementos = 500, MaximoJustificacion = 1000, MaximoObservacion = 1500;

    private EstadoRevisionPriorizada _e;

    private EvaluacionRevisionPriorizada(ReglasRevision reglas, EstadoRevisionPriorizada e) => (Reglas, _e) = (reglas, e);

    public ReglasRevision Reglas { get; }
    public EstadoRevisionPriorizada Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => _e.MetricaId;

    public static EvaluacionRevisionPriorizada Crear(ReglasRevision reglas, Guid ejecucionId, string sistema, OrigenAlcance? origen,
        IReadOnlyList<ItemRevision> items)
    {
        if (items.Count > MaximoElementos) throw new ErrorDominio("El alcance supera el máximo de elementos admitidos.");
        if (items.Select(i => i.Id).Distinct(StringComparer.Ordinal).Count() != items.Count || items.Any(i => string.IsNullOrWhiteSpace(i.Id)))
            throw new ErrorDominio("Cada elemento del alcance requiere un identificador único.");
        var conocidas = reglas.Preguntas.Select(p => p.Id).ToHashSet();
        if (items.Any(i => i.Preguntas.Count == 0 || i.Preguntas.Any(p => !conocidas.Contains(p))))
            throw new ErrorDominio("El alcance contiene un elemento sin preguntas aplicables.");
        IReadOnlyList<string> seleccion = reglas.ExigePriorizar ? [] : items.Select(i => i.Id).ToList();
        return new(reglas, new EstadoRevisionPriorizada(ejecucionId, reglas.MetricaId, sistema, origen, items, 0, false, seleccion,
            false, PasoAlcance, null, new Dictionary<string, RespuestaItem>(), false, false));
    }

    public static EvaluacionRevisionPriorizada Rehidratar(ReglasRevision reglas, EstadoRevisionPriorizada e) => new(reglas, e);

    // ───────────── Consultas y reglas ─────────────

    public IEnumerable<ItemRevision> Seleccionados() => _e.Items.Where(i => _e.Seleccion.Contains(i.Id));

    public RespuestaItem RespuestaDe(string itemId) => _e.Respuestas.GetValueOrDefault(itemId) ?? RespuestaItem.Vacia;

    private IReadOnlyList<OpcionRevision>? Elegidas(ItemRevision item)
    {
        var r = RespuestaDe(item.Id);
        var lista = new List<OpcionRevision>();
        foreach (var id in item.Preguntas)
        {
            var o = Pregunta(id).Opciones.FirstOrDefault(x => x.Valor == r.Valor(id));
            if (o is null || (o.RequiereJustificacion && string.IsNullOrWhiteSpace(r.Justificacion))) return null;
            lista.Add(o);
        }
        return lista;
    }

    public bool Contestado(ItemRevision item) => Elegidas(item) is not null;
    public bool Cumple(ItemRevision item) => Elegidas(item) is { } o && o.All(x => x.CuentaA);
    public bool Excluido(ItemRevision item) => Elegidas(item) is { } o && o.Any(x => x.ExcluyeB);

    private bool AlcanceListo => _e.Cargas >= Reglas.Cargas && (!Reglas.ExigePriorizar || _e.Priorizada) && _e.Seleccion.Count > 0;

    public bool Permitido(int paso) => paso switch
    {
        PasoAlcance => true,
        PasoRevision => AlcanceListo && _e.Confirmada,
        PasoResultado => AlcanceListo && _e.Confirmada && Seleccionados().All(Contestado),
        _ => false
    };

    public bool Completa => Permitido(PasoResultado);

    public bool TieneDatos => _e.Modificado;

    /// <summary>A = elementos que cumplen; B = seleccionados menos los que la respuesta excluye.</summary>
    public (int A, int B) Conteos()
    {
        var s = Seleccionados().ToList();
        return (s.Count(Cumple), s.Count - s.Count(Excluido));
    }

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var (a, b) = Conteos();
        return ResultadoMedida.Proporcion(a, b);
    }

    public IEnumerable<Guid> Evidencias() => _e.Respuestas.Values.Where(r => r.Evidencia is not null).Select(r => r.Evidencia!.Id);

    // ───────────── Alcance ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    /// <summary>Consulta del alcance precalculado, en orden (simulada: no extrae ni clasifica nada).</summary>
    public void Cargar()
    {
        if (_e.Cargas >= Reglas.Cargas) return;
        Cambiar(_e with { Cargas = _e.Cargas + 1 });
    }

    public void Priorizar()
    {
        if (!Reglas.ExigePriorizar) throw new ErrorDominio("Esta métrica no requiere priorización.");
        if (_e.Cargas < Reglas.Cargas) throw new ErrorDominio("Consulta primero el alcance.");
        if (_e.Priorizada) return;
        Cambiar(_e with { Priorizada = true, Seleccion = _e.Items.Select(i => i.Id).ToList(), Confirmada = false, ItemActual = null });
    }

    public void Seleccionar(string itemId, bool incluir)
    {
        ExigirSeleccionable();
        Item(itemId);
        var ids = _e.Seleccion.ToHashSet();
        if (incluir) ids.Add(itemId); else ids.Remove(itemId);
        Reseleccionar(ids);
    }

    public void SeleccionarTodos() { ExigirSeleccionable(); Reseleccionar(_e.Items.Select(i => i.Id).ToHashSet()); }

    public void LimpiarSeleccion() { ExigirSeleccionable(); Reseleccionar([]); }

    public void Confirmar(bool confirmada)
    {
        if (confirmada && !AlcanceListo) throw new ErrorDominio(Reglas.MensajeSinSeleccion);
        Cambiar(_e with { Confirmada = confirmada });
    }

    /// <summary>Botón principal de la etapa 1: pasa a la revisión desde el primer elemento.</summary>
    public void Comenzar()
    {
        if (Reglas.ConfirmaAlComenzar) Confirmar(true);
        if (!Permitido(PasoRevision)) throw new ErrorDominio("Selecciona y confirma el alcance para continuar.");
        Cambiar(_e with { Paso = PasoRevision, ItemActual = Seleccionados().First().Id });
    }

    public void Navegar(int paso, string? itemId)
    {
        if (!Permitido(paso)) throw new ErrorDominio("Completa la etapa anterior para continuar.");
        if (itemId is not null && !_e.Seleccion.Contains(itemId)) throw new ErrorDominio("El elemento no está seleccionado.");
        _e = _e with { Paso = paso, ItemActual = itemId ?? _e.ItemActual };
    }

    // ───────────── Respuestas ─────────────

    /// <summary>Dirección del ambiente evaluado (UOp-3-S «Guardar acceso»); validada por la aplicación.</summary>
    public void FijarAcceso(string? acceso) => _e = _e with { Acceso = acceso };

    /// <summary>«+ Añadir función»: el elemento entra seleccionado y la selección vuelve a requerir confirmación.</summary>
    public void Agregar(ItemRevision item)
    {
        if (!Reglas.PermiteAgregar) throw new ErrorDominio("Esta métrica no admite añadir elementos.");
        if (_e.Items.Count >= MaximoElementos) throw new ErrorDominio("El alcance supera el máximo de elementos admitidos.");
        if (string.IsNullOrWhiteSpace(item.Id) || _e.Items.Any(i => i.Id == item.Id)) throw new ErrorDominio("El elemento ya está en el inventario.");
        if (item.Preguntas.Count == 0 || item.Preguntas.Any(p => Reglas.Preguntas.All(q => q.Id != p)))
            throw new ErrorDominio("El elemento no tiene preguntas aplicables.");
        Cambiar(_e with { Items = [.. _e.Items, item], Seleccion = [.. _e.Seleccion, item.Id], Confirmada = false, ItemActual = null });
    }

    public IReadOnlyList<Guid> Responder(string itemId, string preguntaId, string valor)
    {
        var item = Revisable(itemId);
        if (!item.Preguntas.Contains(preguntaId) || Pregunta(preguntaId).Opciones.All(o => o.Valor != valor))
            throw new ErrorDominio("Selecciona una respuesta válida.");
        var r = RespuestaDe(itemId);
        var nueva = r with { Valores = new Dictionary<string, string>(r.Valores) { [preguntaId] = valor } };
        var liberadas = new List<Guid>();
        if (Reglas.AnotacionSoloFavorable && !Favorable(item, nueva))
        {
            if (nueva.Evidencia is not null) liberadas.Add(nueva.Evidencia.Id);
            nueva = nueva with { Observacion = "", Evidencia = null };
        }
        if (Reglas.ObservacionSalvoExcluida && Excluye(item, nueva)) nueva = nueva with { Observacion = "" };
        if (Reglas.EvidenciaSoloFavorable && !Favorable(item, nueva) && nueva.Evidencia is not null)
        {
            liberadas.Add(nueva.Evidencia.Id);
            nueva = nueva with { Evidencia = null };
        }
        Guardar(itemId, nueva);
        return liberadas;
    }

    public void Anotar(string itemId, string? justificacion, string? observacion)
    {
        var item = Revisable(itemId);
        var r = RespuestaDe(itemId);
        if (justificacion is not null) r = r with { Justificacion = Dominio.Metricas.Comun.Texto.Opcional(justificacion, MaximoJustificacion) };
        if (observacion is not null)
        {
            ExigirAnotable(item, r);
            if (Reglas.ObservacionSalvoExcluida && (Excluye(item, r) || !item.Preguntas.All(p => r.Valor(p) is not null)))
                throw new ErrorDominio("La observación se registra cuando la función se puede o se debería poder personalizar.");
            r = r with { Observacion = Dominio.Metricas.Comun.Texto.Opcional(observacion, MaximoObservacion) };
        }
        Guardar(itemId, r);
    }

    /// <summary>«No pude comprobarlo · dejar pendiente»: quita la respuesta; no se interpreta como incumplimiento.</summary>
    public IReadOnlyList<Guid> DejarPendiente(string itemId)
    {
        Revisable(itemId);
        var r = RespuestaDe(itemId);
        var vacia = r with { Valores = new Dictionary<string, string>() };
        var liberadas = new List<Guid>();
        if (Reglas.AnotacionSoloFavorable || Reglas.EvidenciaSoloFavorable)
        {
            if (r.Evidencia is not null) liberadas.Add(r.Evidencia.Id);
            vacia = RespuestaItem.Vacia;
        }
        Guardar(itemId, vacia);
        return liberadas;
    }

    public IReadOnlyList<Guid> AdjuntarEvidencia(string itemId, EvidenciaRevision evidencia)
    {
        var item = Revisable(itemId);
        if (!Reglas.AdmiteEvidencia) throw new ErrorDominio("Esta métrica no admite capturas.");
        var r = RespuestaDe(itemId);
        ExigirAnotable(item, r);
        if (Reglas.EvidenciaSoloFavorable && !Favorable(item, r))
            throw new ErrorDominio("La captura adicional se registra cuando la función se puede personalizar.");
        Guardar(itemId, r with { Evidencia = evidencia });
        return r.Evidencia is null ? [] : [r.Evidencia.Id];
    }

    public IReadOnlyList<Guid> QuitarEvidencia(string itemId)
    {
        Revisable(itemId);
        var r = RespuestaDe(itemId);
        if (r.Evidencia is null) return [];
        Guardar(itemId, r with { Evidencia = null });
        return [r.Evidencia.Id];
    }

    // ───────────── Auxiliares ─────────────

    private bool Favorable(ItemRevision item, RespuestaItem r) =>
        item.Preguntas.All(p => Pregunta(p).Opciones.FirstOrDefault(o => o.Valor == r.Valor(p))?.CuentaA == true);

    private bool Excluye(ItemRevision item, RespuestaItem r) =>
        item.Preguntas.Any(p => Pregunta(p).Opciones.FirstOrDefault(o => o.Valor == r.Valor(p))?.ExcluyeB == true);

    private void ExigirAnotable(ItemRevision item, RespuestaItem r)
    {
        if (Reglas.AnotacionSoloFavorable && !Favorable(item, r))
            throw new ErrorDominio("La observación y la captura se registran cuando la respuesta es «Sí».");
    }

    private PreguntaRevision Pregunta(string id) => Reglas.Preguntas.First(p => p.Id == id);

    private ItemRevision Item(string id) =>
        _e.Items.FirstOrDefault(i => i.Id == id) ?? throw new ErrorDominio("El elemento no existe en el alcance.");

    private ItemRevision Revisable(string id)
    {
        if (!Permitido(PasoRevision)) throw new ErrorDominio("Selecciona y confirma el alcance antes de responder.");
        var item = Item(id);
        if (!_e.Seleccion.Contains(id)) throw new ErrorDominio("El elemento no está seleccionado.");
        return item;
    }

    private void ExigirSeleccionable()
    {
        if (_e.Cargas < Reglas.Cargas || (Reglas.ExigePriorizar && !_e.Priorizada))
            throw new ErrorDominio("Prioriza el alcance antes de ajustar la selección.");
    }

    private void Reseleccionar(HashSet<string> ids) => Cambiar(_e with
    {
        Seleccion = _e.Items.Where(i => ids.Contains(i.Id)).Select(i => i.Id).ToList(),
        Confirmada = false,
        ItemActual = null
    });

    private void Guardar(string itemId, RespuestaItem r) => Cambiar(_e with
    {
        Respuestas = new Dictionary<string, RespuestaItem>(_e.Respuestas) { [itemId] = r },
        ItemActual = itemId
    });

    private void Cambiar(EstadoRevisionPriorizada nuevo)
    {
        _e = nuevo with { Modificado = true };
        if (!Permitido(_e.Paso)) _e = _e with { Paso = Permitido(PasoRevision) ? PasoRevision : PasoAlcance };
    }
}
