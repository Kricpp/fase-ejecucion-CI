using System.Globalization;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.ConsistenciaApariencia;
using static KEM.Aplicacion.Metricas.Procedimientos.FichaHtml;

namespace KEM.Aplicacion.Metricas.ConsistenciaApariencia;

/// <summary>Casos de uso de UOp-8-S · Appearance consistency (prototipo M8). X = 1 − A/B.</summary>
public sealed class ProcedimientoConsistenciaApariencia(DependenciasProcedimiento d)
    : ProcedimientoMetrica<EvaluacionConsistenciaApariencia, EstadoConsistenciaApariencia, EvaluacionConsistenciaAparienciaDto>(d),
      IProcedimientoConAcciones<EvaluacionConsistenciaAparienciaDto, AccionConsistenciaApariencia>
{
    public const string Id = "UOp-8-S";
    public const string ArchivoAlcance = "alcance.json";
    public const string NombreFicha = "KEM_M8_Ficha_Consistencia_Apariencia.html";

    /// <summary>Al completar, todas las pantallas están en grupos de ≥ 2 (B ≥ 2): no hay «No aplica».</summary>
    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;
    protected override string MensajeFichaIncompleta => EvaluacionConsistenciaApariencia.MensajeFichaIncompleta;

    /// <summary>Solo se leen sistema, alcance y pantallas: los grupos/marcas residuales del prototipo no se cargan (M-06).</summary>
    private sealed record ArchivoAlcanceAp(string? Metrica, string? Etiqueta, bool Ilustrativo, bool Sintetico, string? Sistema,
        string? Alcance, List<ArchivoPantalla?>? Pantallas);
    private sealed record ArchivoPantalla(string? Id, string? Nombre, string? Modulo, string? Submodulo, string? Captura);

    protected override async Task<EvaluacionConsistenciaApariencia> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<ArchivoAlcanceAp>(Id, ArchivoAlcance, ct);
        if (r is null) return EvaluacionConsistenciaApariencia.Vacia(ejecucionId, Id);
        var a = r.Datos;
        if (!string.Equals(a.Metrica, Id, StringComparison.Ordinal))
            throw new ErrorDominio($"El alcance '{r.Fuente}' no corresponde a la métrica {Id}.");
        var etiqueta = string.IsNullOrWhiteSpace(a.Etiqueta) ? "Inventario de demostración" : a.Etiqueta.Trim();
        return EvaluacionConsistenciaApariencia.Crear(ejecucionId, Id, a.Sistema, a.Alcance,
            new OrigenAlcance(etiqueta, r.Fuente, r.Huella, a.Ilustrativo || a.Sintetico),
            a.Pantallas?.Select(p => p is null ? null : new PantallaApariencia(p.Id ?? "", p.Nombre ?? "", p.Modulo ?? "", p.Submodulo ?? "",
                string.IsNullOrWhiteSpace(p.Captura) ? null : ImagenRef.DeDemostracion(p.Captura))).ToList());
    }

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) =>
        (await D.Recursos.ObtenerAsync<ArchivoAlcanceAp>(Id, ArchivoAlcance, ct))?.Huella;

    protected override EvaluacionConsistenciaApariencia Rehidratar(EstadoConsistenciaApariencia estado) => EvaluacionConsistenciaApariencia.Rehidratar(estado);

    protected override void ConservarAlReemplazar(EvaluacionConsistenciaApariencia anterior, EvaluacionConsistenciaApariencia nueva)
    {
        if (anterior.Estado.IndicacionesVistas) nueva.MarcarIndicacionesVistas();
    }

    protected override EstadoConsistenciaApariencia Instantanea(EvaluacionConsistenciaApariencia e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionConsistenciaApariencia e) => e.Estado.Origen;
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionConsistenciaApariencia e) => [];

    public Task<EvaluacionConsistenciaAparienciaDto> EjecutarAsync(Guid ejecucionId, AccionConsistenciaApariencia accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (imagen is not null) throw new ErrorDominio("Esta métrica no admite capturas.");
        if (accion is AcCargarAlcance) return ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case AcIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case AcNavegar n: e.Navegar(n.Paso); break;
                case AcIrAComparar: e.IrAComparar(); break;
                case AcActivarGrupo x: e.ActivarGrupo(x.GrupoId); break;
                case AcCrearGrupo: e.CrearGrupo("G-" + D.Ids.Nuevo().ToString("N")[^10..]); break;
                case AcEditarGrupo x: e.EditarGrupo(x.GrupoId, x.Nombre, x.Criterio); break;
                case AcEliminarGrupo x: e.EliminarGrupo(x.GrupoId); break;
                case AcMover x: e.Mover(x.PantallaId, string.IsNullOrEmpty(x.GrupoId) ? null : x.GrupoId, x.AntesDe); break;
                case AcReordenar x: e.Reordenar(x.PantallaId, x.Posicion); break;
                case AcMarcar x: e.Marcar(x.PantallaId, x.Discordante); break;
                case AcAspectos x: e.DefinirAspectos(x.PantallaId, x.Aspectos); break;
                case AcObservar x: e.Observar(x.PantallaId, x.Observacion); break;
                case AcConfirmarGrupo x:
                    e.ConfirmarGrupo(x.GrupoId);
                    c.Mensaje = EvaluacionConsistenciaApariencia.MensajeConfirmado;
                    break;
                case AcEvaluador x: e.DefinirEvaluador(x.Evaluador); break;
                case AcNuevaEvaluacion: e.NuevaEvaluacion(); break;
                default: throw new ErrorDominio("Acción no válida.");
            }
        });
    }

    protected override Task<EvaluacionConsistenciaAparienciaDto> ADtoAsync(ContextoProcedimiento<EvaluacionConsistenciaApariencia> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var k = e.Conteos();
        return Task.FromResult(new EvaluacionConsistenciaAparienciaDto(encabezado, s.Sistema, s.Alcance, s.Evaluador, s.Pantallas, s.Grupos,
            s.Marcas, e.SinAgrupar().Select(p => p.Id).ToList(), e.Problemas(), s.Paso, s.GrupoActivo, s.IndicacionesVistas,
            k.A, k.B, k.Confirmados, e.Resultado() is { } r ? AResultado(r) : null, c.Mensaje));
    }

    /// <summary>
    /// <c>X.toFixed(2).replace('.',',')</c> y <c>(X*100).toFixed(1).replace('.',',')+' % · X = 1 − A/B'</c>.
    /// </summary>
    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? FormatoMedida.Fijo(x, 2).Replace('.', ',') : "—",
        r.X is { } y ? $"{FormatoMedida.Fijo(y * 100, 1).Replace('.', ',')} % · X = 1 − {r.A}/{r.B}" : "Se calcula al finalizar la revisión.");

    // ───────────── Ficha HTML (KEM_M8_Ficha_Consistencia_Apariencia.html), mismo contenido que report() ─────────────

    protected override async Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionConsistenciaApariencia> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var (a, b, _) = e.Conteos();
        var x = 1m - (decimal)a / b;
        var imagenes = new Dictionary<string, string>();
        foreach (var p in s.Pantallas)
            imagenes[p.Id] = await DataUriAsync(c.Ejecucion.Id, p.Captura, ct) ?? "";
        var h = new StringBuilder();
        h.Append("<!doctype html><html lang=\"es\"><meta charset=\"utf-8\"><title>Ficha · Consistencia de la apariencia</title><style>")
         .Append("body{font:14px system-ui;color:#182238;max-width:1100px;margin:35px auto;padding:0 24px}h1{font-size:26px}h2{font-size:20px;color:#4f46e5;margin-top:35px}p{line-height:1.6}")
         .Append("table{width:100%;border-collapse:collapse;font-size:12px}td,th{padding:12px;border:1px solid #ddd;text-align:left;vertical-align:top}th{background:#f3f2ff}")
         .Append(".shots{display:grid;grid-template-columns:1fr 1fr;gap:18px}.shot{border:1px solid #ddd;border-radius:8px;padding:12px;break-inside:avoid}.shot img{width:100%;height:230px;object-fit:contain}")
         .Append(".red{color:#b54354}.green{color:#167b60}.formula{padding:18px;background:#f3f2ff;border-radius:8px}button{padding:10px 18px;cursor:pointer}")
         .Append("@media print{button{display:none}body{margin:0;padding:0}.shot img{height:180px}h2{break-after:avoid}table{font-size:10px}}@page{size:A4;margin:15mm}</style>")
         .Append("<button onclick=\"window.print()\">Imprimir / Guardar como PDF</button><p>KEM · Capacidad de interacción · Operabilidad · M8 / UOp-8-S</p>")
         .Append("<h1>Ficha de evaluación: Consistencia de la apariencia</h1>")
         .Append($"<p><b>Sistema:</b> {E(s.Sistema)}<br><b>Alcance:</b> {E(s.Alcance.Length > 0 ? s.Alcance : "Según inventario heredado")}<br>")
         .Append($"<b>Evaluador:</b> {E(s.Evaluador.Length > 0 ? s.Evaluador : "No consignado")}<br><b>Fecha de emisión (Lima):</b> {E(FechaHoraLima(D.Reloj.Ahora))}</p>")
         .Append("<p><b>Objetivo:</b> evaluar la consistencia de la apariencia de interfaces con elementos similares.<br><b>Evaluadores:</b> usuarios familiarizados con las tareas que se realizan en el sistema.</p>")
         .Append($"<div class=\"formula\"><b>X = 1 − A/B = 1 − {a}/{b} = {FormatoMedida.Fijo(x, 2)} ({FormatoMedida.Fijo(x * 100, 1)} %)</b>")
         .Append($"<p>A = {a} interfaces con elementos similares y apariencia diferente.<br>B = {b} interfaces con elementos similares.<br>Se cuenta cada pantalla una vez. Todas las pantallas y todos los grupos han sido revisados.</p></div>")
         .Append("<h2>Inventario del alcance</h2><table><tr><th>ID</th><th>Pantalla</th><th>Módulo / submódulo</th><th>Grupo</th></tr>");
        foreach (var p in s.Pantallas)
            h.Append($"<tr><td>{E(p.Id)}</td><td>{E(p.Nombre)}</td><td>{E(p.Modulo)} / {E(p.Submodulo)}</td><td>{E(e.GrupoDe(p.Id)?.Nombre)}</td></tr>");
        h.Append("</table>");
        for (var i = 0; i < s.Grupos.Count; i++)
        {
            var g = s.Grupos[i];
            h.Append($"<h2>{i + 1}. {E(g.Nombre)}</h2><p><b>Criterio de agrupación:</b> {E(g.Criterio)}<br><b>Revisión:</b> confirmada · {g.Pantallas.Count} pantallas · {g.Pantallas.Count(e.EsDiscordante)} discordantes.</p><div class=\"shots\">");
            foreach (var id in g.Pantallas)
            {
                var p = e.Pantalla(id);
                var m = e.Marca(id);
                var disc = m?.Discordante == true;
                h.Append($"<section class=\"shot\"><h3>{E(p.Id)} · {E(p.Nombre)}</h3><p>{E(p.Modulo)} / {E(p.Submodulo)}</p><img src=\"{E(imagenes[p.Id])}\" alt=\"{E(p.Nombre)}\">")
                 .Append($"<p class=\"{(disc ? "red" : "green")}\"><b>{(disc ? "Discordante · Contabilizada en A" : "Consistente")}</b></p>");
                if (disc) h.Append($"<p><b>Aspectos:</b> {E(string.Join(", ", m!.Aspectos))}<br><b>Observación:</b> {E(m.Observacion)}</p>");
                h.Append("</section>");
            }
            h.Append("</div>");
        }
        h.Append("<p style=\"margin-top:32px\">Procedimiento: agrupación por elementos similares, comparación visual y confirmación de cada grupo. Las diferencias necesarias para la tarea no se consideran por sí solas inconsistencias.</p></html>");
        return new ArchivoDescargable(NombreFicha, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(h.ToString()));
    }
}
