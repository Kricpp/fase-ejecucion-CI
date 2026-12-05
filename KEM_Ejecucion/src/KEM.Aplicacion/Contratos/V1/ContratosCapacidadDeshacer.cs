using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.CapacidadDeshacer;

namespace KEM.Aplicacion.Contratos.V1;

// UOp-6-S · Undo capability (M6). Ruta: /api/v1/ejecuciones/{id}/metricas/UOp-6-S/procedimiento

/// <summary>Estado de la evaluación UOp-6-S (unidad: tarea priorizada).</summary>
public sealed record EvaluacionCapacidadDeshacerDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    string Fuente,
    string Evaluador,
    string Fecha,
    IReadOnlyList<ModuloDeshacer> Modulos,
    IReadOnlyList<TareaDeshacer> Tareas,
    IReadOnlyList<string> TareasCompletas,
    int Paso,
    bool IndicacionesVistas,
    int Total,
    int Respondidas,
    int Pendientes,
    int A,
    int B,
    int SinProteccion,
    int FueraDeB,
    int TareasAlcanceConfigurado,
    string? SistemaAlcanceConfigurado,
    ResultadoMedidaDto? Resultado,
    string? Mensaje,
    /// <summary>Manual del sistema (UOp-6-S/referencias.json); se abre en una pestaña nueva desde cada tarea.</summary>
    string? ManualUrl = null);

/// <summary>Acciones del evaluador en UOp-6-S (discriminador «tipo»).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(UdIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(UdNavegar), "navegar")]
[JsonDerivedType(typeof(UdDatos), "datos")]
[JsonDerivedType(typeof(UdResponder), "responder")]
[JsonDerivedType(typeof(UdObservar), "observar")]
[JsonDerivedType(typeof(UdNuevaEvaluacion), "nueva-evaluacion")]
[JsonDerivedType(typeof(UdCargarAlcance), "cargar-alcance")]
public abstract record AccionCapacidadDeshacer;

public sealed record UdIndicacionesVistas : AccionCapacidadDeshacer;
/// <summary>Etapa: 0 Evaluación, 1 Resultados.</summary>
public sealed record UdNavegar(int Paso) : AccionCapacidadDeshacer;
/// <summary>Evaluador y fecha (yyyy-MM-dd); un campo null se conserva.</summary>
public sealed record UdDatos(string? Evaluador, string? Fecha) : AccionCapacidadDeshacer;
/// <summary>Respuesta Sí/No a «Deshacer», «Confirmar» o «Necesita».</summary>
public sealed record UdResponder(string TareaId, PreguntaDeshacer Pregunta, bool Valor) : AccionCapacidadDeshacer;
public sealed record UdObservar(string TareaId, string? Observacion) : AccionCapacidadDeshacer;
/// <summary>Borra respuestas, observaciones y datos del evaluador; conserva las tareas.</summary>
public sealed record UdNuevaEvaluacion : AccionCapacidadDeshacer;
/// <summary>«Cargar inventario previo»: reemplaza las tareas por el inventario configurado en datos-demostracion/UOp-6-S.</summary>
public sealed record UdCargarAlcance : AccionCapacidadDeshacer;
