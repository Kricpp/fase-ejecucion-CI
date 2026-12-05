using System.Globalization;
using System.Text;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Dominio.Metricas.MonitoreoEstado;

/// <summary>Función o proceso que necesita monitoreo (unidad de observación; cuenta una vez en B).</summary>
public sealed record FuncionMonitoreo(
    string Id, string Nombre, IReadOnlyList<string> Estados, string Motivo, bool? Respuesta, string Observacion);

public sealed record EstadoMonitoreoEstado(
    Guid EjecucionId,
    string MetricaId,
    string Sistema,
    string Evaluador,
    IReadOnlyList<FuncionMonitoreo> Funciones,
    int Paso,
    bool IndicacionesVistas,
    bool Modificado);

/// <summary>
/// UOp-5-S · Monitoreo del estado de funciones (prototipo M5). Sin datos precargados: el evaluador registra las
/// funciones (B) y verifica si el sistema permite conocer su estado (A = respuestas Sí). X = A/B.
/// </summary>
public sealed class EvaluacionMonitoreoEstado : IEvaluacionMetrica
{
    public const int PasoFunciones = 0, PasoVerificacion = 1, PasoResultados = 2;
    public const int MaximoFunciones = 1000, MaximoNombre = 200, MaximoEstado = 120, MaximoEstados = 30, MaximoTexto = 2000;

    public const string MensajeSinFunciones = "Añade al menos una función.";
    public const string MensajeIncompleto = "Completa el checklist de todas las funciones.";
    public const string MensajeFuncionIncompleta = "Complete la función y registre al menos un estado o indicador.";
    public const string MensajeFuncionRepetida = "Esta función ya está registrada. Edite el registro existente.";
    public const string MensajeEstadoRepetido = "Este estado o indicador ya está registrado.";
    public const string MensajeMaximoEstados = "Puede registrar hasta 30 estados o indicadores por función.";
    public const string MensajeFuncionActualizada = "Función actualizada. Verifique nuevamente su monitoreo.";

    private EstadoMonitoreoEstado _e;

    private EvaluacionMonitoreoEstado(EstadoMonitoreoEstado e) => _e = e;

    public EstadoMonitoreoEstado Estado => _e;
    public Guid EjecucionId => _e.EjecucionId;
    public string MetricaId => _e.MetricaId;

    public static EvaluacionMonitoreoEstado Crear(Guid ejecucionId, string metricaId) =>
        new(new EstadoMonitoreoEstado(ejecucionId, metricaId, "", "", [], PasoFunciones, false, false));

    public static EvaluacionMonitoreoEstado Rehidratar(EstadoMonitoreoEstado e) =>
        new(e ?? throw new ErrorDominio("Estado de UOp-5-S vacío."));

    // ───────────── Consultas ─────────────

    /// <summary><c>stats()</c>: A (Sí), B (funciones) y respondidas.</summary>
    public (int A, int B, int Respondidas) Conteos() =>
        (_e.Funciones.Count(f => f.Respuesta == true), _e.Funciones.Count, _e.Funciones.Count(f => f.Respuesta is not null));

    public bool Completa => _e.Funciones.Count > 0 && _e.Funciones.All(f => f.Respuesta is not null);

    public bool TieneDatos => _e.Modificado || _e.Funciones.Count > 0 || _e.Sistema.Length > 0 || _e.Evaluador.Length > 0;

    public ResultadoMedida? Resultado()
    {
        if (!Completa) return null;
        var c = Conteos();
        return ResultadoMedida.Proporcion(c.A, c.B);
    }

    public bool Permitido(int paso) => paso switch
    {
        PasoFunciones => true,
        PasoVerificacion => _e.Funciones.Count > 0,
        PasoResultados => Completa,
        _ => false
    };

    public FuncionMonitoreo Funcion(string id) =>
        _e.Funciones.FirstOrDefault(f => f.Id == id) ?? throw new ErrorDominio("La función no existe.");

