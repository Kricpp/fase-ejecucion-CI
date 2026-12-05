using Accesibilidad.Aplicacion.Metricas;

namespace Accesibilidad.Aplicacion.Comun;

public enum TipoError
{
    /// <summary>400</summary>
    Validacion,
    /// <summary>404</summary>
    NoEncontrado,
    /// <summary>409</summary>
    Conflicto,
    /// <summary>422 (D8)</summary>
    Pendientes,
    /// <summary>501: la vía automática (extractor LLM) está desactivada.</summary>
    NoImplementado,
    /// <summary>502: el proveedor externo respondió algo inutilizable.</summary>
    ProveedorInvalido,
    /// <summary>503: el proveedor externo no respondió (timeout, 429, 503) o no está configurado.</summary>
    ProveedorNoDisponible,
}

/// <summary>Resultado de un caso de uso. La API lo traduce a HTTP + ProblemDetails.</summary>
public sealed class Resultado<T>
{
    private Resultado() { }

    public T? Valor { get; private init; }
    public TipoError? Error { get; private init; }
    public string Titulo { get; private init; } = string.Empty;
    public string? Detalle { get; private init; }
    public IReadOnlyDictionary<string, string[]> Errores { get; private init; } = new Dictionary<string, string[]>();
    public IReadOnlyList<ParPendiente> Pendientes { get; private init; } = Array.Empty<ParPendiente>();
    public bool Exito => Error is null;

    public static Resultado<T> Ok(T valor) => new() { Valor = valor };

    public static Resultado<T> NoEncontrado(string titulo) => new() { Error = TipoError.NoEncontrado, Titulo = titulo };

    public static Resultado<T> Conflicto(string titulo, IDictionary<string, string[]>? errores = null) =>
        new() { Error = TipoError.Conflicto, Titulo = titulo, Errores = new Dictionary<string, string[]>(errores ?? new Dictionary<string, string[]>()) };

    public static Resultado<T> Invalido(string titulo, IDictionary<string, string[]> errores) =>
        new() { Error = TipoError.Validacion, Titulo = titulo, Errores = new Dictionary<string, string[]>(errores) };

    /// <summary>Errores sin campos asociados (p. ej. 501, 502, 503 del extractor).</summary>
    public static Resultado<T> Fallo(TipoError error, string titulo, string? detalle = null) =>
        new() { Error = error, Titulo = titulo, Detalle = detalle };

    public static Resultado<T> ConPendientes(IReadOnlyList<ParPendiente> pendientes) => new()
    {
        Error = TipoError.Pendientes,
        Titulo = $"Hay {pendientes.Count} pares (función, criterio) en Pendiente dentro del nivel objetivo (D8).",
        Pendientes = pendientes,
    };
}

/// <summary>Acumula errores de validación por campo.</summary>
public sealed class Errores
{
    private readonly Dictionary<string, List<string>> _errores = new();

    public bool Hay => _errores.Count > 0;

    public void Agregar(string campo, string mensaje)
    {
        if (!_errores.TryGetValue(campo, out var lista)) _errores[campo] = lista = new List<string>();
        lista.Add(mensaje);
    }

    public IDictionary<string, string[]> ComoDiccionario() => _errores.ToDictionary(e => e.Key, e => e.Value.ToArray());
}
