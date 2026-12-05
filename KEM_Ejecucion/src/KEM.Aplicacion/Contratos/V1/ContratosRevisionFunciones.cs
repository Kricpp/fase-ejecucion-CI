using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.RevisionFunciones;

namespace KEM.Aplicacion.Contratos.V1;

// Contratos del procedimiento compartido de revisión de funciones (ULe-1-G · L_M1 y UAp-1-G · AR_M1).
// Ruta base: /api/v1/ejecuciones/{id}/metricas/{metricaId}/revision-funciones

/// <summary>Cómo se obtiene el inventario de demostración en cada métrica.</summary>
public enum ModoInventarioDemostracion
{
    /// <summary>ULe-1-G: el evaluador adjunta un SRS y el sistema simula la extracción del inventario.</summary>
    ExtraccionSimuladaDesdeSrs,
    /// <summary>UAp-1-G: precarga del inventario configurado (funciones existentes, no limitadas al SRS evaluado).
    /// ULe-1-G también admite «Obtener funciones» del inventario preconfigurado, sin SRS ni IA.</summary>
    Precarga
}

public sealed record FuncionInventarioDto(
    Guid Id,
    string Nombre,
    string Referencia,
    OrigenFuncion Origen,
    bool? Implementada,
    RevisionFuncion Revision,
    string Observacion);

public sealed record DocumentoEvaluacionDto(Guid Id, string Nombre, string Extension, long Tamano, DateTimeOffset CargadoEn);

/// <summary>Resultado X = A/B. <c>X</c> es null y <c>Aplica</c> false cuando B = 0.</summary>
public sealed record ResultadoProporcionDto(int A, int B, decimal? X, bool Aplica, string Porcentaje);

/// <summary>Disponibilidad de un inventario de demostración configurado (sin exponer su contenido).</summary>
public sealed record InventarioDemostracionDto(ModoInventarioDemostracion Modo, bool Disponible, string? Etiqueta, bool Sintetico, int Funciones);

public sealed record SrsReferenciaDto(string Nombre, string Etiqueta);

public sealed record EvaluacionRevisionFuncionesDto(
    Guid EjecucionId,
    string MetricaId,
    string VersionMetrica,
    ReglasRevisionFunciones Reglas,
    IReadOnlyList<FuncionInventarioDto> Funciones,
    DocumentoEvaluacionDto? Documento,
    bool DocumentoConfirmado,
    DocumentoEvaluacionDto? SrsExtraccion,
    string? EtiquetaDemostracion,
    int Paso,
    int IndiceRevision,
    bool IndicacionesVistas,
    // Etapas habilitadas 0..3 (Preparar, Verificar, Revisar, Resultado), como allowed() de los prototipos.
    IReadOnlyList<bool> PasosPermitidos,
    int Verificadas,
    int Implementadas,
    int Revisadas,
    // Solo cuando el procedimiento está completo (todas verificadas y revisadas).
    ResultadoProporcionDto? Resultado,
    EstadoMetricaEjecucion Estado,
    InventarioDemostracionDto InventarioDemostracion,
    // Documentación de usuario (ULe-1-G): modalidad vigente, enlace en uso y enlace configurado para la demostración.
    ModalidadDocumentacion Modalidad = ModalidadDocumentacion.ArchivoAdjunto,
    EnlaceDocumentacionDto? Enlace = null,
    EnlaceDocumentacionDto? EnlaceConfigurado = null,
    // ULe-1-G: funciones implementadas marcadas «no necesita estar documentada» (excluidas de B).
    int NoNecesarias = 0,
    // SRS de referencia configurado (descargable); no es una carga del evaluador.
    SrsReferenciaDto? SrsReferencia = null);

/// <summary>Repositorio web de documentación (se abre en una pestaña nueva; KEM no descarga su contenido).</summary>
public sealed record EnlaceDocumentacionDto(string Nombre, string Url);

/// <summary>ULe-1-G: documentación mediante enlace web (nombre visible y URL http/https).</summary>
public sealed record EnlaceDocumentacionSolicitud(string Nombre, string Url);

/// <summary>ULe-1-G: elige la modalidad. «EnlaceWeb» usa el enlace guardado o, si no hay, el configurado.</summary>
public sealed record ModalidadDocumentacionSolicitud(ModalidadDocumentacion Modalidad);

public sealed record ImportarInventarioSolicitud(string Texto);

public sealed record EditarFuncionSolicitud(string Nombre, string? Referencia);

public sealed record VerificacionFuncionSolicitud(bool Implementada);

/// <param name="Revision">null conserva la respuesta actual (p. ej. al guardar solo la observación).</param>
/// <param name="Observacion">null conserva la observación actual.</param>
public sealed record RevisionFuncionSolicitud(RevisionFuncion? Revision, string? Observacion);

public sealed record NavegacionInternaSolicitud(int Paso, int? IndiceRevision);

public sealed record ConfirmacionDocumentoSolicitud(bool Confirmado);

/// <summary>Ficha descargable (HTML autónomo, como en los prototipos).</summary>
public sealed record FichaDescargable(string NombreArchivo, string Html);
