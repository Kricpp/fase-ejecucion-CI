using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.RevisionPriorizada;

namespace KEM.Aplicacion.Contratos.V1;

// Incremento 7 · UAp-2-S, UAp-3-S, ULe-3-S y UOp-2-G.
// Además de las rutas comunes: GET …/procedimiento/catalogo y GET …/procedimiento/exportar/{json|csv|srs}.

public sealed record EvaluacionRevisionDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    IReadOnlyList<ItemRevision> Items,
    IReadOnlyList<PreguntaRevision> Preguntas,
    int Cargas,
    int CargasRequeridas,
    bool Priorizada,
    IReadOnlyList<string> Seleccion,
    bool Confirmada,
    int Paso,
    string? ItemActual,
    IReadOnlyDictionary<string, RespuestaItem> Respuestas,
    bool IndicacionesVistas,
    IReadOnlyList<bool> PasosPermitidos,
    IReadOnlyList<string> Contestados,
    IReadOnlyList<string> Cumplen,
    int A,
    int B,
    int Excluidos,
    ResultadoMedidaDto? Resultado,
    string? Mensaje,
    string? Acceso = null);

/// <summary>Página del catálogo de consulta (mensajes o tareas) con los totales por categoría.</summary>
public sealed record CatalogoRevisionDto(
    IReadOnlyList<ItemRevision> Elementos,
    int Total,
    int Pagina,
    int Paginas,
    IReadOnlyDictionary<string, int> Categorias);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(RvIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(RvCargar), "cargar")]
[JsonDerivedType(typeof(RvPriorizar), "priorizar")]
[JsonDerivedType(typeof(RvSeleccionar), "seleccionar")]
[JsonDerivedType(typeof(RvSeleccionarTodos), "seleccionar-todos")]
[JsonDerivedType(typeof(RvLimpiarSeleccion), "limpiar-seleccion")]
[JsonDerivedType(typeof(RvConfirmar), "confirmar")]
[JsonDerivedType(typeof(RvComenzar), "comenzar")]
[JsonDerivedType(typeof(RvNavegar), "navegar")]
[JsonDerivedType(typeof(RvResponder), "responder")]
[JsonDerivedType(typeof(RvAnotar), "anotar")]
[JsonDerivedType(typeof(RvDejarPendiente), "dejar-pendiente")]
[JsonDerivedType(typeof(RvAdjuntarEvidencia), "adjuntar-evidencia")]
[JsonDerivedType(typeof(RvQuitarEvidencia), "quitar-evidencia")]
[JsonDerivedType(typeof(RvReiniciar), "reiniciar")]
[JsonDerivedType(typeof(RvCargarAlcance), "cargar-alcance")]
[JsonDerivedType(typeof(RvGuardarAcceso), "guardar-acceso")]
[JsonDerivedType(typeof(RvAgregar), "agregar")]
public abstract record AccionRevision;

public sealed record RvIndicacionesVistas : AccionRevision;
public sealed record RvCargar : AccionRevision;
public sealed record RvPriorizar : AccionRevision;
public sealed record RvSeleccionar(string ItemId, bool Incluir) : AccionRevision;
public sealed record RvSeleccionarTodos : AccionRevision;
public sealed record RvLimpiarSeleccion : AccionRevision;
public sealed record RvConfirmar(bool Confirmada) : AccionRevision;
public sealed record RvComenzar : AccionRevision;
public sealed record RvNavegar(int Paso, string? ItemId) : AccionRevision;
public sealed record RvResponder(string ItemId, string PreguntaId, string Valor) : AccionRevision;
/// <summary>Un campo nulo no se modifica.</summary>
public sealed record RvAnotar(string ItemId, string? Justificacion, string? Observacion) : AccionRevision;
public sealed record RvDejarPendiente(string ItemId) : AccionRevision;
/// <summary>Con imagen (multipart).</summary>
public sealed record RvAdjuntarEvidencia(string ItemId, string? Nombre) : AccionRevision;
public sealed record RvQuitarEvidencia(string ItemId) : AccionRevision;
/// <summary>«Nueva evaluación».</summary>
public sealed record RvReiniciar : AccionRevision;
public sealed record RvCargarAlcance : AccionRevision;
/// <summary>UOp-3-S «Guardar acceso»: dirección del ambiente de Flota Vehicular.</summary>
public sealed record RvGuardarAcceso(string Direccion) : AccionRevision;
/// <summary>UOp-3-S «+ Añadir función» (campos del formulario del prototipo).</summary>
public sealed record RvAgregar(string Titulo, string Modulo, string Descripcion, string? Parametro, string? Enlace) : AccionRevision;
