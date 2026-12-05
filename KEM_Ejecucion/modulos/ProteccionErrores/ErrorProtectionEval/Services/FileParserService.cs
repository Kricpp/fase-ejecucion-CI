using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace ErrorProtectionEval.Services;

/// <summary>Extrae texto plano de archivos PDF, DOCX o TXT.</summary>
public class FileParserService
{
    public const long MaxBytes = 10 * 1024 * 1024; // 10 MB
    public static readonly string[] ExtensionesPermitidas = [".pdf", ".docx", ".txt"];

    public async Task<string> ExtraerTextoAsync(IFormFile archivo)
    {
        if (archivo.Length == 0)
            throw new ArchivoInvalidoException("El archivo está vacío.");
        if (archivo.Length > MaxBytes)
            throw new ArchivoInvalidoException("El archivo supera el límite de 10 MB.");

        var ext = Path.GetExtension(archivo.FileName).ToLowerInvariant();
        if (!ExtensionesPermitidas.Contains(ext))
            throw new ArchivoInvalidoException($"Formato no soportado ({ext}). Use PDF, DOCX o TXT.");

        // PdfPig y OpenXml necesitan un stream con búsqueda (seekable).
        using var ms = new MemoryStream();
        await archivo.CopyToAsync(ms);
        ms.Position = 0;

        try
        {
            var texto = ext switch
            {
                ".pdf" => ExtraerPdf(ms),
                ".docx" => ExtraerDocx(ms),
                _ => await ExtraerTxtAsync(ms)
            };
            return Normalizar(texto);
        }
        catch (ArchivoInvalidoException) { throw; }
        catch (Exception ex)
        {
            throw new ArchivoInvalidoException($"No se pudo leer el archivo {ext.ToUpperInvariant()}: {ex.Message}");
        }
    }

    private static string ExtraerPdf(Stream s)
    {
        var sb = new StringBuilder();
        using var doc = PdfDocument.Open(s);
        foreach (var page in doc.GetPages())
        {
            string texto;
            try { texto = ContentOrderTextExtractor.GetText(page); }
            catch { texto = string.Join(" ", page.GetWords().Select(w => w.Text)); }
            sb.AppendLine(texto);
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static string ExtraerDocx(Stream s)
    {
        var sb = new StringBuilder();
        using var doc = WordprocessingDocument.Open(s, false);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body is null) return "";
        foreach (var p in body.Descendants<Paragraph>())
            sb.AppendLine(p.InnerText);
        return sb.ToString();
    }

    private static async Task<string> ExtraerTxtAsync(Stream s)
    {
        using var reader = new StreamReader(s, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync();
    }

    /// <summary>Colapsa líneas en blanco repetidas y espacios sobrantes para ahorrar tokens.</summary>
    private static string Normalizar(string texto)
    {
        var lineas = texto.Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd());
        var sb = new StringBuilder();
        var blancas = 0;
        foreach (var l in lineas)
        {
            if (string.IsNullOrWhiteSpace(l)) { if (++blancas > 1) continue; }
            else blancas = 0;
            sb.AppendLine(l);
        }
        return sb.ToString().Trim();
    }
}

public class ArchivoInvalidoException(string message) : Exception(message);
