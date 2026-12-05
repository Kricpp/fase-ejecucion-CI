using System.Diagnostics;
using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Puertos;
using Microsoft.Extensions.Logging;

namespace Accesibilidad.Aplicacion.Funciones;

/// <summary>
/// Orquesta la vía automática del paso 2: valida el archivo, lo lee con el lector que corresponda y pide la
/// propuesta al extractor. No persiste nada: ni el archivo (se procesa en memoria) ni las funciones.
/// </summary>
public sealed class ServicioExtraccionFunciones
{
    /// <summary>Tamaño máximo del SRS o manual: 10 MB.</summary>
    public const long TamanoMaximoBytes = 10L * 1024 * 1024;

    public const string TipoMimeGenerico = "application/octet-stream";

    private readonly IRepositorioEvaluaciones _repositorio;
    private readonly IReadOnlyList<ILectorDocumento> _lectores;
    private readonly IExtractorFuncionesDesdeDocumento _extractor;
    private readonly ILogger<ServicioExtraccionFunciones> _log;

    public ServicioExtraccionFunciones(
        IRepositorioEvaluaciones repositorio,
        IEnumerable<ILectorDocumento> lectores,
        IExtractorFuncionesDesdeDocumento extractor,
        ILogger<ServicioExtraccionFunciones> log)
    {
        _repositorio = repositorio;
        _lectores = lectores.ToList();
        _extractor = extractor;
        _log = log;
    }

    public IEnumerable<string> ExtensionesAdmitidas => _lectores.Select(l => l.Extension);

    public async Task<Resultado<ResultadoExtraccionFunciones>> ExtraerAsync(
        Guid evaluacionId,
        Stream? contenido,
        string? nombreArchivo,
        long longitud,
        string? tipoMime,
        CancellationToken ct)
    {
        if (await _repositorio.ObtenerAsync(evaluacionId, ct) is null)
            return Resultado<ResultadoExtraccionFunciones>.NoEncontrado($"La evaluación {evaluacionId} no existe.");

        // ---- 1. Validación del archivo (400) ----
        var admitidas = string.Join(" o ", ExtensionesAdmitidas);
        if (contenido is null || string.IsNullOrWhiteSpace(nombreArchivo) || longitud <= 0)
            return Invalido($"Adjunte un archivo {admitidas} no vacío en el campo «archivo».");

        var extension = Path.GetExtension(nombreArchivo).ToLowerInvariant();
        var lector = _lectores.FirstOrDefault(l => l.Extension == extension);
        if (lector is null)
            return Invalido($"Extensión «{extension}» no admitida. Use {admitidas}.");

        if (longitud > TamanoMaximoBytes)
            return Invalido($"El archivo pesa {longitud / 1024.0 / 1024.0:0.0} MB; el máximo es {TamanoMaximoBytes / 1024 / 1024} MB.");

        var mime = tipoMime?.Split(';')[0].Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(mime) && mime != TipoMimeGenerico && !lector.TiposMime.Contains(mime))
            return Invalido($"El tipo MIME «{mime}» no corresponde a un archivo {extension}.");

        // En memoria (≤ 10 MB): nunca se escribe a disco ni se guarda con la evaluación.
        using var memoria = new MemoryStream();
        var leidos = await CopiarConLimiteAsync(contenido, memoria, TamanoMaximoBytes, ct);
        if (leidos > TamanoMaximoBytes)
            return Invalido($"El archivo supera el máximo de {TamanoMaximoBytes / 1024 / 1024} MB.");
        if (leidos == 0)
            return Invalido("El archivo está vacío.");

        if (!EmpiezaCon(memoria, lector.Firma))
            return Invalido($"El contenido no corresponde a un archivo {extension} (la firma del archivo no coincide).");

        // ---- 2. Lectura del texto ----
        string texto;
        try
        {
            memoria.Position = 0;
            texto = await lector.LeerTextoAsync(memoria, ct);
        }
        catch (DocumentoIlegibleException ex)
        {
            return Invalido(ex.Message);
        }
        if (string.IsNullOrWhiteSpace(texto))
            return Invalido("El documento no contiene texto legible (¿es un PDF escaneado sin capa de texto?).");

        // ---- 3. Extracción (puerto) ----
        var reloj = Stopwatch.StartNew();
        try
        {
            var resultado = await _extractor.ExtraerAsync(evaluacionId, texto, Path.GetFileName(nombreArchivo), ct);
            _log.LogInformation(
                "Extracción de funciones: {Extension}, {Bytes} bytes, {Caracteres} caracteres, {Funciones} funciones propuestas, {Ms} ms",
                extension, leidos, texto.Length, resultado.Importacion.Funciones?.Count ?? 0, reloj.ElapsedMilliseconds);
            return Resultado<ResultadoExtraccionFunciones>.Ok(resultado);
        }
        catch (ExtraccionNoDisponibleException ex)
        {
            return Resultado<ResultadoExtraccionFunciones>.Fallo(TipoError.NoImplementado,
                "La extracción automática de funciones no está activada.", ex.Message);
        }
        catch (RespuestaLlmInvalidaException ex)
        {
            return Resultado<ResultadoExtraccionFunciones>.Fallo(TipoError.ProveedorInvalido,
                "El extractor LLM devolvió una respuesta inválida.", ex.Message);
        }
        catch (ProveedorLlmNoDisponibleException ex)
        {
            return Resultado<ResultadoExtraccionFunciones>.Fallo(TipoError.ProveedorNoDisponible,
                "El extractor LLM no está disponible en este momento.", ex.Message);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Catch general: no se propaga el mensaje (podría contener fragmentos del documento).
            _log.LogError("Fallo inesperado del extractor de funciones: {Tipo} tras {Ms} ms", ex.GetType().Name, reloj.ElapsedMilliseconds);
            return Resultado<ResultadoExtraccionFunciones>.Fallo(TipoError.ProveedorInvalido,
                "El extractor LLM falló de forma inesperada.", "Intente de nuevo o cargue las funciones manualmente.");
        }
    }

    private static Resultado<ResultadoExtraccionFunciones> Invalido(string mensaje) =>
        Resultado<ResultadoExtraccionFunciones>.Invalido("El archivo no es válido.",
            new Dictionary<string, string[]> { ["archivo"] = new[] { mensaje } });

    /// <summary>Copia hasta limite + 1 bytes (para detectar archivos que mienten sobre su tamaño).</summary>
    private static async Task<long> CopiarConLimiteAsync(Stream origen, Stream destino, long limite, CancellationToken ct)
    {
        var bufer = new byte[81920];
        long total = 0;
        int n;
        while ((n = await origen.ReadAsync(bufer, ct)) > 0)
        {
            total += n;
            if (total > limite) return total;
            await destino.WriteAsync(bufer.AsMemory(0, n), ct);
        }
        return total;
    }

    private static bool EmpiezaCon(MemoryStream datos, IReadOnlyList<byte> firma)
    {
        var bytes = datos.GetBuffer();
        if (datos.Length < firma.Count) return false;
        for (var i = 0; i < firma.Count; i++)
            if (bytes[i] != firma[i]) return false;
        return true;
    }
}
