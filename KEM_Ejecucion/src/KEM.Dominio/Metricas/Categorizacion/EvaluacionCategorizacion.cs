using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.Categorizacion;

/// <summary>Pantalla priorizada con su captura (reemplazable).</summary>
public sealed record PantallaCategorizacion(string Id, string Nombre, string Tarea, string Frecuencia, string Criticidad, ImagenRef? Captura);

/// <summary>Estructura (Título, Sección, Subsección o Pestaña) de una pantalla: unidad de evaluación (cuenta una vez en B).</summary>
public sealed record EstructuraCategorizacion(
    string Id, string Pantalla, string Nombre, string Tipo, string PerteneceA, Ubicacion Ubicacion,
    bool? Familiar, bool? Conveniente, string Observacion);

public sealed record EstadoCategorizacion(
    Guid EjecucionId,
    string MetricaId,
    string Sistema,
    OrigenAlcance? Origen,
    IReadOnlyList<PantallaCategorizacion> Pantallas,
    IReadOnlyList<EstructuraCategorizacion> Estructuras,
    int Paso,
    int Indice,
    bool IndicacionesVistas,
    bool Modificado);

/// <summary>Estructura tal como llega del alcance (antes de <c>validate</c>).</summary>
public sealed record DatosEstructura(string? Id, string? Pantalla, string? Nombre, string? Tipo, string? PerteneceA, IReadOnlyList<double>? Ubicacion);

public enum PreguntaCategorizacion { Familiar, Conveniente }

/// <summary>
/// UOp-7-S · Understandable categorization of information (prototipo M7). A = estructuras familiares y convenientes;
/// B = total de estructuras; X = A/B (resultado solo con todas respondidas, B ≥ 1).
/// </summary>
public sealed class EvaluacionCategorizacion : IEvaluacionMetrica
{
    public const int PasoEstructuras = 0, PasoEvaluacion = 1, PasoResultados = 2;
    public const int MaximoPantallas = 200, MaximoEstructuras = 2000, MaximoTexto = 200, MaximoObservacion = 3000;
    public const double MinimoZona = 1;
    public static readonly string[] Tipos = ["Título", "Sección", "Subsección", "Pestaña"];

    public const string MensajeAlcanceInvalido = "El archivo no contiene un alcance válido.";
    public const string MensajePantallas = "Revisa los datos de las pantallas.";
    public const string MensajeEstructuras = "Revisa los datos de las estructuras.";
    public const string MensajeIncompleto = "Responde las dos preguntas de todas las estructuras.";
    public const string MensajeZonaPequena = "Marca una zona más amplia.";
    public const string MensajeCapturaActualizada = "Captura actualizada. Revisa las ubicaciones de las estructuras.";
    public const string MensajeSeleccionaCaptura = "Selecciona una captura.";
    public const string MensajeCamposObligatorios = "Completa los campos obligatorios.";

    private EstadoCategorizacion _e;

    private EvaluacionCategorizacion(EstadoCategorizacion e) => _e = e;

    public EstadoCategorizacion Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => _e.MetricaId;

    /// <summary>Evaluación sin alcance configurado.</summary>
    public static EvaluacionCategorizacion Vacia(Guid ejecucionId, string metricaId) =>
        new(new EstadoCategorizacion(ejecucionId, metricaId, "", null, [], [], PasoEstructuras, 0, false, false));

