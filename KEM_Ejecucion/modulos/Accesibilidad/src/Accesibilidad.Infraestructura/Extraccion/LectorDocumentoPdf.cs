using System.Text;
using Accesibilidad.Aplicacion.Funciones;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Accesibilidad.Infraestructura.Extraccion;

/// <summary>
/// Texto plano de un .pdf con PdfPig, página por página ("--- Página n ---"). Un PDF escaneado sin capa de
/// texto devuelve vacío (el servicio lo rechaza con un mensaje claro).
/// </summary>
public sealed class LectorDocumentoPdf : ILectorDocumento
{
    public string Extension => ".pdf";

    public IReadOnlyCollection<string> TiposMime { get; } = new[] { "application/pdf", "application/x-pdf" };

    /// <summary>"%PDF-".</summary>
    public IReadOnlyList<byte> Firma { get; } = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D };

    public async Task<string> LeerTextoAsync(Stream contenido, CancellationToken ct)
    {
        byte[] bytes;
        if (contenido is MemoryStream ms) bytes = ms.ToArray();
        else
        {
            using var copia = new MemoryStream();
            await contenido.CopyToAsync(copia, ct);
            bytes = copia.ToArray();
        }

        try
        {
            using var pdf = PdfDocument.Open(bytes);
            var sb = new StringBuilder();
            foreach (var pagina in pdf.GetPages())
            {
                ct.ThrowIfCancellationRequested();
                var texto = ContentOrderTextExtractor.GetText(pagina).Trim();
                sb.AppendLine($"--- Página {pagina.Number} ---");
                if (texto.Length > 0) sb.AppendLine(texto);
            }
            // Solo marcadores de página = sin texto real.
            var resultado = sb.ToString().Trim();
            return resultado.Split('\n').All(l => l.Trim().Length == 0 || l.TrimStart().StartsWith("--- Página")) ? "" : resultado;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DocumentoIlegibleException("No se pudo leer el .pdf: el archivo está dañado, cifrado o no es un PDF.", ex);
        }
    }
}
