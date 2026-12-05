using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.ConsistenciaOperativa;

// Incremento 7 · UOp-1-G · Consistencia operativa (prototipo UOp-1-G_Operational_Consistency). Reglas literales del
// prototipo: agrupar las tareas (cada grupo con al menos dos), responder por grupo y marcar las tareas con diferencias.
// A = tareas inconsistentes (cada una cuenta una vez); B = tareas agrupadas; X = 1 − A / B.

public sealed record ImagenPasoOperativo(string Archivo, int Ancho, int Alto, string Url);

public sealed record PasoOperativo(string Id, int Orden, string Titulo, string Accion, string? Rama, bool Opcional,
    IReadOnlyList<ImagenPasoOperativo> Imagenes);

public sealed record TareaOperativa(string Id, string Tarea, string Grupo, string Modulo, string UrlFuente,
    IReadOnlyList<string> Notas, IReadOnlyList<PasoOperativo> Pasos);

public sealed record GrupoOperativo(string Id, string Nombre);

public sealed record RespuestaGrupo(string Eleccion, IReadOnlyList<string> Afectadas, string Nota);

public sealed record EstadoConsistenciaOperativa(
    Guid EjecucionId,
    string Sistema,
    OrigenAlcance? Origen,
    IReadOnlyList<TareaOperativa> Tareas,
    IReadOnlyList<GrupoOperativo> Grupos,
    IReadOnlyDictionary<string, string> Asignacion,
    IReadOnlyDictionary<string, RespuestaGrupo> Respuestas,
    bool Confirmada,
    int Actual,
    int SiguienteId,
    int Paso,
    bool IndicacionesVistas,
    bool Modificado);

public sealed class EvaluacionConsistenciaOperativa : IEvaluacionMetrica
{
    public const string Id = "UOp-1-G";
    public const int PasoAgrupar = 1, PasoComparar = 2, PasoResultado = 3;
    public const int MaximoNombre = 60, MaximoNota = 1500;

    /// <summary>Opciones de «¿Cuál es la situación de estas tareas respecto a su consistencia?».</summary>
    public static readonly IReadOnlyDictionary<string, string> Opciones = new Dictionary<string, string>
    {
        ["similar"] = "Se ven y se realizan de forma similar.",
        ["appearance"] = "Presentan diferencias en su apariencia.",
        ["behavior"] = "Presentan diferencias en cómo se realizan.",
        ["both"] = "Presentan diferencias en ambas.",
    };

    private EstadoConsistenciaOperativa _e;

    private EvaluacionConsistenciaOperativa(EstadoConsistenciaOperativa e) => _e = e;

    public EstadoConsistenciaOperativa Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => Id;

    private static readonly IReadOnlyList<GrupoOperativo> GruposIniciales = [new("g1", "Grupo 1"), new("g2", "Grupo 2")];

    public static EvaluacionConsistenciaOperativa Crear(Guid ejecucionId, string sistema, OrigenAlcance? origen, IReadOnlyList<TareaOperativa> tareas)
    {
        if (tareas.Select(t => t.Id).Distinct(StringComparer.Ordinal).Count() != tareas.Count || tareas.Any(t => string.IsNullOrWhiteSpace(t.Id)))
            throw new ErrorDominio("Cada tarea del alcance requiere un identificador único.");
        return new(new EstadoConsistenciaOperativa(ejecucionId, sistema, origen, tareas, GruposIniciales,
            new Dictionary<string, string>(), new Dictionary<string, RespuestaGrupo>(), false, 0, 3, PasoAgrupar, false, false));
    }

    public static EvaluacionConsistenciaOperativa Rehidratar(EstadoConsistenciaOperativa e) => new(e);

    // ───────────── Consultas ─────────────

    public IReadOnlyList<TareaOperativa> Miembros(string grupoId) =>
        _e.Tareas.Where(t => _e.Asignacion.GetValueOrDefault(t.Id) == grupoId).ToList();

    /// <summary>Máximo de grupos: la mitad de las tareas (cada grupo necesita al menos dos).</summary>
    public int MaximoGrupos => Math.Max(1, _e.Tareas.Count / 2);

