using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.ConsistenciaApariencia;

/// <summary>Pantalla del inventario del alcance (cada una se cuenta una vez).</summary>
public sealed record PantallaApariencia(string Id, string Nombre, string Modulo, string Submodulo, ImagenRef? Captura);

/// <summary>Grupo de comparación: pantallas con elementos similares, en el orden definido por el evaluador.</summary>
public sealed record GrupoApariencia(string Id, string Nombre, string Criterio, bool Confirmado, IReadOnlyList<string> Pantallas);

/// <summary>Marca de una pantalla: «Presenta una apariencia diferente», aspectos y diferencia encontrada.</summary>
public sealed record MarcaApariencia(string PantallaId, bool Discordante, IReadOnlyList<string> Aspectos, string Observacion);

public sealed record EstadoConsistenciaApariencia(
    Guid EjecucionId,
    string MetricaId,
    string Sistema,
    string Alcance,
    string Evaluador,
    OrigenAlcance? Origen,
    IReadOnlyList<PantallaApariencia> Pantallas,
    IReadOnlyList<GrupoApariencia> Grupos,
    IReadOnlyList<MarcaApariencia> Marcas,
    int Paso,
    string? GrupoActivo,
    bool IndicacionesVistas,
    bool Modificado);

/// <summary>
/// UOp-8-S · Appearance consistency (prototipo M8). Se mantiene en Operabilidad (no se duplica en Estética). B = pantallas
/// agrupadas (todas al completar); A = pantallas agrupadas marcadas como discordantes; <b>X = 1 − A/B</b>. Resultado solo
/// con la agrupación completa y todos los grupos confirmados. M-01 abierto.
/// </summary>
public sealed class EvaluacionConsistenciaApariencia : IEvaluacionMetrica
{
    public const int PasoAgrupar = 0, PasoComparar = 1, PasoResultados = 2;
    public const int MaximoPantallas = 500, MaximoGrupos = 200, MaximoTexto = 200, MaximoObservacion = 3000;
    public static readonly string[] AspectosValidos = ["Colores", "Símbolos e iconos", "Tipografía", "Botones y campos", "Distribución"];

    public const string MensajeInventarioVacio = "El inventario debe contener al menos una pantalla.";
    public const string MensajeIdsRepetidos = "El inventario contiene identificadores repetidos.";
    public const string MensajeSinCaptura = "Cada pantalla debe incluir su captura como imagen incorporada.";
    public const string MensajeAgrupacionIncompleta = "Asigne todas las pantallas y complete grupos de al menos dos, con nombre y criterio.";
    public const string MensajeDiscordantesIncompletas = "En las pantallas discordantes, indique el aspecto y describa la diferencia.";
    public const string MensajeConfirmado = "Revisión confirmada: las pantallas no marcadas se registraron como consistentes.";
    public const string MensajeFichaIncompleta = "Complete la evaluación antes de descargar la ficha.";

    private EstadoConsistenciaApariencia _e;

    private EvaluacionConsistenciaApariencia(EstadoConsistenciaApariencia e) => _e = e;

    public EstadoConsistenciaApariencia Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => _e.MetricaId;

    /// <summary>Evaluación sin inventario configurado («Falta el inventario.»).</summary>
    public static EvaluacionConsistenciaApariencia Vacia(Guid ejecucionId, string metricaId) =>
        new(new EstadoConsistenciaApariencia(ejecucionId, metricaId, "Sistema en evaluación", "", "", null, [], [], [], PasoAgrupar, null, false, false));