    /// <summary><c>validate(raw)</c> del prototipo: pantallas y estructuras del alcance, sin respuestas.</summary>
    public static EvaluacionCategorizacion Crear(Guid ejecucionId, string metricaId, string? sistema, OrigenAlcance? origen,
        IReadOnlyList<PantallaCategorizacion?>? pantallas, IReadOnlyList<DatosEstructura?>? estructuras)
    {
        if (sistema is null || pantallas is null || estructuras is null) throw new ErrorDominio(MensajeAlcanceInvalido);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var ps = new List<PantallaCategorizacion>();
        foreach (var p in pantallas)
        {
            if (p is null || string.IsNullOrEmpty(p.Id) || !ids.Add(p.Id) || p.Nombre is null || p.Tarea is null
                || p.Frecuencia is null || p.Criticidad is null || p.Captura is null)
                throw new ErrorDominio(MensajePantallas);
            ps.Add(p with { Nombre = Texto.Opcional(p.Nombre, MaximoTexto), Tarea = Texto.Opcional(p.Tarea, MaximoTexto) });
        }
        var idsE = new HashSet<string>(StringComparer.Ordinal);
        var es = new List<EstructuraCategorizacion>();
        foreach (var x in estructuras)
        {
            if (x is null || string.IsNullOrEmpty(x.Id) || !idsE.Add(x.Id) || x.Pantalla is null || !ids.Contains(x.Pantalla)
                || string.IsNullOrWhiteSpace(x.Nombre) || x.Tipo is null || x.PerteneceA is null || x.Ubicacion is not { Count: 4 } u)
                throw new ErrorDominio(MensajeEstructuras);
            Ubicacion zona;
            try { zona = Ubicacion.Crear(u[0], u[1], u[2], u[3]); }
            catch (ErrorDominio) { throw new ErrorDominio(MensajeEstructuras); }
            es.Add(new EstructuraCategorizacion(x.Id, x.Pantalla, Texto.Opcional(x.Nombre, MaximoTexto), x.Tipo.Trim(),
                Texto.Opcional(x.PerteneceA, MaximoTexto), zona, null, null, ""));
        }
        if (ps.Count > MaximoPantallas || es.Count > MaximoEstructuras) throw new ErrorDominio(MensajeAlcanceInvalido);
        return new(new EstadoCategorizacion(ejecucionId, metricaId, Texto.Opcional(sistema, MaximoTexto), origen, ps, es,
            PasoEstructuras, 0, false, false));
    }

    public static EvaluacionCategorizacion Rehidratar(EstadoCategorizacion e) =>
        new(e ?? throw new ErrorDominio("Estado de UOp-7-S vacío."));

    // ───────────── Consultas ─────────────

    /// <summary><c>done(x)</c>.</summary>
    public static bool Respondida(EstructuraCategorizacion x) => x.Familiar is not null && x.Conveniente is not null;

    /// <summary>Cuenta para A: familiar y conveniente.</summary>
    public static bool CuentaEnA(EstructuraCategorizacion x) => x.Familiar == true && x.Conveniente == true;

    public (int A, int B, int Respondidas) Conteos() =>
        (_e.Estructuras.Count(CuentaEnA), _e.Estructuras.Count, _e.Estructuras.Count(Respondida));

    /// <summary><c>complete()</c>.</summary>
    public bool Completa => _e.Estructuras.Count > 0 && _e.Estructuras.All(Respondida);

