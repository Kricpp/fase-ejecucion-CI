using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.SoporteEntrada;
using static KEM.Aplicacion.Metricas.Procedimientos.FichaHtml;

namespace KEM.Aplicacion.Metricas.SoporteEntrada;

/// <summary>Casos de uso de UOp-9-S · Input device support (prototipo M9).</summary>
public sealed class ProcedimientoSoporteEntrada(DependenciasProcedimiento d)
    : ProcedimientoMetrica<EvaluacionSoporteEntrada, EstadoSoporteEntrada, EvaluacionSoporteEntradaDto>(d),
      IProcedimientoConAcciones<EvaluacionSoporteEntradaDto, AccionSoporteEntrada>
{
    public const string Id = "UOp-9-S";
    public const string ArchivoAlcance = "alcance.json";
    public const string NombreFicha = "Ficha_M9_Input_Device_Support.html";

    /// <summary>B ≥ 1 cuando la evaluación está completa: sin «No aplica».</summary>
    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;
    protected override string MensajeFichaIncompleta => EvaluacionSoporteEntrada.MensajeFichaIncompleta;

    private sealed record ArchivoAlcanceSe(string? Metrica, string? Etiqueta, bool Ilustrativo, bool Sintetico, string? Sistema,
        List<string?>? FormasEntrada, List<string?>? CatalogoFormasEntrada, List<ArchivoModulo?>? Modulos, List<ArchivoFuncion?>? Funciones);
    private sealed record ArchivoModulo(string? Id, string? Nombre);
    private sealed record ArchivoFuncion(string? Id, string? Modulo, string? Nombre, bool? Priorizada);

    protected override async Task<EvaluacionSoporteEntrada> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<ArchivoAlcanceSe>(Id, ArchivoAlcance, ct);
        if (r is null) return EvaluacionSoporteEntrada.Vacia(ejecucionId, Id);
        var a = r.Datos;
        if (!string.Equals(a.Metrica, Id, StringComparison.Ordinal))
            throw new ErrorDominio($"El alcance '{r.Fuente}' no corresponde a la métrica {Id}.");
        var etiqueta = string.IsNullOrWhiteSpace(a.Etiqueta) ? "Alcance de demostración" : a.Etiqueta.Trim();
        return EvaluacionSoporteEntrada.Crear(ejecucionId, Id, a.Sistema, new OrigenAlcance(etiqueta, r.Fuente, r.Huella, a.Ilustrativo || a.Sintetico),
            a.FormasEntrada, a.CatalogoFormasEntrada,
            a.Modulos?.Select(m => m is null ? null : new ModuloEntrada(m.Id ?? "", m.Nombre!)).ToList(),
            a.Funciones?.Select(f => f is null ? null : new DatosFuncionEntrada(f.Id, f.Modulo, f.Nombre, f.Priorizada)).ToList());
    }

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) =>
        (await D.Recursos.ObtenerAsync<ArchivoAlcanceSe>(Id, ArchivoAlcance, ct))?.Huella;

    protected override EvaluacionSoporteEntrada Rehidratar(EstadoSoporteEntrada estado) => EvaluacionSoporteEntrada.Rehidratar(estado);

    protected override void ConservarAlReemplazar(EvaluacionSoporteEntrada anterior, EvaluacionSoporteEntrada nueva)
    {
        if (anterior.Estado.IndicacionesVistas) nueva.MarcarIndicacionesVistas();
    }

    protected override EstadoSoporteEntrada Instantanea(EvaluacionSoporteEntrada e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionSoporteEntrada e) => e.Estado.Origen;
    /// <summary>M9 no usa imágenes.</summary>
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionSoporteEntrada e) => [];

    public Task<EvaluacionSoporteEntradaDto> EjecutarAsync(Guid ejecucionId, AccionSoporteEntrada accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (imagen is not null) throw new ErrorDominio("Esta métrica no admite capturas.");
        if (accion is SeCargarAlcance) return ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case SeIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case SeNavegar n: e.Navegar(n.Paso); break;
                case SeFormas x: e.DefinirFormas(x.Seleccionadas, x.Otra); break;
                case SeGuardarFuncion x: e.GuardarFuncion(x.FuncionId, "fn-" + D.Ids.Nuevo().ToString("N")[^12..], x.Modulo, x.Nombre); break;
                case SeEliminarFuncion x: e.EliminarFuncion(x.FuncionId); break;
                case SeMarcar x: e.Marcar(x.FuncionId, x.Grupo, x.Forma, x.Valor); break;
                case SeRevisar x: e.Revisar(x.FuncionId, x.Revisada); break;
                case SeObservar x: e.Observar(x.FuncionId, x.Observacion); break;
                case SeReiniciar: e.ReiniciarRespuestas(); break;
                default: throw new ErrorDominio("Acción no válida.");
            }
        });
    }

    protected override Task<EvaluacionSoporteEntradaDto> ADtoAsync(ContextoProcedimiento<EvaluacionSoporteEntrada> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var k = e.Conteos();
        return Task.FromResult(new EvaluacionSoporteEntradaDto(encabezado, s.Sistema, s.Formas, s.Catalogo, s.Modulos, s.Funciones,
            s.Paso, s.IndicacionesVistas, k.Total, k.Revisadas, k.Pendientes, k.A, k.B,
            e.Resultado() is { } r ? AResultado(r) : null, c.Mensaje));
    }

    /// <summary><c>Math.round(A/B·100)</c> % (entero, mitades hacia arriba) y «A / B».</summary>
    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? $"{PorcentajeEntero(x)} %" : "—", $"{r.A} / {r.B}");

    /// <summary>Equivalente de <c>Math.round</c> de JavaScript para valores no negativos.</summary>
    public static int PorcentajeEntero(decimal x) => (int)Math.Round(x * 100m, MidpointRounding.AwayFromZero);

    // ───────────── Ficha HTML (Ficha_M9_Input_Device_Support.html), mismo contenido que report() del prototipo ─────────────

    private const string EstilosResultado =
        ".result-cards{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:20px;margin-bottom:28px}" +
        ".result-card{background:white;border:1px solid #e5e9f2;border-radius:16px;padding:27px 28px;min-height:178px;display:flex;flex-direction:column;align-items:flex-start}" +
        ".result-card>span:first-child{font-size:14px;color:#68758b;line-height:1.5}" +
        ".result-card strong{font-size:36px;letter-spacing:-.6px;line-height:1.2;margin:20px 0 9px;color:#182238}" +
        ".result-card small{font-size:12px;color:#68758b;line-height:1.5}" +
        ".result-card.result-primary{background:#5142ee;border-color:#5142ee;color:white}.result-primary>span:first-child,.result-primary strong{color:white}" +
        ".coverage-card{padding:27px 28px}.coverage-card h2{font-size:20px;margin-bottom:12px}" +
        ".coverage-bar{height:16px;display:flex;overflow:hidden;border-radius:12px;background:#edf0f5;margin:25px 0 20px}.coverage-bar span{height:100%}" +
        ".coverage-legend{display:flex;gap:24px;flex-wrap:wrap;color:#68758b;font-size:12px}" +
        ".coverage-legend i{display:inline-block;width:10px;height:10px;border-radius:50%;margin-right:8px}" +
        "@media(max-width:1100px){.result-cards{grid-template-columns:repeat(2,minmax(0,1fr));gap:14px}.result-card{min-height:160px;padding:22px}}" +
        "@media print{.result-cards{grid-template-columns:repeat(4,minmax(0,1fr))}.result-card{padding:14px;min-height:140px}" +
        ".result-card.result-primary{print-color-adjust:exact;-webkit-print-color-adjust:exact}.coverage-bar{print-color-adjust:exact;-webkit-print-color-adjust:exact}.coverage-card{break-inside:avoid}}";

    /// <summary><c>metricSummary()</c> del prototipo.</summary>
    private static string Resumen(int a, int b)
    {
        var sinSoporte = b - a;
        var pct = b > 0 ? (decimal)a / b * 100m : 0m;
        var redondeado = b > 0 ? PorcentajeEntero((decimal)a / b) : 0;
        var ancho = FormatoMedida.Fijo(pct, 4);
        var resto = FormatoMedida.Fijo(100m - pct, 4);
        return "<div class=\"result-cards\">" +
            $"<div class=\"result-card result-primary\"><span>Resultado · X = A / B</span><strong>{redondeado} %</strong><span>{a} / {b}</span></div>" +
            $"<div class=\"result-card\"><span>A · Con soporte apropiado</span><strong>{a}</strong><small>Todas las formas de entrada apropiadas</small></div>" +
            $"<div class=\"result-card\"><span>B · Funciones evaluadas</span><strong>{b}</strong><small>Funciones incluidas en el alcance</small></div>" +
            $"<div class=\"result-card\"><span>Requieren soporte adicional</span><strong>{sinSoporte}</strong><small>Falta alguna forma de entrada apropiada</small></div></div>" +
            "<section class=\"card coverage-card\"><h2>Cobertura de dispositivos de entrada</h2>" +
            $"<p class=\"muted\">{a} de {b} funciones pueden iniciarse con todas las formas de entrada apropiadas.</p>" +
            $"<div class=\"coverage-bar\" role=\"img\" aria-label=\"{redondeado} por ciento con soporte apropiado\"><span style=\"width:{ancho}%;background:#5142ee\"></span><span style=\"width:{resto}%;background:#dc993d\"></span></div>" +
            $"<div class=\"coverage-legend\"><span><i style=\"background:#5142ee\"></i>Con soporte apropiado · {a}</span><span><i style=\"background:#dc993d\"></i>Requieren soporte adicional · {sinSoporte}</span></div></section>";
    }

    /// <summary><c>detail()</c> del prototipo.</summary>
    private static string Detalle(EstadoSoporteEntrada s)
    {
        var sb = new StringBuilder("<table><thead><tr><th>Módulo</th><th>Función</th><th>Actualmente soporta</th><th>No soporta, pero debería soportar</th><th>Observación</th><th>Revisada</th></tr></thead><tbody>");
        foreach (var f in s.Funciones)
        {
            static string Lista(IReadOnlyList<string> l) => l.Count > 0 ? E(string.Join(", ", l)) : "—";
            sb.Append($"<tr><td>{E(s.Modulos.FirstOrDefault(m => m.Id == f.Modulo)?.Nombre)}</td><td>{E(f.Nombre)}</td><td>{Lista(f.Soporta)}</td>" +
                $"<td>{Lista(f.Faltan)}</td><td style=\"white-space:pre-wrap\">{(f.Observacion.Length > 0 ? E(f.Observacion) : "—")}</td><td>{(f.Revisada ? "Sí" : "No")}</td></tr>");
        }
        return sb.Append("</tbody></table>").ToString();
    }

    protected override Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionSoporteEntrada> c, CancellationToken ct)
    {
        var s = c.Evaluacion.Estado;
        var k = c.Evaluacion.Conteos();
        var html = "<!doctype html><html lang=\"es\"><head><meta charset=\"utf-8\"><title>KEM · Ficha de evaluación</title><style>" +
            "body{font:14px system-ui;color:#182238;margin:40px;line-height:1.6}h1{font-size:25px}table{width:100%;border-collapse:collapse;font-size:12px}" +
            "th,td{padding:10px;border:1px solid #dfe3ee;text-align:left;vertical-align:top}th{background:#f3f2ff}" +
            "button{padding:10px 15px;background:#4f46e5;color:white;border:0;border-radius:7px;cursor:pointer}" +
            "@media print{button{display:none}body{margin:12px}thead{display:table-header-group}tr{break-inside:avoid}@page{size:A4 landscape;margin:14mm}}" +
            EstilosResultado + "</style></head><body><button onclick=\"window.print()\">Imprimir / Guardar PDF</button>" +
            "<p>KEM · Operabilidad · Métrica 9</p><h1>Soporte de dispositivos de entrada</h1>" +
            $"<p>{E(s.Sistema)}</p>{Resumen(k.A, k.B)}{Detalle(s)}</body></html>";
        return Task.FromResult(new ArchivoDescargable(NombreFicha, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html)));
    }
}
