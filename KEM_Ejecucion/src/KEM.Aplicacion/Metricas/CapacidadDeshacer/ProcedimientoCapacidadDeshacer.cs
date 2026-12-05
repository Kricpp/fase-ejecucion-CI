using System.Globalization;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Dominio;
using KEM.Dominio.Metricas.CapacidadDeshacer;
using KEM.Dominio.Metricas.Comun;
using static KEM.Aplicacion.Metricas.Procedimientos.FichaHtml;

namespace KEM.Aplicacion.Metricas.CapacidadDeshacer;

/// <summary>Casos de uso de UOp-6-S · Undo capability (prototipo M6).</summary>
public sealed class ProcedimientoCapacidadDeshacer(DependenciasProcedimiento d)
    : ProcedimientoMetrica<EvaluacionCapacidadDeshacer, EstadoCapacidadDeshacer, EvaluacionCapacidadDeshacerDto>(d),
      IProcedimientoConAcciones<EvaluacionCapacidadDeshacerDto, AccionCapacidadDeshacer>
{
    public const string Id = "UOp-6-S";
    public const string ArchivoAlcance = "alcance.json";
    public const string NombreFicha = "Ficha_KEM_UOp-6-S.html";

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1", PermiteNoAplicable: true,
        JustificacionNoAplica: "B = 0 · No se identificaron tareas que requieran protección: el resultado no aplica (regla del prototipo M6).");

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;
    protected override string MensajeFichaIncompleta => "Responda todas las tareas antes de descargar la ficha.";

    private sealed record ArchivoAlcanceUd(string? Metrica, string? Etiqueta, bool Ilustrativo, bool Sintetico, string? Sistema,
        string? Fuente, List<ArchivoModulo?>? Modulos, List<ArchivoTarea?>? Tareas);
    private sealed record ArchivoModulo(string? Id, string? Nombre);
    private sealed record ArchivoTarea(string? Id, string? Modulo, string? Nombre, string? Criticidad, string? Frecuencia,
        bool? Priorizada, List<string?>? Pasos, string? Captura, bool? CapturaReferencia,
        string? ManualUrl = null, string? Consulta = null);

    private string Hoy() => FechaIsoLima(D.Reloj.Ahora);

    protected override async Task<EvaluacionCapacidadDeshacer> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<ArchivoAlcanceUd>(Id, ArchivoAlcance, ct);
        if (r is null) return EvaluacionCapacidadDeshacer.Vacia(ejecucionId, Id, Hoy());
        var a = r.Datos;
        if (!string.Equals(a.Metrica, Id, StringComparison.Ordinal))
            throw new ErrorDominio($"El alcance '{r.Fuente}' no corresponde a la métrica {Id}.");
        var etiqueta = string.IsNullOrWhiteSpace(a.Etiqueta) ? "Inventario de demostración" : a.Etiqueta.Trim();
        var modulos = a.Modulos?.Select(m => m is null ? null! : new ModuloDeshacer(m.Id ?? "", m.Nombre ?? "")).ToList();
        var tareas = a.Tareas?.Select(t => t is null ? null! : new DatosTareaDeshacer(t.Id, t.Modulo, t.Nombre, t.Criticidad, t.Frecuencia,
            t.Priorizada, t.Pasos, string.IsNullOrWhiteSpace(t.Captura) ? null : ImagenRef.DeDemostracion(t.Captura),
            t.CapturaReferencia ?? true, t.ManualUrl, t.Consulta)).ToList();
        return EvaluacionCapacidadDeshacer.Crear(ejecucionId, Id, a.Sistema, a.Fuente,
            new OrigenAlcance(etiqueta, r.Fuente, r.Huella, a.Ilustrativo || a.Sintetico), modulos, tareas, Hoy());
    }

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) =>
        (await D.Recursos.ObtenerAsync<ArchivoAlcanceUd>(Id, ArchivoAlcance, ct))?.Huella;

    protected override EvaluacionCapacidadDeshacer Rehidratar(EstadoCapacidadDeshacer estado) => EvaluacionCapacidadDeshacer.Rehidratar(estado);

    protected override void ConservarAlReemplazar(EvaluacionCapacidadDeshacer anterior, EvaluacionCapacidadDeshacer nueva)
    {
        if (anterior.Estado.IndicacionesVistas) nueva.MarcarIndicacionesVistas();
    }

    protected override EstadoCapacidadDeshacer Instantanea(EvaluacionCapacidadDeshacer e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionCapacidadDeshacer e) => e.Estado.Origen;
    /// <summary>Las capturas son recursos de demostración reemplazables; M6 no admite cargar capturas.</summary>
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionCapacidadDeshacer e) => [];

    public Task<EvaluacionCapacidadDeshacerDto> EjecutarAsync(Guid ejecucionId, AccionCapacidadDeshacer accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (imagen is not null) throw new ErrorDominio("Esta métrica no admite capturas.");
        if (accion is UdCargarAlcance) return ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case UdIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case UdNavegar n: e.Navegar(n.Paso); break;
                case UdDatos x: e.DefinirDatos(x.Evaluador, x.Fecha); break;
                case UdResponder x: e.Responder(x.TareaId, x.Pregunta, x.Valor); break;
                case UdObservar x: e.Observar(x.TareaId, x.Observacion); break;
                case UdNuevaEvaluacion: e.NuevaEvaluacion(Hoy()); break;
                default: throw new ErrorDominio("Acción no válida.");
            }
        });
    }

    protected override async Task<EvaluacionCapacidadDeshacerDto> ADtoAsync(ContextoProcedimiento<EvaluacionCapacidadDeshacer> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var k = e.Conteos();
        int tareasAlcance = 0;
        string? sistemaAlcance = null;
        try
        {
            var r = await D.Recursos.ObtenerAsync<ArchivoAlcanceUd>(Id, ArchivoAlcance, ct);
            if (r is not null)
            {
                tareasAlcance = r.Datos.Tareas?.Count(t => t is not null && t.Priorizada != false) ?? 0;
                sistemaAlcance = r.Datos.Sistema;
            }
        }
        catch (ErrorDominio) { /* el inventario configurado se valida al cargarlo */ }
        string? manual = null;
        try
        {
            var m = (await D.Recursos.ObtenerAsync<ArchivoReferenciasUd>(Id, "referencias.json", ct))?.Datos.ManualUrl;
            if (Uri.TryCreate(m, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp)) manual = m;
        }
        catch (ErrorDominio) { /* referencia opcional */ }
        return new EvaluacionCapacidadDeshacerDto(encabezado, s.Sistema, s.Fuente, s.Evaluador, s.Fecha, s.Modulos, s.Tareas,
            s.Tareas.Where(EvaluacionCapacidadDeshacer.TareaCompleta).Select(t => t.Id).ToList(), s.Paso, s.IndicacionesVistas,
            k.Total, k.Respondidas, k.Pendientes, k.A, k.B, k.SinProteccion, k.FueraDeB, tareasAlcance, sistemaAlcance,
            e.Resultado() is { } r2 ? AResultado(r2) : null, c.Mensaje, manual);
    }

    /// <summary>Archivo auxiliar con el enlace al manual (no forma parte del alcance ni de su huella).</summary>
    private sealed record ArchivoReferenciasUd(string? Metrica, string? ManualUrl);

    /// <summary>
    /// <c>Intl.NumberFormat('es-PE',{maximumFractionDigits:1}).format(x*100)+' %'</c> y «A / B · X = x.toFixed(3)»;
    /// B = 0 → «No aplica».
    /// </summary>
    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? FormatoMedida.Porcentaje(x, 1, " %") : "No aplica",
        r.X is { } y ? $"{r.A} / {r.B} · X = {FormatoMedida.Fijo(y, 3)}" : "No se identificaron tareas que requieran protección.");

    // ───────────── Ficha HTML (Ficha_KEM_UOp-6-S.html), mismo contenido que report() del prototipo ─────────────

    protected override Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionCapacidadDeshacer> c, CancellationToken ct)
    {
        var s = c.Evaluacion.Estado;
        var k = c.Evaluacion.Conteos();
        string Modulo(TareaDeshacer t) => s.Modulos.FirstOrDefault(m => m.Id == t.Modulo)?.Nombre ?? "";
        static string SiNo(bool? v) => v == true ? "Sí" : "No";
        static string Nivel(string n) => n.Length > 0 ? n : "Sin definir";
        var detalle = new StringBuilder();
        foreach (var t in s.Tareas)
        {
            var prot = EvaluacionCapacidadDeshacer.Protegida(t);
            var procedimiento = t.Pasos.Count > 0
                ? $"<ol>{string.Concat(t.Pasos.Select(p => "<li>" + E(p) + "</li>"))}</ol>"
                : $"<br>Procedimiento: {E(t.ManualUrl ?? "buscar «" + (t.Consulta ?? t.Nombre) + "» en el repositorio de soporte")}";
            detalle.Append($"<tr><td>{E(Modulo(t))}</td><td><b>{E(t.Nombre)}</b>{procedimiento}</td>" +
                $"<td>{E(Nivel(t.Criticidad))}</td><td>{E(Nivel(t.Frecuencia))}</td><td>{SiNo(t.Deshacer)}</td><td>{SiNo(t.Confirmar)}</td>" +
                $"<td>{(prot ? "Ya tiene" : SiNo(t.Necesita))}</td><td>{(prot ? 1 : 0)}</td><td>{(EvaluacionCapacidadDeshacer.Incluida(t) ? 1 : 0)}</td><td>{E(t.Observacion)}</td></tr>");
        }
        var x = k.B > 0 ? (decimal)k.A / k.B : (decimal?)null;
        var resultado = x is { } v
            ? $"{k.A} / {k.B} = {FormatoMedida.Fijo(v, 3)} ({FormatoMedida.Fijo(v * 100, 1)} %)"
            : "No aplica (B = 0)";
        var html = "<!doctype html><html lang=\"es\"><meta charset=\"utf-8\"><title>Ficha · UOp-6-S</title><style>" +
            "body{font:14px system-ui;color:#182238;margin:40px}h1{color:#4f46e5}p{line-height:1.7}table{border-collapse:collapse;width:100%;font-size:12px}" +
            "td,th{border:1px solid #ddd;padding:10px;text-align:left;vertical-align:top}th{background:#f3f2ff}ol{padding-left:18px}" +
            "@media print{body{margin:10px}tr{break-inside:avoid}}</style>" +
            "<h1>Capacidad de deshacer · UOp-6-S</h1>" +
            $"<p><b>Sistema:</b> {E(s.Sistema)}<br><b>Evaluador:</b> {E(s.Evaluador.Length > 0 ? s.Evaluador : "Sin registrar")}<br><b>Fecha:</b> {E(s.Fecha)}<br><b>Inventario:</b> {E(s.Fuente)}</p>" +
            "<p><b>Objetivo:</b> Determinar la proporción de tareas que ofrecen deshacer o reconfirmación entre las que se benefician de estas opciones.</p>" +
            $"<p><b>A = {k.A}</b> · Tareas que permiten deshacer o solicitan reconfirmación.<br><b>B = {k.B}</b> · Tareas que ya cuentan con protección más las que deberían tenerla.<br>" +
            $"<b>X = A / B: {resultado}.</b><br>Tareas fuera de B: {k.FueraDeB}. Cada tarea se cuenta una vez; criticidad y frecuencia no ponderan el cálculo.</p>" +
            "<table><thead><tr><th>Módulo</th><th>Tarea y pasos</th><th>Criticidad</th><th>Frecuencia</th><th>Permite deshacer</th><th>Solicita confirmación</th>" +
            $"<th>Debería tener protección*</th><th>A</th><th>B</th><th>Observación</th></tr></thead><tbody>{detalle}</tbody></table>" +
            "<p>* Se consulta solo cuando ambas opciones están ausentes. Un mensaje posterior a la ejecución no cuenta como reconfirmación.</p></html>";
        return Task.FromResult(new ArchivoDescargable(NombreFicha, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html)));
    }
}