    /// <summary>Normalización del prototipo: minúsculas, sin diacríticos y espacios colapsados.</summary>
    public static string Normalizar(string t)
    {
        var d = t.ToLower(CultureInfo.GetCultureInfo("es")).Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in d)
            if (ch is < '̀' or > 'ͯ') sb.Append(ch);
        return string.Join(' ', sb.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    // ───────────── Acciones ─────────────

    public void MarcarIndicacionesVistas() => _e = _e with { IndicacionesVistas = true };

    /// <summary><c>go(step)</c>: Verificación exige ≥ 1 función; Resultados, el checklist completo.</summary>
    public void Navegar(int paso)
    {
        if (paso == PasoVerificacion && !Permitido(paso)) throw new ErrorDominio(MensajeSinFunciones);
        if (paso == PasoResultados && !Permitido(paso)) throw new ErrorDominio(MensajeIncompleto);
        if (!Permitido(paso)) throw new ErrorDominio("La etapa no existe.");
        _e = _e with { Paso = paso };
    }

    /// <summary>Sistema y evaluador (≤ 200); <c>null</c> conserva el valor actual.</summary>
    public void DefinirDatos(string? sistema, string? evaluador) =>
        _e = _e with
        {
            Sistema = sistema is null ? _e.Sistema : Texto.Opcional(sistema, MaximoNombre),
            Evaluador = evaluador is null ? _e.Evaluador : Texto.Opcional(evaluador, MaximoNombre),
            Modificado = true
        };

    public void AgregarFuncion(string id, string? nombre, IEnumerable<string>? estados, string? motivo)
    {
        if (_e.Funciones.Count >= MaximoFunciones) throw new ErrorDominio("Se alcanzó el máximo de funciones.");
        if (_e.Funciones.Any(f => f.Id == id)) throw new ErrorDominio("Cada función debe tener un identificador diferente.");
        var (n, es, m) = Validar(null, nombre, estados, motivo);
        _e = _e with { Funciones = [.. _e.Funciones, new FuncionMonitoreo(id, n, es, m, null, "")], Modificado = true };
    }

    /// <summary>
    /// Precarga local de funciones candidatas (archivo auxiliar, sin SRS ni IA): agrega las que no estén ya registradas
    /// (mismo nombre normalizado) y devuelve cuántas añadió. No asigna respuestas.
    /// </summary>
    public int AgregarCandidatas(IEnumerable<(string? Nombre, IReadOnlyList<string> Estados)> candidatas, Func<string> nuevoId)
    {
        var n = 0;
        foreach (var (nombre, estados) in candidatas ?? [])
        {
            if (string.IsNullOrWhiteSpace(nombre) || _e.Funciones.Any(f => Normalizar(f.Nombre) == Normalizar(nombre))) continue;
            AgregarFuncion(nuevoId(), nombre, estados, null);
            n++;
        }
        return n;
    }

    /// <summary>
    /// Editar: cambiar el nombre o los estados borra la respuesta y la observación. Devuelve el mensaje del prototipo si
    /// hubo que verificar de nuevo.
    /// </summary>
    public string? EditarFuncion(string id, string? nombre, IEnumerable<string>? estados, string? motivo)
    {
        var f = Funcion(id);
        var (n, es, m) = Validar(id, nombre, estados, motivo);
        var cambia = f.Nombre != n || !f.Estados.SequenceEqual(es);
        Reemplazar(cambia ? f with { Nombre = n, Estados = es, Motivo = m, Respuesta = null, Observacion = "" } : f with { Motivo = m });
        return cambia ? MensajeFuncionActualizada : null;
    }

    /// <summary>«Se eliminarán la función y su respuesta del cálculo.».</summary>
    public void EliminarFuncion(string id)
    {
        Funcion(id);
        var resto = _e.Funciones.Where(f => f.Id != id).ToList();
        _e = _e with { Funciones = resto, Paso = resto.Count == 0 ? PasoFunciones : _e.Paso, Modificado = true };
        if (_e.Paso == PasoResultados && !Completa) _e = _e with { Paso = PasoVerificacion };
    }

    public void Responder(string id, bool valor) => Reemplazar(Funcion(id) with { Respuesta = valor });

    public void Observar(string id, string? observacion) =>
        Reemplazar(Funcion(id) with { Observacion = Texto.Opcional(observacion, MaximoTexto) });

    /// <summary>«Reiniciar respuestas»: conserva la lista de funciones y vuelve a Verificación.</summary>
    public void ReiniciarRespuestas()
    {
        if (_e.Funciones.Count == 0) throw new ErrorDominio("No hay funciones registradas.");
        _e = _e with
        {
            Funciones = _e.Funciones.Select(f => f with { Respuesta = null, Observacion = "" }).ToList(),
            Paso = PasoVerificacion, Modificado = true
        };
    }

    /// <summary>«Nueva evaluación»: borra funciones, respuestas y datos de la evaluación.</summary>
    public void NuevaEvaluacion() =>
        _e = _e with { Sistema = "", Evaluador = "", Funciones = [], Paso = PasoFunciones, Modificado = false };

    private (string Nombre, List<string> Estados, string Motivo) Validar(string? id, string? nombre, IEnumerable<string>? estados, string? motivo)
    {
        var n = (nombre ?? "").Trim();
        var lista = new List<string>();
        foreach (var bruto in estados ?? [])
        {
            var t = (bruto ?? "").Trim();
            if (t.Length == 0) continue;
            if (t.Length > MaximoEstado) throw new ErrorDominio($"El texto no puede superar {MaximoEstado} caracteres.");
            if (lista.Any(v => Normalizar(v) == Normalizar(t))) throw new ErrorDominio(MensajeEstadoRepetido);
            if (lista.Count >= MaximoEstados) throw new ErrorDominio(MensajeMaximoEstados);
            lista.Add(t);
        }
        if (n.Length == 0 || lista.Count == 0) throw new ErrorDominio(MensajeFuncionIncompleta);
        if (n.Length > MaximoNombre) throw new ErrorDominio($"El texto no puede superar {MaximoNombre} caracteres.");
        if (_e.Funciones.Any(f => f.Id != id && Normalizar(f.Nombre) == Normalizar(n))) throw new ErrorDominio(MensajeFuncionRepetida);
        return (n, lista, Texto.Opcional(motivo, MaximoTexto));
    }

    private void Reemplazar(FuncionMonitoreo f) =>
        _e = _e with { Funciones = _e.Funciones.Select(x => x.Id == f.Id ? f : x).ToList(), Modificado = true };
}
