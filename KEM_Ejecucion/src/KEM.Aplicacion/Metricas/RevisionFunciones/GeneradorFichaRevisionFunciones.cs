using System.Globalization;
using System.Net;
using System.Text;
using KEM.Aplicacion.Contratos;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.RevisionFunciones;

namespace KEM.Aplicacion.Metricas.RevisionFunciones;

/// <summary>
/// Ficha HTML autónoma, migrada de downloadReport() de L_M1/AR_M1: misma estructura, estilos y textos. Se añade un
/// bloque de trazabilidad (producto, ejecución, versión, origen del inventario) que no altera el resultado.
/// Todo el texto proveniente del evaluador o de documentos se codifica como HTML (dato no confiable).
/// </summary>
public static class GeneradorFichaRevisionFunciones
{
    // Estilos copiados literalmente del prototipo (downloadReport).
    private const string Estilos =
        "body{font:15px/1.5 system-ui,sans-serif;color:#182238;margin:32px auto;padding:0 18px;max-width:980px}h1{font-size:1.6rem;margin:0 0 10px}p{margin:6px 0}table{margin-top:20px;width:100%;border-collapse:collapse;table-layout:fixed}th,td{padding:9px;border:1px solid #dde1ef;text-align:left;vertical-align:top;overflow-wrap:anywhere}thead{background:#f1efff}td:last-child{white-space:pre-wrap}@media print{body{margin:0;padding:0}tr{break-inside:avoid}thead{display:table-header-group}}" +
        ".traza{margin-top:24px;color:#526078;font-size:.85rem}";

    public static FichaDescargable Generar(EstrategiaRevisionFunciones estrategia, EvaluacionRevisionFunciones e,
        Ejecucion ejecucion, DateTimeOffset ahora)
    {
        var t = estrategia.Ficha;
        var items = e.Implementadas;
        var r = e.Resultado();
        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"es\"><head><meta charset=\"utf-8\"><title>").Append(H(t.TituloDocumento))
          .Append("</title><style>").Append(Estilos).Append("</style></head><body>");
        P(sb, t.Encabezado);
        sb.Append("<h1>").Append(H(t.Titulo)).Append("</h1>");
        if (t.NotaFuente is not null) P(sb, t.NotaFuente);
        if (e.ModalidadVigente == ModalidadDocumentacion.EnlaceWeb && e.Enlace is { } enlace)
            P(sb, $"{t.EtiquetaDocumento} · {enlace.Nombre} · {enlace.Url}"); // texto, no enlace activo (dato no confiable)
        else if (e.Documento is not null) P(sb, $"{t.EtiquetaDocumento} · {e.Documento.Nombre}");
        P(sb, items.Count > 0
            ? string.Format(CultureInfo.InvariantCulture, t.ResumenConFunciones, r.A, r.B, FormatoResultado.Porcentaje(r.X))
            : t.SinFunciones);

        if (items.Count > 0)
        {
            sb.Append("<table><thead><tr>");
            foreach (var c in new[] { t.ColumnaFuncion, t.ColumnaRevision, "Observaciones" })
                sb.Append("<th scope=\"col\">").Append(H(c)).Append("</th>");
            sb.Append("</tr></thead><tbody>");
            foreach (var f in items)
            {
                var etiqueta = f.Revision switch
                {
                    RevisionFuncion.Documentada => t.EtiquetaDocumentada,
                    RevisionFuncion.NoNecesaria => EtiquetaNoNecesaria + " (excluida de B)",
                    _ => t.EtiquetaNoDocumentada
                };
                sb.Append("<tr><th scope=\"row\">").Append(H(f.Nombre)).Append("</th><td>").Append(H(etiqueta)).Append("</td><td>")
                  .Append(H(string.IsNullOrWhiteSpace(f.Observacion) ? "—" : f.Observacion.Trim())).Append("</td></tr>");
            }
            sb.Append("</tbody></table>");
        }

        sb.Append("<div class=\"traza\">");
        P(sb, $"{IdentidadKem.Nombre} — {IdentidadKem.NombreCompleto} · {IdentidadKem.Modulo} · Medidas {IdentidadKem.NormaMedidas}");
        P(sb, $"Producto: {ejecucion.Contexto.ProductoSoftware} · Ejecución {ejecucion.Id} · Métrica {estrategia.MetricaId} v{estrategia.Version}");
        if (e.NoNecesarias > 0) P(sb, $"Funciones que no necesitan documentación (excluidas de B): {e.NoNecesarias}");
        P(sb, $"A = {r.A} · B = {r.B} · X = A/B = {(r.X is { } x ? x.ToString("0.####", CultureInfo.InvariantCulture) : "no aplica")}");
        if (e.EtiquetaDemostracion is not null) P(sb, $"Inventario inicial: {e.EtiquetaDemostracion}");
        P(sb, $"Generada: {ahora.UtcDateTime:yyyy-MM-dd HH:mm} UTC");
        sb.Append("</div></body></html>");
        return new FichaDescargable(t.NombreArchivo, sb.ToString());
    }

    /// <summary>Tercera respuesta de ULe-1-G (texto de la autora).</summary>
    public const string EtiquetaNoNecesaria = "No se encuentra documentada y no necesita estarlo";

    private static void P(StringBuilder sb, string texto) => sb.Append("<p>").Append(H(texto)).Append("</p>");

    private static string H(string texto) => WebUtility.HtmlEncode(texto);
}
