using System.IO.Compression;
using System.Text;
using System.Xml;
using KEM.Aplicacion.Puertos;
using UglyToad.PdfPig;

namespace KEM.Infraestructura.Documentos;

/// <summary>
/// Lector de texto de PDF (PdfPig), DOCX (OpenXML leído directamente del ZIP, sin dependencias adicionales),
/// TXT y Markdown. El contenido se trata como dato no confiable: se valida la firma del formato, se prohíben DTD y se
/// limita el tamaño descomprimido de DOCX. La visualización fiel del documento se hace en el navegador (visor de la Web).
/// </summary>
public sealed class LectorDocumentos : ILectorDocumentos
{
    private const long MaximoXmlDescomprimido = 64L * 1024 * 1024;
    private const int MaximoCaracteresSeccion = 2500; // textSections() de los prototipos
    private const string EspacioWord = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public DocumentoLeido Leer(string extension, byte[] contenido)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        try
        {
            return extension.ToLowerInvariant() switch
            {
                ".pdf" => LeerPdf(contenido),
                ".docx" => LeerDocx(contenido),
                ".txt" or ".md" => new DocumentoLeido(Secciones(DecodificarTexto(contenido))),
                _ => throw new DocumentoIlegible("Formato no admitido.")
            };
        }
        catch (DocumentoIlegible) { throw; }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw new DocumentoIlegible("El archivo no corresponde al formato indicado o está dañado.");
        }
    }

    private static DocumentoLeido LeerPdf(byte[] contenido)
    {
        if (contenido.Length < 5 || Encoding.ASCII.GetString(contenido, 0, 5) != "%PDF-")
            throw new DocumentoIlegible("El archivo no es un PDF.");
        using var pdf = PdfDocument.Open(contenido);
        return new DocumentoLeido(pdf.GetPages().Select(p => p.Text ?? "").ToList());
    }

    private static DocumentoLeido LeerDocx(byte[] contenido)
    {
        using var zip = new ZipArchive(new MemoryStream(contenido), ZipArchiveMode.Read);
        var entrada = zip.GetEntry("word/document.xml") ?? throw new DocumentoIlegible("El archivo no es un documento Word.");
        if (entrada.Length > MaximoXmlDescomprimido) throw new DocumentoIlegible("El documento es demasiado grande.");

        var paginas = new List<string>();
        var actual = new StringBuilder();
        using var flujo = entrada.Open();
        using var xml = XmlReader.Create(flujo, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var enTexto = false;
        while (xml.Read())
        {
            if (enTexto && xml.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA)
            {
                actual.Append(xml.Value);
                continue;
            }
            if (xml.NamespaceURI != EspacioWord) continue;
            if (xml.NodeType == XmlNodeType.EndElement && xml.LocalName == "t") { enTexto = false; continue; }
            if (xml.NodeType == XmlNodeType.Element)
            {
                switch (xml.LocalName)
                {
                    case "t": enTexto = !xml.IsEmptyElement; break;
                    case "tab": actual.Append('\t'); break;
                    case "cr": actual.Append('\n'); break;
                    case "br":
                        if (xml.GetAttribute("type", EspacioWord) == "page") { paginas.Add(actual.ToString()); actual.Clear(); }
                        else actual.Append('\n');
                        break;
                }
            }
            else if (xml.NodeType == XmlNodeType.EndElement && xml.LocalName is "p" or "tc") actual.Append('\n');
        }
        paginas.Add(actual.ToString());
        return new DocumentoLeido(paginas);
    }

    private static string DecodificarTexto(byte[] contenido)
    {
        // Como file.text() del navegador: UTF-8 (con o sin BOM), caracteres inválidos reemplazados.
        var inicio = contenido.Length >= 3 && contenido[0] == 0xEF && contenido[1] == 0xBB && contenido[2] == 0xBF ? 3 : 0;
        return new UTF8Encoding(false, false).GetString(contenido, inicio, contenido.Length - inicio);
    }

    /// <summary>Divide en secciones de ~2500 caracteres por líneas (textSections() de los prototipos).</summary>
    public static IReadOnlyList<string> Secciones(string texto)
    {
        var secciones = new List<string> { "" };
        foreach (var linea in texto.Replace("\r\n", "\n").Split('\f', '\n'))
        {
            var i = secciones.Count - 1;
            if (secciones[i].Length > MaximoCaracteresSeccion) secciones.Add(linea);
            else secciones[i] += (secciones[i].Length > 0 ? "\n" : "") + linea;
        }
        return secciones;
    }
}
