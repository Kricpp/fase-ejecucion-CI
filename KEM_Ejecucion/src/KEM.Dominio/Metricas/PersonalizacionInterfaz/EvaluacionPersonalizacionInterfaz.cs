using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.PersonalizacionInterfaz;

/// <summary>Situación de la pantalla respecto a su personalización (opciones del prototipo M4).</summary>
public enum SituacionPersonalizacion
{
    /// <summary><c>yes</c> «Es personalizable».</summary>
    Personalizable,
    /// <summary><c>should</c> «No es personalizable, pero debería serlo».</summary>
    DeberiaSerlo,
    /// <summary><c>no</c> «No es personalizable y no requiere personalización».</summary>
    NoRequiere
}

/// <summary>Pantalla del inventario del alcance (unidad de evaluación: pantalla; M-02).</summary>
public sealed record PantallaPersonalizacion(
    string Id, string Nombre, string Modulo, string Submodulo, string Criticidad, string Frecuencia,
    ImagenRef? Captura, SituacionPersonalizacion? Respuesta, string Observacion);

public sealed record EstadoPersonalizacionInterfaz(
    Guid EjecucionId,
    string MetricaId,
    string Sistema,
    string Evaluador,
    OrigenAlcance? Origen,
    IReadOnlyList<PantallaPersonalizacion> Pantallas,
    int Paso,
    int Indice,
    bool IndicacionesVistas,
    bool Modificado);

/// <summary>Datos de una pantalla al añadirla o editarla.</summary>
public sealed record DatosPantalla(string? Nombre, string? Modulo, string? Submodulo, string? Criticidad, string? Frecuencia);

/// <summary>
/// UOp-4-S · User interface customizability (prototipo M4). Unidad de evaluación: pantalla (adaptación del prototipo,
/// M-02 pendiente). A = pantallas «Es personalizable»; B = A + «No es personalizable, pero debería serlo»; X = A/B;
/// B = 0 → «No aplica». Solo se calcula con todas las pantallas revisadas.
/// </summary>
public sealed class EvaluacionPersonalizacionInterfaz : IEvaluacionMetrica
{
    public const int PasoInventario = 0, PasoEvaluacion = 1, PasoResultados = 2;
    public const int MaximoPantallas = 500, MaximoNombre = 180, MaximoTexto = 200, MaximoObservacion = 3000;
    public static readonly string[] Niveles = ["Alta", "Media", "Baja"];

    private EstadoPersonalizacionInterfaz _e;

    private EvaluacionPersonalizacionInterfaz(EstadoPersonalizacionInterfaz e) => _e = e;

    public EstadoPersonalizacionInterfaz Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => _e.MetricaId;

