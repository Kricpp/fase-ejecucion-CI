using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.SoporteEntrada;

public sealed record ModuloEntrada(string Id, string Nombre);

/// <summary>
/// Función priorizada: formas de entrada que «Actualmente soporta» y las que «No soporta, pero debería soportar»
/// (conjuntos disjuntos), observación y «Revisada».
/// </summary>
public sealed record FuncionEntrada(string Id, string Modulo, string Nombre, IReadOnlyList<string> Soporta,
    IReadOnlyList<string> Faltan, string Observacion, bool Revisada);

/// <summary>Función del alcance configurado (las <c>priorizada: false</c> se excluyen, como <c>setScope</c>).</summary>
public sealed record DatosFuncionEntrada(string? Id, string? Modulo, string? Nombre, bool? Priorizada);

public enum GrupoSoporte { Soporta, Falta }

public sealed record EstadoSoporteEntrada(
    Guid EjecucionId,
    string MetricaId,
    string Sistema,
    OrigenAlcance? Origen,
    IReadOnlyList<string> Formas,
    IReadOnlyList<string> Catalogo,
    IReadOnlyList<ModuloEntrada> Modulos,
    IReadOnlyList<FuncionEntrada> Funciones,
    int Paso,
    bool IndicacionesVistas,
    bool Modificado);

/// <summary>
/// UOp-9-S · Input device support (prototipo M9). B = funciones del alcance (todas revisadas); A = funciones revisadas con
/// al menos una forma soportada y ninguna faltante. X = A/B. Sin criterio de soporte parcial (M-03 abierto).
/// </summary>
public sealed class EvaluacionSoporteEntrada : IEvaluacionMetrica
{
    public const int PasoMatriz = 0, PasoResultados = 1;
    public const int MaximoFormas = 12, MaximoForma = 50, MaximoNombre = 180, MaximoFunciones = 500, MaximoObservacion = 3000;

    /// <summary>Catálogo del diálogo «Formas de entrada» del prototipo.</summary>
    public static readonly string[] CatalogoPrototipo = ["Teclado", "Mouse", "Voz", "Pantalla táctil", "Lector de códigos", "Lápiz digital"];

    public const string MensajeDatosInvalidos = "Datos inválidos";
    public const string MensajeAlcanceInvalido = "Alcance inválido";
    public const string MensajeFuncionInvalida = "Función inválida";
    public const string MensajeSinFunciones = "Agrega al menos una función para continuar";
    public const string MensajeAlMenosUnaForma = "Selecciona al menos una forma de entrada";
    public const string MensajeMaximoFormas = "Selecciona hasta 12 formas de entrada";
    public const string MensajeNombreVacio = "Ingresa el nombre de la función";
    public const string MensajeFuncionDuplicada = "Esta función ya existe en el módulo";
    public const string MensajeMarcaRequerida = "Marca qué soporta la función o qué debería soportar";
    public const string MensajeFichaIncompleta = "Revisa todas las funciones antes de descargar la ficha.";

    public static string MensajePendientes(int n) => $"Revisa las {n} funciones pendientes antes de continuar";

    private EstadoSoporteEntrada _e;

    private EvaluacionSoporteEntrada(EstadoSoporteEntrada e) => _e = e;

    public EstadoSoporteEntrada Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => _e.MetricaId;

    /// <summary>Sin alcance configurado: formas de entrada iniciales del prototipo y sin módulos.</summary>
    public static EvaluacionSoporteEntrada Vacia(Guid ejecucionId, string metricaId) =>
        new(new EstadoSoporteEntrada(ejecucionId, metricaId, "", null, ["Teclado", "Mouse", "Voz"], CatalogoPrototipo, [], [],
            PasoMatriz, false, false));