    public bool GruposValidos =>
        _e.Tareas.Count > 0
        && _e.Tareas.All(t => _e.Grupos.Any(g => g.Id == _e.Asignacion.GetValueOrDefault(t.Id)))
        && _e.Grupos.All(g => Miembros(g.Id).Count >= 2);

    public bool Respondido(GrupoOperativo g) =>
        _e.Respuestas.GetValueOrDefault(g.Id) is { } a
        && (a.Eleccion == "similar" || (Opciones.ContainsKey(a.Eleccion) && a.Afectadas.Any(id => Miembros(g.Id).Any(t => t.Id == id))));

    public int GruposPendientes => _e.Grupos.Count(g => !Respondido(g));

    public IReadOnlySet<string> Inconsistentes()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in _e.Grupos)
        {
            if (!Respondido(g) || _e.Respuestas[g.Id].Eleccion == "similar") continue;
            foreach (var id in _e.Respuestas[g.Id].Afectadas)
                if (Miembros(g.Id).Any(t => t.Id == id)) set.Add(id);
        }
        return set;
    }

    public (int A, int B) Conteos() =>
        (Inconsistentes().Count, _e.Tareas.Count(t => _e.Grupos.Any(g => g.Id == _e.Asignacion.GetValueOrDefault(t.Id))));

    public bool Permitido(int paso) => paso switch
    {
        PasoAgrupar => true,
        PasoComparar => _e.Confirmada && GruposValidos,
        PasoResultado => _e.Confirmada && GruposValidos && GruposPendientes == 0,
        _ => false
    };

    public bool Completa => Permitido(PasoResultado) && Conteos().B > 0;
    public bool TieneDatos => _e.Modificado;

    public ResultadoMedida? Resultado()
    {
        if (!Permitido(PasoResultado)) return null;
        var (a, b) = Conteos();
        return ResultadoMedida.Complemento(a, b);
    }

    // ───────────── Agrupar ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    public void Asignar(string tareaId, string? grupoId)
    {
        if (_e.Tareas.All(t => t.Id != tareaId)) throw new ErrorDominio("La tarea no existe en el alcance.");
        var asignacion = new Dictionary<string, string>(_e.Asignacion);
        if (string.IsNullOrEmpty(grupoId)) asignacion.Remove(tareaId);
        else
        {
            Grupo(grupoId);
            asignacion[tareaId] = grupoId;
        }
        Invalidar(_e with { Asignacion = asignacion });
    }

    public void Renombrar(string grupoId, string nombre)
    {
        Grupo(grupoId);
        var n = (nombre ?? "").Length > MaximoNombre ? nombre![..MaximoNombre] : nombre ?? "";
        Cambiar(_e with { Grupos = _e.Grupos.Select(g => g.Id == grupoId ? g with { Nombre = n } : g).ToList() });
    }

    public void CrearGrupo()
    {
        if (_e.Grupos.Count >= MaximoGrupos) throw new ErrorDominio("No se pueden crear más grupos: cada grupo necesita al menos dos tareas.");
        var siguiente = _e.SiguienteId;
        string id;
        do id = "g" + siguiente++; while (_e.Grupos.Any(g => g.Id == id));
        Invalidar(_e with { Grupos = [.. _e.Grupos, new GrupoOperativo(id, "Grupo " + (_e.Grupos.Count + 1))], SiguienteId = siguiente });
    }

    public void EliminarGrupo(string grupoId)
    {
        Grupo(grupoId);
        if (_e.Grupos.Count == 1) throw new ErrorDominio("Debe quedar al menos un grupo.");
        Invalidar(_e with
        {
            Grupos = _e.Grupos.Where(g => g.Id != grupoId).ToList(),
            Asignacion = _e.Asignacion.Where(kv => kv.Value != grupoId).ToDictionary(kv => kv.Key, kv => kv.Value)
        });
    }

    /// <summary>«Agrupar por tipo de tarea»: grupos Registrar y Consultar según el tipo precargado de cada tarea.</summary>
    public void AgruparPorTipo() => Invalidar(_e with
    {
        Grupos = [new("registrar", "Registrar"), new("consultar", "Consultar")],
        Asignacion = _e.Tareas.ToDictionary(t => t.Id, t => t.Grupo == "Registrar" ? "registrar" : "consultar")
    });

    public void Confirmar()
    {
        if (!GruposValidos) throw new ErrorDominio("Asigna todas las tareas y deja al menos dos tareas en cada grupo.");
        Cambiar(_e with { Confirmada = true, Paso = PasoComparar });
    }

    public void Navegar(int paso, int? grupo)
    {
        if (!Permitido(paso)) throw new ErrorDominio("Completa la etapa anterior para continuar.");
        _e = _e with { Paso = paso, Actual = grupo is { } g ? Math.Clamp(g, 0, _e.Grupos.Count - 1) : _e.Actual };
    }

    // ───────────── Comparar ─────────────

    public void Responder(string grupoId, string eleccion)
    {
        Comparable(grupoId);
        if (!Opciones.ContainsKey(eleccion)) throw new ErrorDominio("Selecciona una respuesta válida.");
        var anterior = _e.Respuestas.GetValueOrDefault(grupoId);
        Guardar(grupoId, new RespuestaGrupo(eleccion,
            eleccion == "similar" ? [] : anterior?.Afectadas ?? [],
            eleccion == "similar" ? "" : anterior?.Nota ?? ""));
    }

    public void MarcarAfectada(string grupoId, string tareaId, bool afectada)
    {
        Comparable(grupoId);
        var a = _e.Respuestas.GetValueOrDefault(grupoId);
        if (a is null || a.Eleccion == "similar") throw new ErrorDominio("Selecciona primero una respuesta con diferencias.");
        if (Miembros(grupoId).All(t => t.Id != tareaId)) throw new ErrorDominio("La tarea no pertenece al grupo.");
        var lista = afectada ? a.Afectadas.Append(tareaId).Distinct().ToList() : a.Afectadas.Where(x => x != tareaId).ToList();
        Guardar(grupoId, a with { Afectadas = lista });
    }

    public void Anotar(string grupoId, string nota)
    {
        Comparable(grupoId);
        var a = _e.Respuestas.GetValueOrDefault(grupoId) ?? throw new ErrorDominio("Selecciona primero una respuesta.");
        Guardar(grupoId, a with { Nota = Texto.Opcional(nota, MaximoNota) });
    }

    /// <summary>«Dejar este grupo pendiente»: quita la respuesta del grupo.</summary>
    public void DejarPendiente(string grupoId)
    {
        Comparable(grupoId);
        var r = new Dictionary<string, RespuestaGrupo>(_e.Respuestas);
        r.Remove(grupoId);
        Cambiar(_e with { Respuestas = r });
    }

    // ───────────── Auxiliares ─────────────

    private GrupoOperativo Grupo(string id) => _e.Grupos.FirstOrDefault(g => g.Id == id) ?? throw new ErrorDominio("El grupo no existe.");

    private void Comparable(string grupoId)
    {
        if (!Permitido(PasoComparar)) throw new ErrorDominio("Confirma los grupos antes de comparar.");
        _e = _e with { Actual = _e.Grupos.ToList().IndexOf(Grupo(grupoId)) };
    }

    private void Guardar(string grupoId, RespuestaGrupo r) =>
        Cambiar(_e with { Respuestas = new Dictionary<string, RespuestaGrupo>(_e.Respuestas) { [grupoId] = r } });

    /// <summary>«Cambiar la distribución de tareas reinicia las respuestas de los grupos.»</summary>
    private void Invalidar(EstadoConsistenciaOperativa nuevo) =>
        Cambiar(nuevo with { Respuestas = new Dictionary<string, RespuestaGrupo>(), Confirmada = false, Actual = 0 });

    private void Cambiar(EstadoConsistenciaOperativa nuevo)
    {
        _e = nuevo with { Modificado = true };
        if (!Permitido(_e.Paso)) _e = _e with { Paso = PasoAgrupar };
    }
}