    /// <summary>
    /// <c>setInventory</c>/<c>validate</c>: inventario de pantallas (ids por defecto <c>UI-n</c>, captura obligatoria), sin
    /// grupos ni marcas. Los grupos y marcas residuales del prototipo no se cargan (M-06).
    /// </summary>
    public static EvaluacionConsistenciaApariencia Crear(Guid ejecucionId, string metricaId, string? sistema, string? alcance, OrigenAlcance? origen,
        IReadOnlyList<PantallaApariencia?>? pantallas)
    {
        if (pantallas is not { Count: > 0 }) throw new ErrorDominio(MensajeInventarioVacio);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var lista = new List<PantallaApariencia>();
        for (var i = 0; i < pantallas.Count; i++)
        {
            var p = pantallas[i] ?? throw new ErrorDominio(MensajeInventarioVacio);
            var id = string.IsNullOrWhiteSpace(p.Id) ? $"UI-{i + 1}" : p.Id.Trim();
            if (!ids.Add(id)) throw new ErrorDominio(MensajeIdsRepetidos);
            if (p.Captura is null) throw new ErrorDominio(MensajeSinCaptura);
            var nombre = Texto.Opcional(p.Nombre, MaximoTexto);
            lista.Add(new PantallaApariencia(id, nombre.Length > 0 ? nombre : id, Texto.Opcional(p.Modulo, MaximoTexto),
                Texto.Opcional(p.Submodulo, MaximoTexto), p.Captura));
        }
        if (lista.Count > MaximoPantallas) throw new ErrorDominio("El inventario supera el máximo de pantallas admitidas.");
        var s = Texto.Opcional(sistema, MaximoTexto);
        return new(new EstadoConsistenciaApariencia(ejecucionId, metricaId, s.Length > 0 ? s : "Sistema en evaluación",
            Texto.Opcional(alcance, MaximoTexto), "", origen, lista, [], [], PasoAgrupar, null, false, false));
    }

    public static EvaluacionConsistenciaApariencia Rehidratar(EstadoConsistenciaApariencia e) =>
        new(e ?? throw new ErrorDominio("Estado de UOp-8-S vacío."));

    // ───────────── Consultas ─────────────

    public PantallaApariencia Pantalla(string id) =>
        _e.Pantallas.FirstOrDefault(p => p.Id == id) ?? throw new ErrorDominio("La pantalla no existe.");

    public GrupoApariencia Grupo(string id) =>
        _e.Grupos.FirstOrDefault(g => g.Id == id) ?? throw new ErrorDominio("El grupo no existe.");

    /// <summary><c>owner(id)</c>.</summary>
    public GrupoApariencia? GrupoDe(string pantallaId) => _e.Grupos.FirstOrDefault(g => g.Pantallas.Contains(pantallaId));

    public MarcaApariencia? Marca(string pantallaId) => _e.Marcas.FirstOrDefault(m => m.PantallaId == pantallaId);

    public bool EsDiscordante(string pantallaId) => Marca(pantallaId)?.Discordante == true;

    public IReadOnlyList<PantallaApariencia> SinAgrupar() => _e.Pantallas.Where(p => GrupoDe(p.Id) is null).ToList();

    /// <summary><c>problems()</c>: textos literales del prototipo.</summary>
    public IReadOnlyList<string> Problemas()
    {
        var p = new List<string>();
        if (_e.Pantallas.Count == 0) p.Add("Falta el inventario.");
        var sin = SinAgrupar().Count;
        if (sin > 0) p.Add($"{sin} pantalla(s) sin agrupar.");
        if (_e.Grupos.Count == 0) p.Add("Cree los grupos de comparación.");
        foreach (var g in _e.Grupos)
        {
            var n = g.Nombre.Length > 0 ? g.Nombre : "Grupo sin nombre";
            if (g.Pantallas.Count < 2) p.Add($"{n}: necesita al menos dos pantallas.");
            if (g.Nombre.Trim().Length == 0 || g.Criterio.Trim().Length == 0) p.Add($"{n}: complete el nombre y el criterio de agrupación.");
        }
        return p;
    }

    /// <summary><c>complete()</c>.</summary>
    public bool Completa => Problemas().Count == 0 && _e.Grupos.All(g => g.Confirmado);

    /// <summary><c>counts()</c>: B = pantallas en grupos; A = agrupadas y discordantes.</summary>
    public (int A, int B, int Confirmados) Conteos() =>
        (_e.Pantallas.Count(p => GrupoDe(p.Id) is not null && EsDiscordante(p.Id)), _e.Grupos.Sum(g => g.Pantallas.Count),
         _e.Grupos.Count(g => g.Confirmado));