    /// <summary><c>valid</c>/<c>setScope</c>: 1–12 formas únicas no vacías; módulos e ids únicos; módulo existente.</summary>
    public static EvaluacionSoporteEntrada Crear(Guid ejecucionId, string metricaId, string? sistema, OrigenAlcance? origen,
        IReadOnlyList<string?>? formas, IReadOnlyList<string?>? catalogo, IReadOnlyList<ModuloEntrada?>? modulos,
        IReadOnlyList<DatosFuncionEntrada?>? funciones)
    {
        var fs = (formas ?? []).Select(f => (f ?? "").Trim()).ToList();
        if (fs.Count is 0 or > MaximoFormas || fs.Any(f => f.Length is 0 or > MaximoForma) || fs.Distinct(StringComparer.Ordinal).Count() != fs.Count)
            throw new ErrorDominio(MensajeDatosInvalidos);
        if (modulos is null || funciones is null) throw new ErrorDominio(MensajeDatosInvalidos);
        var ms = new List<ModuloEntrada>();
        foreach (var m in modulos)
        {
            if (m is null || string.IsNullOrWhiteSpace(m.Id) || m.Nombre is null) throw new ErrorDominio(MensajeAlcanceInvalido);
            ms.Add(new ModuloEntrada(m.Id.Trim(), Texto.Opcional(m.Nombre, MaximoNombre)));
        }
        if (ms.Select(m => m.Id).Distinct(StringComparer.Ordinal).Count() != ms.Count) throw new ErrorDominio(MensajeAlcanceInvalido);
        var lista = new List<FuncionEntrada>();
        foreach (var f in funciones)
        {
            if (f is null || string.IsNullOrWhiteSpace(f.Id) || f.Nombre is null || !ms.Any(m => m.Id == f.Modulo)) throw new ErrorDominio(MensajeFuncionInvalida);
            if (f.Priorizada == false) continue;
            lista.Add(new FuncionEntrada(f.Id.Trim(), f.Modulo!, Texto.Opcional(f.Nombre, MaximoNombre), [], [], "", false));
        }
        if (lista.Select(f => f.Id).Distinct(StringComparer.Ordinal).Count() != lista.Count) throw new ErrorDominio(MensajeAlcanceInvalido);
        if (lista.Count > MaximoFunciones) throw new ErrorDominio("El alcance supera el máximo de funciones admitidas.");
        var cat = (catalogo ?? []).Select(c => (c ?? "").Trim()).Where(c => c.Length is > 0 and <= MaximoForma).Distinct(StringComparer.Ordinal).ToList();
        return new(new EstadoSoporteEntrada(ejecucionId, metricaId, Texto.Opcional(sistema, MaximoNombre), origen, fs,
            cat.Count > 0 ? cat : CatalogoPrototipo, ms, lista, PasoMatriz, false, false));
    }

    public static EvaluacionSoporteEntrada Rehidratar(EstadoSoporteEntrada e) => new(e ?? throw new ErrorDominio("Estado de UOp-9-S vacío."));

    // ───────────── Consultas ─────────────

    public FuncionEntrada Funcion(string id) =>
        _e.Funciones.FirstOrDefault(f => f.Id == id) ?? throw new ErrorDominio("La función no existe.");

    /// <summary>Regla de soporte apropiado: revisada, ≥ 1 forma soportada y ninguna faltante (sin soporte parcial, M-03).</summary>
    public static bool SoporteApropiado(FuncionEntrada f) => f.Revisada && f.Soporta.Count > 0 && f.Faltan.Count == 0;

    /// <summary><c>stats()</c>.</summary>
    public (int Total, int Revisadas, int Pendientes, int A, int B) Conteos()
    {
        var total = _e.Funciones.Count;
        var revisadas = _e.Funciones.Count(f => f.Revisada);
        return (total, revisadas, total - revisadas, _e.Funciones.Count(SoporteApropiado), total);
    }

    public bool Completa => _e.Funciones.Count > 0 && _e.Funciones.All(f => f.Revisada);

