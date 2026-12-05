using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.Categorizacion;

namespace KEM.Aplicacion.Contratos.V1;

// UOp-7-S · Understandable categorization of information (M7). Ruta: /api/v1/ejecuciones/{id}/metricas/UOp-7-S/procedimiento

/// <summary>Estado de la evaluación UOp-7-S (unidad: estructura de una pantalla priorizada).</summary>
public sealed record EvaluacionCategorizacionDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    IReadOnlyList<PantallaCategorizacion> Pantallas,
    IReadOnlyList<EstructuraCategorizacion> Estructuras,
    int Paso,
    int Indice,
    bool IndicacionesVistas,
    int A,
    int B,
    int Respondidas,
    ResultadoMedidaDto? Resultado,
    string? Mensaje);

/// <summary>Acciones del evaluador en UOp-7-S (discriminador «tipo»).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(CaIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(CaNavegar), "navegar")]
[JsonDerivedType(typeof(CaResponder), "responder")]
[JsonDerivedType(typeof(CaObservar), "observar")]
[JsonDerivedType(typeof(CaGuardarEstructura), "guardar-estructura")]
[JsonDerivedType(typeof(CaEliminarEstructura), "eliminar-estructura")]
[JsonDerivedType(typeof(CaGuardarPantalla), "guardar-pantalla")]
[JsonDerivedType(typeof(CaVaciar), "vaciar")]
[JsonDerivedType(typeof(CaReiniciarRespuestas), "reiniciar-respuestas")]
[JsonDerivedType(typeof(CaCargarAlcance), "cargar-alcance")]
public abstract record AccionCategorizacion;

public sealed record CaIndicacionesVistas : AccionCategorizacion;
/// <summary>Etapa (0 Estructuras, 1 Evaluación, 2 Resultados) e índice de la estructura.</summary>
public sealed record CaNavegar(int Paso, int? Indice) : AccionCategorizacion;
public sealed record CaResponder(string EstructuraId, PreguntaCategorizacion Pregunta, bool Valor) : AccionCategorizacion;
public sealed record CaObservar(string EstructuraId, string? Observacion) : AccionCategorizacion;
/// <summary>Añadir (EstructuraId null, PantallaId obligatoria) o editar una estructura; Ubicacion [x, y, ancho, alto] en % (null = sin cambio).</summary>
public sealed record CaGuardarEstructura(string? EstructuraId, string? PantallaId, string? Nombre, string? TipoEstructura, string? PerteneceA,
    IReadOnlyList<double>? Ubicacion) : AccionCategorizacion;
public sealed record CaEliminarEstructura(string EstructuraId) : AccionCategorizacion;
/// <summary>Añadir (PantallaId null; captura obligatoria) o editar una pantalla (multipart con captura opcional).</summary>
public sealed record CaGuardarPantalla(string? PantallaId, string? Nombre, string? Tarea) : AccionCategorizacion;
public sealed record CaVaciar : AccionCategorizacion;
public sealed record CaReiniciarRespuestas : AccionCategorizacion;
/// <summary>«Cargar alcance»: reemplaza pantallas, estructuras y respuestas por el alcance configurado en datos-demostracion/UOp-7-S.</summary>
public sealed record CaCargarAlcance : AccionCategorizacion;