    /// <summary>
    /// <c>validate</c>: ids únicos (por defecto <c>UI-NN</c>), nombre por defecto «Pantalla n», criticidad y frecuencia
    /// en {Alta, Media, Baja} (por defecto Media). El prototipo abre en la etapa Evaluación.
    /// </summary>
    public static EvaluacionPersonalizacionInterfaz Crear(Guid ejecucionId, string metricaId, string sistema, OrigenAlcance? origen,
        IEnumerable<(string? Id, DatosPantalla Datos, ImagenRef? Captura)> pantallas)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var lista = new List<PantallaPersonalizacion>();
        var i = 0;
        foreach (var (id, d, captura) in pantallas ?? [])
        {
            i++;
            var clave = string.IsNullOrWhiteSpace(id) ? $"UI-{i:00}" : id.Trim();
            if (!ids.Add(clave)) throw new ErrorDominio("Cada pantalla debe tener un identificador diferente.");
            var nombre = Texto.Opcional(d.Nombre, MaximoNombre);
            lista.Add(new PantallaPersonalizacion(clave, nombre.Length > 0 ? nombre : $"Pantalla {i}", Texto.Opcional(d.Modulo, MaximoTexto),
                Texto.Opcional(d.Submodulo, MaximoTexto), Nivel(d.Criticidad), Nivel(d.Frecuencia), captura, null, ""));
        }
        if (lista.Count > MaximoPantallas) throw new ErrorDominio("El inventario supera el máximo de pantallas admitidas.");
        return new(new EstadoPersonalizacionInterfaz(ejecucionId, metricaId, Texto.Opcional(sistema, MaximoTexto), "", origen, lista,
            PasoEvaluacion, 0, false, false));
    }

    public static EvaluacionPersonalizacionInterfaz Rehidratar(EstadoPersonalizacionInterfaz e) =>
        new(e ?? throw new ErrorDominio("Estado de UOp-4-S vacío."));

    private static string Nivel(string? v) => Niveles.Contains((v ?? "").Trim()) ? v!.Trim() : "Media";

    // ───────────── Consultas ─────────────

    /// <summary><c>counts()</c>.</summary>
    public (int A, int B, int Revisadas, int Total, int Deberian, int NoRequieren, int Pendientes) Conteos()
    {
        var p = _e.Pantallas;
        var a = p.Count(x => x.Respuesta == SituacionPersonalizacion.Personalizable);
        var b = a + p.Count(x => x.Respuesta == SituacionPersonalizacion.DeberiaSerlo);
        var n = p.Count(x => x.Respuesta is not null);
        return (a, b, n, p.Count, b - a, n - b, p.Count - n);
    }

    public bool Completa => Conteos() is { Pendientes: 0, Total: > 0 };

    public bool TieneDatos => _e.Modificado || _e.Evaluador.Length > 0
        || _e.Pantallas.Any(p => p.Respuesta is not null || p.Observacion.Length > 0);

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var c = Conteos();
        return ResultadoMedida.Proporcion(c.A, c.B);
    }

    /// <summary>Capturas cargadas por el evaluador (se liberan al eliminarse o reemplazarse).</summary>
    public IEnumerable<Guid> Evidencias() =>
        _e.Pantallas.Where(p => p.Captura?.Origen == OrigenImagen.Evidencia).Select(p => Guid.Parse(p.Captura!.Clave));

    public PantallaPersonalizacion Pantalla(string id) =>
        _e.Pantallas.FirstOrDefault(p => p.Id == id) ?? throw new ErrorDominio("La pantalla no existe.");

    // ───────────── Acciones ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    /// <summary>Navegación libre entre etapas (como el prototipo); el índice selecciona la pantalla.</summary>
    public void Navegar(int paso, int? indice)
    {
        if (paso is < PasoInventario or > PasoResultados) throw new ErrorDominio("La etapa no existe.");
        var i = indice ?? _e.Indice;
        if (i < 0 || i >= Math.Max(1, _e.Pantallas.Count)) throw new ErrorDominio("La pantalla no existe.");
        _e = _e with { Paso = paso, Indice = i };
    }

    /// <summary>Sistema y evaluador; <c>null</c> conserva el valor actual.</summary>
    public void DefinirDatos(string? sistema, string? evaluador) =>
        _e = _e with
        {
            Sistema = sistema is null ? _e.Sistema : Texto.Opcional(sistema, MaximoTexto),
            Evaluador = evaluador is null ? _e.Evaluador : Texto.Opcional(evaluador, MaximoTexto),
            Modificado = true
        };

    public void Responder(string pantallaId, SituacionPersonalizacion situacion)
    {
        if (!Enum.IsDefined(situacion)) throw new ErrorDominio("Selecciona una opción válida.");
        Reemplazar(Pantalla(pantallaId) with { Respuesta = situacion });
    }

    public void Observar(string pantallaId, string? observacion) =>
        Reemplazar(Pantalla(pantallaId) with { Observacion = Texto.Opcional(observacion, MaximoObservacion) });

    /// <summary>«Limpiar respuesta»: borra la clasificación y la observación de la pantalla.</summary>
    public void LimpiarRespuesta(string pantallaId) =>
        Reemplazar(Pantalla(pantallaId) with { Respuesta = null, Observacion = "" });

    /// <summary>Valida los datos de una pantalla nueva antes de guardar su captura.</summary>
    public void ValidarNuevaPantalla(DatosPantalla d)
    {
        if (_e.Pantallas.Count >= MaximoPantallas) throw new ErrorDominio("El inventario supera el máximo de pantallas admitidas.");
        Requeridos(d);
    }

    /// <summary>«Añadir pantalla»: nombre y módulo obligatorios; la captura es obligatoria.</summary>
    public void AgregarPantalla(string id, DatosPantalla d, ImagenRef? captura)
    {
        if (_e.Pantallas.Count >= MaximoPantallas) throw new ErrorDominio("El inventario supera el máximo de pantallas admitidas.");
        if (_e.Pantallas.Any(p => p.Id == id)) throw new ErrorDominio("Cada pantalla debe tener un identificador diferente.");
        var (nombre, modulo) = Requeridos(d);
        if (captura is null) throw new ErrorDominio("Selecciona una captura de pantalla.");
        var p = new PantallaPersonalizacion(id, nombre, modulo, Texto.Opcional(d.Submodulo, MaximoTexto), Nivel(d.Criticidad),
            Nivel(d.Frecuencia), captura, null, "");
        _e = _e with { Pantallas = [.. _e.Pantallas, p], Modificado = true };
    }

    /// <summary>
    /// «Editar pantalla». Reemplazar la captura borra la respuesta y la observación. Devuelve la captura anterior si
    /// fue reemplazada (para liberarla).
    /// </summary>
    public ImagenRef? EditarPantalla(string pantallaId, DatosPantalla d, ImagenRef? nuevaCaptura)
    {
        var p = Pantalla(pantallaId);
        var (nombre, modulo) = Requeridos(d);
        if (nuevaCaptura is null && p.Captura is null) throw new ErrorDominio("Selecciona una captura de pantalla.");
        var editada = p with
        {
            Nombre = nombre, Modulo = modulo, Submodulo = Texto.Opcional(d.Submodulo, MaximoTexto),
            Criticidad = Nivel(d.Criticidad), Frecuencia = Nivel(d.Frecuencia)
        };
        if (nuevaCaptura is not null) editada = editada with { Captura = nuevaCaptura, Respuesta = null, Observacion = "" };
        Reemplazar(editada);
        return nuevaCaptura is not null ? p.Captura : null;
    }

    /// <summary>«Eliminar»: «Se eliminará «X» y su respuesta.».</summary>
    public PantallaPersonalizacion EliminarPantalla(string pantallaId)
    {
        var p = Pantalla(pantallaId);
        var resto = _e.Pantallas.Where(x => x.Id != pantallaId).ToList();
        _e = _e with { Pantallas = resto, Indice = Math.Max(0, Math.Min(_e.Indice, resto.Count - 1)), Modificado = true };
        return p;
    }

    /// <summary>«Vaciar inventario»: elimina todas las pantallas y sus respuestas.</summary>
    public IReadOnlyList<PantallaPersonalizacion> Vaciar()
    {
        var antes = _e.Pantallas;
        _e = _e with { Pantallas = [], Indice = 0, Modificado = true };
        return antes;
    }

    /// <summary>«Reiniciar evaluación»: borra respuestas y observaciones; conserva el inventario y vuelve a Evaluación.</summary>
    public void Reiniciar() =>
        _e = _e with
        {
            Pantallas = _e.Pantallas.Select(p => p with { Respuesta = null, Observacion = "" }).ToList(),
            Indice = 0, Paso = PasoEvaluacion, Modificado = true
        };

    private static (string Nombre, string Modulo) Requeridos(DatosPantalla d)
    {
        var nombre = Texto.Opcional(d.Nombre, MaximoNombre);
        var modulo = Texto.Opcional(d.Modulo, MaximoTexto);
        if (nombre.Length == 0 || modulo.Length == 0) throw new ErrorDominio("Completa el nombre y el módulo.");
        return (nombre, modulo);
    }

    private void Reemplazar(PantallaPersonalizacion p) =>
        _e = _e with { Pantallas = _e.Pantallas.Select(x => x.Id == p.Id ? p : x).ToList(), Modificado = true };
}
