using System.Text;
using Accesibilidad.Aplicacion.Funciones;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Accesibilidad.Infraestructura.Extraccion;

/// <summary>
/// Texto plano de un .docx con DocumentFormat.OpenXml: párrafos en orden y tablas fila por fila
/// (celdas separadas por " | "). Incluye el contenido de controles de contenido (SdtBlock).
/// </summary>
public sealed class LectorDocumentoDocx : ILectorDocumento
{
    public string Extension => ".docx";

    public IReadOnlyCollection<string> TiposMime { get; } =
        new[] { "application/vnd.openxmlformats-officedocument.wordprocessingml.document" };

    /// <summary>Un .docx es un ZIP: "PK\x03\x04".</summary>
    public IReadOnlyList<byte> Firma { get; } = new byte[] { 0x50, 0x4B, 0x03, 0x04 };

    public Task<string> LeerTextoAsync(Stream contenido, CancellationToken ct)
    {
        try
        {
            using var documento = WordprocessingDocument.Open(contenido, isEditable: false);
            var cuerpo = documento.MainDocumentPart?.Document?.Body
                ?? throw new DocumentoIlegibleException("El .docx no tiene cuerpo de documento.");
            var sb = new StringBuilder();
            Recorrer(cuerpo, sb, ct);
            return Task.FromResult(sb.ToString().Trim());
        }
        catch (DocumentoIlegibleException)
        {
            throw;
        }
        catch (Exception ex) when (ex is OpenXmlPackageException or InvalidDataException or IOException or FileFormatException)
        {
            throw new DocumentoIlegibleException("No se pudo leer el .docx: el archivo está dañado o no es un documento de Word.", ex);
        }
    }

    private static void Recorrer(OpenXmlElement contenedor, StringBuilder sb, CancellationToken ct)
    {
        foreach (var elemento in contenedor.ChildElements)
        {
            ct.ThrowIfCancellationRequested();
            switch (elemento)
            {
                case Paragraph p:
                    var texto = p.InnerText.Trim();
                    if (texto.Length > 0) sb.AppendLine(texto);
                    break;
                case Table tabla:
                    foreach (var fila in tabla.Elements<TableRow>())
                    {
                        var celdas = fila.Elements<TableCell>().Select(c => string.Join(" ", c.Elements<Paragraph>().Select(x => x.InnerText.Trim())).Trim());
                        sb.AppendLine(string.Join(" | ", celdas));
                    }
                    sb.AppendLine();
                    break;
                default:
                    Recorrer(elemento, sb, ct); // SdtBlock, CustomXmlBlock, etc.
                    break;
            }
        }
    }
}