    public bool TieneDatos => _e.Modificado;

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var c = Conteos();
        return ResultadoMedida.Proporcion(c.A, c.B);
    }

    // ───────────── Acciones ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    /// <summary><c>go(step)</c>: los resultados exigen al menos una función y todas revisadas.</summary>
    public void Navegar(int paso)
    {
        if (paso is < PasoMatriz or > PasoResultados) throw new ErrorDominio("La etapa no existe.");
        if (paso == PasoResultados)
        {
            if (_e.Funciones.Count == 0) throw new ErrorDominio(MensajeSinFunciones);
            var pendientes = Conteos().Pendientes;
            if (pendientes > 0) throw new ErrorDominio(MensajePendientes(pendientes));
        }
        _e = _e with { Paso = paso };
    }

    /// <summary>
    /// Diálogo «Formas de entrada»: opciones = catálogo ∪ formas actuales; «Otra» se añade si no existe (sin distinguir
    /// mayúsculas). Si el conjunto cambia, se filtran las marcas y <b>todas</b> las funciones quedan sin revisar.
    /// </summary>
    public void DefinirFormas(IReadOnlyList<string>? seleccionadas, string? otra)
    {
        var opciones = _e.Catalogo.Concat(_e.Formas).Distinct(StringComparer.Ordinal).ToList();
        var lista = new List<string>();
        foreach (var s in seleccionadas ?? [])
        {
            if (!opciones.Contains(s, StringComparer.Ordinal)) throw new ErrorDominio("Forma de entrada no válida.");
            if (!lista.Contains(s, StringComparer.Ordinal)) lista.Add(s);
        }
        var o = Texto.Opcional(otra, MaximoForma);
        if (o.Length > 0 && !lista.Any(x => string.Equals(x, o, StringComparison.OrdinalIgnoreCase))) lista.Add(o);
        if (lista.Count == 0) throw new ErrorDominio(MensajeAlMenosUnaForma);
        if (lista.Count > MaximoFormas) throw new ErrorDominio(MensajeMaximoFormas);
        var cambio = _e.Formas.Count != lista.Count || _e.Formas.Any(d => !lista.Contains(d));
        if (!cambio) return;
        _e = _e with
        {
            Formas = lista,
            Funciones = _e.Funciones.Select(f => f with
            {
                Soporta = f.Soporta.Where(lista.Contains).ToList(),
                Faltan = f.Faltan.Where(lista.Contains).ToList(),
                Revisada = false
            }).ToList(),
            Modificado = true
        };
    }

    /// <summary>
    /// «Agregar función» / «Editar función»: nombre obligatorio (≤ 180), sin repetir en el módulo (sin distinguir
    /// mayúsculas); cambiar nombre o módulo desmarca «Revisada».
    /// </summary>
    public void GuardarFuncion(string? funcionId, string nuevoId, string? modulo, string? nombre)
    {
        var n = Texto.Opcional(nombre, MaximoNombre);
        if (n.Length == 0) throw new ErrorDominio(MensajeNombreVacio);
        var m = _e.Modulos.FirstOrDefault(x => x.Id == modulo) ?? throw new ErrorDominio("El módulo no existe.");
        var existente = funcionId is null ? null : Funcion(funcionId);
        if (_e.Funciones.Any(x => x.Id != existente?.Id && x.Modulo == m.Id && string.Equals(x.Nombre.Trim(), n, StringComparison.OrdinalIgnoreCase)))
            throw new ErrorDominio(MensajeFuncionDuplicada);
        if (existente is null)
        {
            if (_e.Funciones.Count >= MaximoFunciones) throw new ErrorDominio("Se alcanzó el máximo de funciones.");
            if (_e.Funciones.Any(x => x.Id == nuevoId)) throw new ErrorDominio("Cada función debe tener un identificador diferente.");
            _e = _e with { Funciones = [.. _e.Funciones, new FuncionEntrada(nuevoId, m.Id, n, [], [], "", false)], Modificado = true };
            return;
        }
        if (existente.Nombre == n && existente.Modulo == m.Id) return;
        Reemplazar(existente with { Nombre = n, Modulo = m.Id, Revisada = false });
    }

    /// <summary>«¿Eliminar “…” y sus respuestas?».</summary>
    public void EliminarFuncion(string funcionId)
    {
        var f = Funcion(funcionId);
        _e = _e with { Funciones = _e.Funciones.Where(x => x.Id != f.Id).ToList(), Modificado = true };
    }

    /// <summary>Marcar una forma en un grupo la desmarca del otro; cualquier cambio desmarca «Revisada».</summary>
    public void Marcar(string funcionId, GrupoSoporte grupo, string forma, bool valor)
    {
        var f = Funcion(funcionId);
        if (!_e.Formas.Contains(forma, StringComparer.Ordinal)) throw new ErrorDominio("Forma de entrada no válida.");
        var soporta = f.Soporta.Where(x => x != forma).ToList();
        var faltan = f.Faltan.Where(x => x != forma).ToList();
        if (grupo == GrupoSoporte.Soporta)
        {
            if (valor) soporta.Add(forma);
            else faltan = f.Faltan.ToList();
        }
        else
        {
            if (valor) faltan.Add(forma);
            else soporta = f.Soporta.ToList();
        }
        Reemplazar(f with { Soporta = soporta, Faltan = faltan, Revisada = false });
    }

    /// <summary>«Revisada» exige al menos una marca.</summary>
    public void Revisar(string funcionId, bool revisada)
    {
        var f = Funcion(funcionId);
        if (revisada && f.Soporta.Count == 0 && f.Faltan.Count == 0) throw new ErrorDominio(MensajeMarcaRequerida);
        Reemplazar(f with { Revisada = revisada });
    }

    /// <summary>«Observación · función» (no altera «Revisada»).</summary>
    public void Observar(string funcionId, string? observacion)
    {
        var f = Funcion(funcionId);
        Reemplazar(f with { Observacion = Texto.Opcional(observacion, MaximoObservacion) });
    }

    /// <summary>«Reiniciar respuestas»: borra selecciones, observaciones y revisiones; vuelve a la matriz.</summary>
    public void ReiniciarRespuestas() =>
        _e = _e with
        {
            Funciones = _e.Funciones.Select(f => f with { Soporta = [], Faltan = [], Observacion = "", Revisada = false }).ToList(),
            Paso = PasoMatriz,
            Modificado = true
        };

    private void Reemplazar(FuncionEntrada f) =>
        _e = _e with { Funciones = _e.Funciones.Select(x => x.Id == f.Id ? f : x).ToList(), Modificado = true };
}
