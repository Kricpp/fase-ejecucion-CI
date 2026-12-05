using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KEM.Dominio.Calculo;

namespace KEM.Dominio.Metricas.Comun;

/// <summary>Forma de la fórmula de una medida. La mayoría es X = A/B; UOp-8-S (M8) usa X = 1 − A/B.</summary>
public enum TipoFormula
{
    /// <summary>X = A/B.</summary>
    Proporcion,
    /// <summary>X = 1 − A/B (UOp-8-S, verificado en el JS del prototipo M8).</summary>
    ComplementoProporcion
}

/// <summary>
/// Resultado determinista e individual de una medida, en su escala original [0, 1]. Con B = 0 no se calcula X
/// (nunca se convierte en cero). No se normaliza ni pondera (consolidación definitiva: incremento posterior).
/// </summary>
public sealed record ResultadoMedida
{
    public int A { get; }
    public int B { get; }
    public TipoFormula Formula { get; }

    /// <summary>X en [0, 1]; null cuando B = 0.</summary>
    public decimal? X => B == 0 ? null : Formula == TipoFormula.Proporcion ? (decimal)A / B : 1m - (decimal)A / B;

    public bool Aplica => B > 0;

    private ResultadoMedida(int a, int b, TipoFormula formula)
    {
        A = a;
        B = b;
        Formula = formula;
    }

    /// <summary>X = A/B con 0 ≤ A ≤ B.</summary>
    public static ResultadoMedida Proporcion(int a, int b)
    {
        var r = ResultadoProporcion.Calcular(a, b);
        return new ResultadoMedida(r.A, r.B, TipoFormula.Proporcion);
    }

    /// <summary>X = 1 − A/B con 0 ≤ A ≤ B.</summary>
    public static ResultadoMedida Complemento(int a, int b)
    {
        var r = ResultadoProporcion.Calcular(a, b);
        return new ResultadoMedida(r.A, r.B, TipoFormula.ComplementoProporcion);
    }
}

/// <summary>
/// Contrato común de los procedimientos de medición implementados desde el incremento 4. El Dominio decide cuándo la
/// evaluación está completa y calcula el resultado; la aplicación solo sincroniza el estado del panel.
/// </summary>
public interface IEvaluacionMetrica
{
    Guid EjecucionId { get; }
    string MetricaId { get; }
    /// <summary>Todas las unidades evaluadas: el resultado es definitivo.</summary>
    bool Completa { get; }
    /// <summary>Hay respuestas o datos del evaluador (para el estado «En progreso»).</summary>
    bool TieneDatos { get; }
    /// <summary>Resultado solo cuando la evaluación está completa.</summary>
    ResultadoMedida? Resultado();
}

/// <summary>Origen de una imagen: recurso de demostración reemplazable o captura cargada por el evaluador.</summary>
public enum OrigenImagen
{
    /// <summary>Archivo en <c>datos-demostracion/{MetricaId}/imagenes/</c> (no se incrusta en el código).</summary>
    Demostracion,
    /// <summary>Captura cargada por el evaluador (tabla Evidencias).</summary>
    Evidencia
}

/// <summary>Referencia a una imagen (nunca el contenido ni Base64).</summary>
public sealed record ImagenRef
{
    private static readonly Regex NombreArchivo = new(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,119}$", RegexOptions.CultureInvariant);

    public OrigenImagen Origen { get; }
    public string Clave { get; }

    public ImagenRef(OrigenImagen origen, string clave)
    {
        if (origen == OrigenImagen.Evidencia)
        {
            if (!Guid.TryParse(clave, out var id) || id == Guid.Empty) throw new ErrorDominio("La referencia de la captura no es válida.");
            clave = id.ToString("D");
        }
        else if (clave is null || !NombreArchivo.IsMatch(clave) || clave.Contains(".."))
            throw new ErrorDominio("El nombre de la imagen de demostración no es válido.");
        Origen = origen;
        Clave = clave;
    }

    public static ImagenRef DeEvidencia(Guid id) => new(OrigenImagen.Evidencia, id.ToString("D"));
    public static ImagenRef DeDemostracion(string archivo) => new(OrigenImagen.Demostracion, archivo);
}

/// <summary>Validaciones y normalizaciones de texto compartidas (mensajes de los prototipos en cada métrica).</summary>
public static class Texto
{
    /// <summary>Recorta y exige un valor no vacío de longitud máxima.</summary>
    public static string Requerido(string? valor, int maximo, string mensajeVacio)
    {
        var v = Limpiar(valor);
        if (v.Length == 0) throw new ErrorDominio(mensajeVacio);
        if (v.Length > maximo) throw new ErrorDominio($"El texto no puede superar {maximo} caracteres.");
        return v;
    }

    /// <summary>Recorta un valor opcional (vacío si es nulo) y limita su longitud.</summary>
    public static string Opcional(string? valor, int maximo)
    {
        var v = Limpiar(valor);
        if (v.Length > maximo) throw new ErrorDominio($"El texto no puede superar {maximo} caracteres.");
        return v;
    }

    /// <summary>Clave de comparación de duplicados: minúsculas, sin tildes, espacios colapsados.</summary>
    public static string Normalizar(string? valor)
    {
        var d = (valor ?? "").Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var ch in d)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant(), @"\s+", " ").Trim();
    }

    private static string Limpiar(string? valor) =>
        new string((valor ?? "").Where(ch => !char.IsControl(ch) || ch is '\n' or '\r' or '\t').ToArray()).Trim();
}

/// <summary>Rectángulo en porcentajes de la imagen [x, y, ancho, alto] (ubicación de un campo o estructura).</summary>
public sealed record Ubicacion(double X, double Y, double Ancho, double Alto)
{
    /// <summary>Valida como <c>validateBox</c> de los prototipos (0–100, ancho y alto &gt; mínimo, dentro de la imagen).</summary>
    public static Ubicacion Crear(double x, double y, double ancho, double alto, double minimo = 0)
    {
        double[] v = [x, y, ancho, alto];
        if (v.Any(n => double.IsNaN(n) || double.IsInfinity(n) || n < 0 || n > 100) || ancho <= minimo || alto <= minimo
            || x + ancho > 100.01 || y + alto > 100.01)
            throw new ErrorDominio("La ubicación marcada en la captura no es válida.");
        return new Ubicacion(Math.Round(x, 3), Math.Round(y, 3), Math.Round(ancho, 3), Math.Round(alto, 3));
    }

    public static Ubicacion Completa => new(0, 0, 100, 100);
}

/// <summary>Niveles Alta/Media/Baja usados por los prototipos para criticidad y frecuencia.</summary>
public static class Niveles
{
    public static readonly IReadOnlyList<string> Validos = ["Alta", "Media", "Baja"];

    public static string Validar(string? valor, string porDefecto = "Media")
    {
        var v = (valor ?? "").Trim();
        if (v.Length == 0) return porDefecto;
        var hallado = Validos.FirstOrDefault(n => string.Equals(n, v, StringComparison.OrdinalIgnoreCase));
        return hallado ?? throw new ErrorDominio("La criticidad y la frecuencia deben ser Alta, Media o Baja.");
    }
}

/// <summary>
/// Procedencia del alcance copiado a una evaluación (recurso de demostración o carga del evaluador). La huella permite
/// detectar que el recurso cambió sin alterar en silencio una evaluación con avance.
/// </summary>
public sealed record OrigenAlcance(string Etiqueta, string Fuente, string Huella, bool Ilustrativo);