    public bool TieneDatos => _e.Modificado || _e.Grupos.Count > 0 || _e.Marcas.Count > 0 || _e.Evaluador.Length > 0;

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var c = Conteos();
        return ResultadoMedida.Complemento(c.A, c.B);
    }

    // ───────────── Acciones ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    /// <summary><c>go(n)</c>: navegación libre (Comparar muestra los problemas; Resultados, el aviso de pendiente).</summary>
    public void Navegar(int paso)
    {
        if (paso is < PasoAgrupar or > PasoResultados) throw new ErrorDominio("La etapa no existe.");
        _e = _e with { Paso = paso };
    }

    /// <summary>«Comparar grupos →»: exige la agrupación completa.</summary>
    public void IrAComparar()
    {
        if (Problemas().Count > 0) throw new ErrorDominio(MensajeAgrupacionIncompleta);
        _e = _e with { Paso = PasoComparar };
    }

    public void ActivarGrupo(string grupoId) => _e = _e with { GrupoActivo = Grupo(grupoId).Id };

    /// <summary>«＋ Crear grupo»: nombre por defecto «Grupo k».</summary>
    public string CrearGrupo(string id)
    {
        if (_e.Grupos.Count >= MaximoGrupos) throw new ErrorDominio("Se alcanzó el máximo de grupos.");
        if (_e.Grupos.Any(g => g.Id == id)) throw new ErrorDominio("Los grupos tienen identificadores repetidos.");
        _e = _e with { Grupos = [.. _e.Grupos, new GrupoApariencia(id, $"Grupo {_e.Grupos.Count + 1}", "", false, [])], Modificado = true };
        return id;
    }

    /// <summary>Nombre y criterio («¿Por qué deberían parecerse?»); editar desconfirma el grupo. null conserva.</summary>
    public void EditarGrupo(string grupoId, string? nombre, string? criterio)
    {
        var g = Grupo(grupoId);
        ReemplazarGrupo(g with
        {
            Nombre = nombre is null ? g.Nombre : Texto.Opcional(nombre, MaximoTexto),
            Criterio = criterio is null ? g.Criterio : Texto.Opcional(criterio, MaximoObservacion),
            Confirmado = false
        });
    }

    /// <summary>«Eliminar grupo»: sus pantallas vuelven a estar sin agrupar y se borran sus respuestas.</summary>
    public void EliminarGrupo(string grupoId)
    {
        var g = Grupo(grupoId);
        _e = _e with
        {
            Grupos = _e.Grupos.Where(x => x.Id != g.Id).ToList(),
            Marcas = _e.Marcas.Where(m => !g.Pantallas.Contains(m.PantallaId)).ToList(),
            GrupoActivo = _e.GrupoActivo == g.Id ? null : _e.GrupoActivo,
            Modificado = true
        };
    }

    /// <summary>
    /// <c>move(id, target, before)</c>: mover a otro grupo (o a «Sin agrupar» con null) borra la marca, la nota y los
    /// aspectos de la pantalla y desconfirma ambos grupos.
    /// </summary>
    public void Mover(string pantallaId, string? grupoId, string? antesDe)
    {
        Pantalla(pantallaId);
        var destino = grupoId is null ? null : Grupo(grupoId);
        var origen = GrupoDe(pantallaId);
        var mismo = origen is not null && origen.Id == destino?.Id;
        var grupos = _e.Grupos.Select(g =>
        {
            var items = g.Pantallas.Where(x => x != pantallaId).ToList();
            var confirmado = g.Confirmado;
            if (origen?.Id == g.Id && !mismo) confirmado = false;
            if (destino?.Id == g.Id)
            {
                var at = antesDe is null ? -1 : items.IndexOf(antesDe);
                items.Insert(at < 0 ? items.Count : at, pantallaId);
                if (!mismo) confirmado = false;
            }
            return g with { Pantallas = items, Confirmado = confirmado };
        }).ToList();
        _e = _e with
        {
            Grupos = grupos,
            Marcas = mismo ? _e.Marcas : _e.Marcas.Where(m => m.PantallaId != pantallaId).ToList(),
            Modificado = true
        };
    }

    /// <summary><c>reorderAt</c>/<c>reorder</c>: cambia el orden dentro del grupo (no altera la revisión).</summary>
    public void Reordenar(string pantallaId, int posicion)
    {
        var g = GrupoDe(pantallaId) ?? throw new ErrorDominio("La pantalla no pertenece a un grupo.");
        var items = g.Pantallas.Where(x => x != pantallaId).ToList();
        items.Insert(Math.Clamp(posicion, 0, items.Count), pantallaId);
        ReemplazarGrupo(g with { Pantallas = items });
    }

    /// <summary>«Presenta una apariencia diferente»: desconfirma el grupo. Conserva aspectos y nota (como el prototipo).</summary>
    public void Marcar(string pantallaId, bool discordante)
    {
        var g = GrupoDe(pantallaId) ?? throw new ErrorDominio("La pantalla no pertenece a un grupo.");
        var m = Marca(pantallaId) ?? new MarcaApariencia(pantallaId, false, [], "");
        ReemplazarMarca(m with { Discordante = discordante }, g);
    }

    public void DefinirAspectos(string pantallaId, IReadOnlyList<string>? aspectos)
    {
        var g = GrupoDe(pantallaId) ?? throw new ErrorDominio("La pantalla no pertenece a un grupo.");
        var lista = (aspectos ?? []).Distinct().ToList();
        if (lista.Any(a => !AspectosValidos.Contains(a))) throw new ErrorDominio("Aspecto no válido.");
        var m = Marca(pantallaId) ?? new MarcaApariencia(pantallaId, false, [], "");
        ReemplazarMarca(m with { Aspectos = AspectosValidos.Where(lista.Contains).ToList() }, g);
    }

    /// <summary>«¿Qué diferencia encontró?»: desconfirma el grupo.</summary>
    public void Observar(string pantallaId, string? observacion)
    {
        var g = GrupoDe(pantallaId) ?? throw new ErrorDominio("La pantalla no pertenece a un grupo.");
        var m = Marca(pantallaId) ?? new MarcaApariencia(pantallaId, false, [], "");
        ReemplazarMarca(m with { Observacion = Texto.Opcional(observacion, MaximoObservacion) }, g);
    }

    /// <summary>
    /// «Confirmar revisión del grupo»: cada discordante necesita aspecto y diferencia; las no marcadas quedan como
    /// consistentes.
    /// </summary>
    public void ConfirmarGrupo(string grupoId)
    {
        var g = Grupo(grupoId);
        if (Problemas().Count > 0) throw new ErrorDominio(MensajeAgrupacionIncompleta);
        if (g.Pantallas.Any(id => Marca(id) is { Discordante: true } m && (m.Observacion.Trim().Length == 0 || m.Aspectos.Count == 0)))
            throw new ErrorDominio(MensajeDiscordantesIncompletas);
        ReemplazarGrupo(g with { Confirmado = true });
    }

    public void DefinirEvaluador(string? evaluador) =>
        _e = _e with { Evaluador = Texto.Opcional(evaluador, MaximoTexto), Modificado = true };

    /// <summary>«Nueva evaluación»: conserva inventario y alcance; borra grupos, marcas, observaciones y evaluador.</summary>
    public void NuevaEvaluacion() =>
        _e = _e with { Grupos = [], Marcas = [], GrupoActivo = null, Evaluador = "", Paso = PasoAgrupar, Modificado = false };

    private void ReemplazarGrupo(GrupoApariencia g) =>
        _e = _e with { Grupos = _e.Grupos.Select(x => x.Id == g.Id ? g : x).ToList(), Modificado = true };

    private void ReemplazarMarca(MarcaApariencia m, GrupoApariencia g)
    {
        var marcas = _e.Marcas.Where(x => x.PantallaId != m.PantallaId).Append(m).ToList();
        _e = _e with
        {
            Marcas = marcas,
            Grupos = _e.Grupos.Select(x => x.Id == g.Id ? x with { Confirmado = false } : x).ToList(),
            Modificado = true
        };
    }
}
