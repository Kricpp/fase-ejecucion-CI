using KEM.Dominio.Integracion;

namespace KEM.Aplicacion.Puertos;

// Incremento 9 · Puertos de la integración con la fase previa y con los módulos integrados.

/// <summary>Persistencia de los vínculos (sistema de origen + ID externo) → ejecución KEM.</summary>
public interface IRepositorioVinculosIntegracion
{
    Task<VinculoIntegracion?> ObtenerAsync(string sistemaOrigen, string evaluacionExternaId, CancellationToken ct);
    Task<VinculoIntegracion?> ObtenerPorEjecucionAsync(Guid ejecucionId, CancellationToken ct);
    /// <summary>Vínculos más recientes (por última actualización), para la portada de KEM.Web en modo conectado.</summary>
    Task<IReadOnlyList<VinculoIntegracion>> ListarRecientesAsync(int limite, CancellationToken ct);
    /// <summary>Inserta el vínculo. Devuelve false si otro pedido ya registró el mismo (sistema, ID externo).</summary>
    Task<bool> AgregarAsync(VinculoIntegracion vinculo, CancellationToken ct);
    Task ActualizarAsync(VinculoIntegracion vinculo, CancellationToken ct);
}

/// <summary>Resultado leído del módulo Accesibilidad. Null en el puerto = aún no hay resultado (respuestas pendientes).</summary>
/// <param name="X21">UAc-1-G: promedio de los perfiles evaluados.</param>
public sealed record ResultadoModuloAccesibilidad(
    double? X21,
    int IdiomasImplementados,
    int IdiomasRequeridos,
    double? X22,
    string? DetalleX21);

/// <summary>Medida del módulo Protección contra errores (A, B, X de ISO/IEC 25023 §8.5.4).</summary>
public sealed record MedidaModuloProteccion(string Codigo, int A, int B, double? Valor);

/// <summary>Resultado del módulo Protección contra errores. Null en el puerto = evaluación aún no completada.</summary>
public sealed record ResultadoModuloProteccion(IReadOnlyList<MedidaModuloProteccion> Medidas, string? NivelProteccion);

/// <summary>Módulo Accesibilidad (aplicación propia en modulos/Accesibilidad, consumida por su API).</summary>
public interface IModuloAccesibilidad
{
    bool Configurado { get; }
    Task<string> CrearEvaluacionAsync(string sistema, string nivelObjetivo, IReadOnlyList<string> perfiles, CancellationToken ct);
    Task<ResultadoModuloAccesibilidad?> ObtenerResultadoAsync(string evaluacionId, CancellationToken ct);
    string? UrlEvaluacion(string evaluacionId);
}

/// <summary>Módulo Protección contra errores (aplicación propia en modulos/ProteccionErrores).</summary>
public interface IModuloProteccionErrores
{
    bool Configurado { get; }
    Task<string> CrearEvaluacionAsync(string nombre, string? evaluador, CancellationToken ct);
    Task<ResultadoModuloProteccion?> ObtenerResultadoAsync(string evaluacionId, CancellationToken ct);
    string? UrlEvaluacion(string evaluacionId);
}

/// <summary>Fallo de comunicación con un módulo integrado (caído, tiempo agotado o respuesta inesperada).</summary>
public sealed class ModuloNoDisponible(string modulo, string mensaje, Exception? causa = null)
    : Exception($"{modulo}: {mensaje}", causa)
{
    public string Modulo { get; } = modulo;
}

/// <summary>Opciones de la integración (sección «Kem:Integracion» de la API).</summary>
public sealed class OpcionesIntegracion
{
    /// <summary>URL pública de KEM.Web, base de la URL de redirección (p. ej. http://localhost:5190).</summary>
    public string UrlWeb { get; set; } = "http://localhost:5190";
    /// <summary>Nombre con el que KEM.Web presenta a la fase previa («Volver a Framework»).</summary>
    public string NombreFasePrevia { get; set; } = "Framework";
    /// <summary>
    /// Creación manual de ejecuciones y selección en KEM. Por defecto se desactiva cuando la integración está configurada
    /// (hay clave): el proyecto y las medidas llegan de la fase previa. «Kem:CreacionManual» la fuerza en uno u otro sentido.
    /// </summary>
    public bool CreacionManual { get; set; } = true;
    /// <summary>Retorno a la fase previa cuando el pedido no envía «urlRetorno» (opcional).</summary>
    public string? UrlRetornoPredeterminada { get; set; }
    /// <summary>Valores por defecto para crear la evaluación de Accesibilidad si la fase previa no los envía.</summary>
    public string NivelObjetivoAccesibilidad { get; set; } = "Medio";
    public List<string> PerfilesAccesibilidad { get; set; } = ["Visual", "Fisica", "AuditivaHabla", "Cognitiva"];
}
