using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.EsteticaInterfaz;

// Incremento 7 · UIn-1-S · Estética de la interfaz (prototipo Aesthetics/A1_Estetica_CALISTA_Flota). Los puntajes
// CALISTA son precalculados (inferencia local registrada en la procedencia); «Consultar resultados CALISTA» solo los
// muestra. A = pantallas con puntaje ≥ umbral del rigor (valor sin redondear); B = pantallas seleccionadas con puntaje
// válido (1–7); X = A / B. Rigor y umbrales: valor por defecto del prototipo independiente (B · 5), no normativo.

public sealed record PantallaCalista(string Id, string Titulo, string Archivo, double Puntaje, string Sha256, int Ancho, int Alto);

public sealed record EstadoEsteticaInterfaz(
    Guid EjecucionId,
    string Sistema,
    OrigenAlcance? Origen,
    IReadOnlyList<PantallaCalista> Pantallas,
    string Rigor,
    IReadOnlyDictionary<string, double> Umbrales,
    IReadOnlyList<string> Seleccion,
    bool Confirmada,
    bool Consultada,
    int Actual,
    int Paso,
    bool IndicacionesVistas,
    bool Modificado);

public sealed class EvaluacionEsteticaInterfaz : IEvaluacionMetrica
{
    public const string Id = "UIn-1-S";
    public const int PasoSeleccion = 1, PasoRevision = 2, PasoResultado = 3;

    private EstadoEsteticaInterfaz _e;

    private EvaluacionEsteticaInterfaz(EstadoEsteticaInterfaz e) => _e = e;

    public EstadoEsteticaInterfaz Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => Id;

    public static EvaluacionEsteticaInterfaz Crear(Guid ejecucionId, string sistema, OrigenAlcance? origen, IReadOnlyList<PantallaCalista> pantallas,
        string rigor, IReadOnlyDictionary<string, double> umbrales)
    {
        if (pantallas.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count() != pantallas.Count)
            throw new ErrorDominio("Cada pantalla del alcance requiere un identificador único.");
        if (!umbrales.ContainsKey(rigor)) throw new ErrorDominio("El rigor configurado no tiene umbral.");
        return new(new EstadoEsteticaInterfaz(ejecucionId, sistema, origen, pantallas, rigor, umbrales,
            pantallas.Select(p => p.Id).ToList(), false, false, 0, PasoSeleccion, false, false));
    }

    public static EvaluacionEsteticaInterfaz Rehidratar(EstadoEsteticaInterfaz e) => new(e);

    public double Umbral => _e.Umbrales[_e.Rigor];

    public IReadOnlyList<PantallaCalista> Seleccionadas() => _e.Pantallas.Where(p => _e.Seleccion.Contains(p.Id)).ToList();

    private static bool Valido(PantallaCalista p) => double.IsFinite(p.Puntaje) && p.Puntaje >= 1 && p.Puntaje <= 7;

    /// <summary>Comparación del prototipo: score ≥ umbral, con el valor sin redondear.</summary>
    public bool Cumple(PantallaCalista p) => Valido(p) && p.Puntaje >= Umbral;

    public (int A, int B) Conteos()
    {
        var lista = Seleccionadas().Where(Valido).ToList();
        return (lista.Count(Cumple), lista.Count);
    }

    private bool SeleccionValida => _e.Seleccion.Count > 0 && double.IsFinite(Umbral) && Umbral >= 1 && Umbral <= 7;

    public bool Permitido(int paso) => paso switch
    {
        PasoSeleccion => true,
        PasoRevision => _e.Confirmada && SeleccionValida,
        PasoResultado => _e.Confirmada && _e.Consultada && SeleccionValida && Conteos().B == Seleccionadas().Count,
        _ => false
    };

    public bool Completa => Permitido(PasoResultado);
    public bool TieneDatos => _e.Modificado;

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var (a, b) = Conteos();
        return ResultadoMedida.Proporcion(a, b);
    }

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    public void Seleccionar(string id, bool incluir)
    {
        if (_e.Pantallas.All(p => p.Id != id)) throw new ErrorDominio("La pantalla no existe en el alcance.");
        var ids = _e.Seleccion.ToHashSet();
        if (incluir) ids.Add(id); else ids.Remove(id);
        Reseleccionar(ids);
    }

    public void SeleccionarTodas() => Reseleccionar(_e.Pantallas.Select(p => p.Id).ToHashSet());
    public void QuitarSeleccion() => Reseleccionar([]);

    public void Confirmar()
    {
        if (!SeleccionValida) throw new ErrorDominio("Selecciona al menos una pantalla.");
        Cambiar(_e with { Confirmada = true, Paso = PasoRevision });
    }

    /// <summary>«Consultar resultados CALISTA»: muestra los puntajes precalculados (no ejecuta el modelo).</summary>
    public void Consultar()
    {
        if (!Permitido(PasoRevision)) throw new ErrorDominio("Confirma las pantallas seleccionadas.");
        Cambiar(_e with { Consultada = true });
    }

    public void Navegar(int paso, int? actual)
    {
        if (!Permitido(paso)) throw new ErrorDominio("Completa la etapa anterior para continuar.");
        var n = Seleccionadas().Count;
        _e = _e with { Paso = paso, Actual = actual is { } a ? Math.Clamp(a, 0, Math.Max(0, n - 1)) : _e.Actual };
    }

    private void Reseleccionar(HashSet<string> ids) => Cambiar(_e with
    {
        Seleccion = _e.Pantallas.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToList(),
        Confirmada = false,
        Consultada = false,
        Actual = 0
    });

    private void Cambiar(EstadoEsteticaInterfaz nuevo)
    {
        _e = nuevo with { Modificado = true };
        if (!Permitido(_e.Paso)) _e = _e with { Paso = PasoSeleccion };
    }
}
