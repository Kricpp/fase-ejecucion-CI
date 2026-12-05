using Accesibilidad.Aplicacion.Funciones;

namespace Accesibilidad.Infraestructura.Extraccion;

/// <summary>
/// Extractor desactivado (ExtractorLlm:ProveedorNombre distinto de "Groq"), paralelo a AnalizadorAutomaticoNulo.
/// El endpoint responde 501 y la Web invita a cargar las funciones de forma manual.
/// </summary>
public sealed class ExtractorFuncionesNulo : IExtractorFuncionesDesdeDocumento
{
    public Task<ResultadoExtraccionFunciones> ExtraerAsync(Guid evaluacionId, string textoDocumento, string nombreArchivo, CancellationToken ct) =>
        throw new ExtraccionNoDisponibleException(
            "El extractor LLM está desactivado (ExtractorLlm:ProveedorNombre ≠ \"Groq\"). Cargue las funciones manualmente o active el proveedor.");
}