    public bool TieneDatos => _e.Modificado || _e.Estructuras.Any(x => x.Familiar is not null || x.Conveniente is not null || x.Observacion.Length > 0);

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var c = Conteos();
        return ResultadoMedida.Proporcion(c.A, c.B);
    }

    /// <summary>Capturas cargadas por el evaluador (se liberan al reemplazarse o vaciar el inventario).</summary>
    public IEnumerable<Guid> Evidencias() =>
        _e.Pantallas.Where(p => p.Captura?.Origen == OrigenImagen.Evidencia).Select(p => Guid.Parse(p.Captura!.Clave));

    public PantallaCategorizacion Pantalla(string id) =>
        _e.Pantallas.FirstOrDefault(p => p.Id == id) ?? throw new ErrorDominio("La pantalla no existe.");

    public EstructuraCategorizacion Estructura(string id) =>
        _e.Estructuras.FirstOrDefault(x => x.Id == id) ?? throw new ErrorDominio("La estructura no existe.");

    // ───────────── Acciones ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    /// <summary>
    /// <c>go(step)</c>: Resultados exige todas las estructuras respondidas; Evaluación sin estructuras vuelve a
    /// Estructuras (como el prototipo).
    /// </summary>
    public void Navegar(int paso, int? indice)
    {
        if (paso is < PasoEstructuras or > PasoResultados) throw new ErrorDominio("La etapa no existe.");
        if (paso == PasoResultados && !Completa) throw new ErrorDominio(MensajeIncompleto);
        var i = indice ?? _e.Indice;
        if (i < 0 || i >= Math.Max(1, _e.Estructuras.Count)) throw new ErrorDominio("La estructura no existe.");
        if (paso == PasoEvaluacion && _e.Estructuras.Count == 0) paso = PasoEstructuras;
        _e = _e with { Paso = paso, Indice = i };
    }

    public void Responder(string estructuraId, PreguntaCategorizacion pregunta, bool valor)
    {
        var x = Estructura(estructuraId);
        Reemplazar(pregunta switch
        {
            PreguntaCategorizacion.Familiar => x with { Familiar = valor },
            PreguntaCategorizacion.Conveniente => x with { Conveniente = valor },
            _ => throw new ErrorDominio("Pregunta no válida.")
        });
        if (_e.Paso == PasoResultados && !Completa) _e = _e with { Paso = PasoEvaluacion };
    }

    public void Observar(string estructuraId, string? observacion) =>
        Reemplazar(Estructura(estructuraId) with { Observacion = Texto.Opcional(observacion, MaximoObservacion) });

    /// <summary>
    /// «Añadir/Editar estructura». Nombre y «Pertenece a» obligatorios; zona ≥ 1 % de ancho y alto. Cambiar nombre, tipo,
    /// pertenencia o zona reinicia sus respuestas.
    /// </summary>
    public void GuardarEstructura(string? estructuraId, string nuevoId, string pantallaId, string? nombre, string? tipo, string? perteneceA,
        IReadOnlyList<double>? zona)
    {
        var anterior = estructuraId is null ? null : Estructura(estructuraId);
        var pantalla = Pantalla(anterior?.Pantalla ?? pantallaId);
        var n = Texto.Opcional(nombre, MaximoTexto);
        var padre = Texto.Opcional(perteneceA, MaximoTexto);
        if (n.Length == 0 || padre.Length == 0) throw new ErrorDominio(MensajeCamposObligatorios);
        var t = (tipo ?? "").Trim();
        if (!Tipos.Contains(t)) throw new ErrorDominio("Selecciona un tipo válido.");
        var z = zona is null ? anterior?.Ubicacion ?? Ubicacion.Completa : ZonaMarcada(zona);
        if (anterior is null)
        {
            if (_e.Estructuras.Count >= MaximoEstructuras) throw new ErrorDominio("Se alcanzó el máximo de estructuras.");
            if (_e.Estructuras.Any(x => x.Id == nuevoId)) throw new ErrorDominio("Cada estructura debe tener un identificador diferente.");
            _e = _e with
            {
                Estructuras = [.. _e.Estructuras, new EstructuraCategorizacion(nuevoId, pantalla.Id, n, t, padre, z, null, null, "")],
                Modificado = true
            };
            return;
        }
        var editada = anterior with { Nombre = n, Tipo = t, PerteneceA = padre, Ubicacion = z };
        if (editada != anterior) editada = editada with { Familiar = null, Conveniente = null, Observacion = "" };
        Reemplazar(editada);
    }

    /// <summary>«La estructura y sus respuestas se eliminarán del total B.».</summary>
    public void EliminarEstructura(string estructuraId)
    {
        Estructura(estructuraId);
        var resto = _e.Estructuras.Where(x => x.Id != estructuraId).ToList();
        _e = _e with
        {
            Estructuras = resto, Indice = Math.Max(0, Math.Min(_e.Indice, resto.Count - 1)), Modificado = true,
            Paso = _e.Paso == PasoResultados && !(resto.Count > 0 && resto.All(Respondida)) ? PasoEstructuras : _e.Paso
        };
    }

    /// <summary>Valida los datos de una pantalla antes de guardar su captura.</summary>
    public void ValidarPantalla(string? pantallaId, string? nombre, string? tarea, bool traeCaptura)
    {
        if (pantallaId is null && !traeCaptura) throw new ErrorDominio(MensajeSeleccionaCaptura);
        if (pantallaId is not null) Pantalla(pantallaId);
        else if (_e.Pantallas.Count >= MaximoPantallas) throw new ErrorDominio("Se alcanzó el máximo de pantallas.");
        if (Texto.Opcional(nombre, MaximoTexto).Length == 0 || Texto.Opcional(tarea, MaximoTexto).Length == 0)
            throw new ErrorDominio(MensajeCamposObligatorios);
    }

    /// <summary>
    /// «Editar pantalla» / «Añadir pantalla» (frecuencia y criticidad «Alta» por defecto, como el prototipo). Cambiar
    /// nombre o tarea reinicia las respuestas de sus estructuras; una captura nueva además reinicia sus zonas a la captura
    /// completa. Devuelve la captura reemplazada (para liberarla) y si hubo cambio de captura.
    /// </summary>
    public (ImagenRef? Reemplazada, bool CapturaCambiada) GuardarPantalla(string? pantallaId, string nuevoId, string? nombre, string? tarea, ImagenRef? captura)
    {
        ValidarPantalla(pantallaId, nombre, tarea, captura is not null);
        var n = Texto.Opcional(nombre, MaximoTexto);
        var t = Texto.Opcional(tarea, MaximoTexto);
        if (pantallaId is null)
        {
            if (_e.Pantallas.Any(p => p.Id == nuevoId)) throw new ErrorDominio("Cada pantalla debe tener un identificador diferente.");
            _e = _e with { Pantallas = [.. _e.Pantallas, new PantallaCategorizacion(nuevoId, n, t, "Alta", "Alta", captura)], Modificado = true };
            return (null, false);
        }
        var p = Pantalla(pantallaId);
        var renombrada = n != p.Nombre || t != p.Tarea;
        var cambia = captura is not null;
        var nueva = p with { Nombre = n, Tarea = t, Captura = captura ?? p.Captura };
        _e = _e with
        {
            Pantallas = _e.Pantallas.Select(x => x.Id == p.Id ? nueva : x).ToList(),
            Estructuras = cambia || renombrada
                ? _e.Estructuras.Select(x => x.Pantalla != p.Id ? x
                    : x with { Familiar = null, Conveniente = null, Observacion = "", Ubicacion = cambia ? Ubicacion.Completa : x.Ubicacion }).ToList()
                : _e.Estructuras,
            Modificado = true
        };
        if (_e.Paso == PasoResultados && !Completa) _e = _e with { Paso = PasoEstructuras };
        return (cambia ? p.Captura : null, cambia);
    }

    /// <summary>«Vaciar inventario»: elimina pantallas, estructuras y respuestas. Devuelve las pantallas eliminadas.</summary>
    public IReadOnlyList<PantallaCategorizacion> Vaciar()
    {
        var antes = _e.Pantallas;
        _e = _e with { Pantallas = [], Estructuras = [], Indice = 0, Paso = PasoEstructuras, Modificado = true };
        return antes;
    }

    /// <summary>«Reiniciar respuestas»: conserva estructuras y capturas; vuelve a la primera estructura.</summary>
    public void ReiniciarRespuestas() =>
        _e = _e with
        {
            Estructuras = _e.Estructuras.Select(x => x with { Familiar = null, Conveniente = null, Observacion = "" }).ToList(),
            Indice = 0, Paso = _e.Estructuras.Count > 0 ? PasoEvaluacion : PasoEstructuras, Modificado = true
        };

    private static Ubicacion ZonaMarcada(IReadOnlyList<double> z)
    {
        if (z.Count != 4) throw new ErrorDominio("La ubicación marcada en la captura no es válida.");
        if (z[2] < MinimoZona || z[3] < MinimoZona) throw new ErrorDominio(MensajeZonaPequena);
        return Ubicacion.Crear(z[0], z[1], z[2], z[3]);
    }

    private void Reemplazar(EstructuraCategorizacion x) =>
        _e = _e with { Estructuras = _e.Estructuras.Select(q => q.Id == x.Id ? x : q).ToList(), Modificado = true };
}
