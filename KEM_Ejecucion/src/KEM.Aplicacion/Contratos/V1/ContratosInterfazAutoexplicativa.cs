using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.InterfazAutoexplicativa;

namespace KEM.Aplicacion.Contratos.V1;

// ULe-4-S · Interfaz autoexplicativa (L_M4). Ruta: /api/v1/ejecuciones/{id}/metricas/ULe-4-S/procedimiento

/// <summary>Estado de la evaluación ULe-4-S (records inmutables del dominio).</summary>
public sealed record EvaluacionInterfazAutoexplicativaDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    string Fuente,
    IReadOnlyList<ModuloTareas> Modulos,
    IReadOnlyList<TareaPasos> Tareas,
    IReadOnlyList<string> Seleccionadas,
    string Participante,
    string Evaluador,
    string Fecha,
    bool PrimeraExperiencia,
    IReadOnlyList<RegistroTareaPasos> Registros,
    int Paso,
    int Indice,
    bool IndicacionesVistas,
    IReadOnlyList<bool> PasosPermitidos,
    int SinAyuda,
    int ConAyuda,
    int NoCompletados,
    int Pendientes,
    int PasosTotales,
    ResultadoMedidaDto? Resultado,
    /// <summary>Paso cuya ayuda se acaba de revelar (cuadro «Ayuda · Paso i» del participante).</summary>
    int? AyudaRevelada,
    string? Mensaje,
    /// <summary>Enlace al sistema evaluado (pestaña nueva).</summary>
    string? SistemaUrl = null,
    /// <summary>Enlace al soporte general del sistema (pestaña nueva).</summary>
    string? SoporteUrl = null);

/// <summary>Acciones del evaluador en ULe-4-S (discriminador «tipo»).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(IaIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(IaNavegar), "navegar")]
[JsonDerivedType(typeof(IaDatos), "datos")]
[JsonDerivedType(typeof(IaPrimeraExperiencia), "primera-experiencia")]
[JsonDerivedType(typeof(IaSeleccionar), "seleccionar")]
[JsonDerivedType(typeof(IaResponder), "responder")]
[JsonDerivedType(typeof(IaMostrarAyuda), "mostrar-ayuda")]
[JsonDerivedType(typeof(IaSolicitarAyuda), "solicitar-ayuda")]
[JsonDerivedType(typeof(IaObservar), "observar")]
[JsonDerivedType(typeof(IaNuevaEvaluacion), "nueva-evaluacion")]
[JsonDerivedType(typeof(IaCargarAlcance), "cargar-alcance")]
public abstract record AccionInterfazAutoexplicativa;

public sealed record IaIndicacionesVistas : AccionInterfazAutoexplicativa;
/// <summary>Etapa (0 Preparación, 1 Evaluación, 2 Resultados) e índice de la tarea seleccionada.</summary>
public sealed record IaNavegar(int Paso, int? Indice) : AccionInterfazAutoexplicativa;
/// <summary>Datos de la evaluación; un campo null se conserva sin cambios.</summary>
public sealed record IaDatos(string? Participante, string? Evaluador, string? Fecha) : AccionInterfazAutoexplicativa;
public sealed record IaPrimeraExperiencia(bool Valor) : AccionInterfazAutoexplicativa;
public sealed record IaSeleccionar(string TareaId, bool Seleccionada) : AccionInterfazAutoexplicativa;
/// <summary>Resultado del paso; null = «Pendiente de observar».</summary>
public sealed record IaResponder(string TareaId, int Paso, ResultadoPaso? Resultado) : AccionInterfazAutoexplicativa;
public sealed record IaMostrarAyuda(string TareaId, int Paso) : AccionInterfazAutoexplicativa;
/// <summary>«Necesito ayuda» de la vista del participante.</summary>
public sealed record IaSolicitarAyuda(string TareaId) : AccionInterfazAutoexplicativa;
public sealed record IaObservar(string TareaId, string? Observacion) : AccionInterfazAutoexplicativa;
public sealed record IaNuevaEvaluacion : AccionInterfazAutoexplicativa;
/// <summary>Carga (reinicio controlado) el alcance configurado en datos-demostracion/ULe-4-S.</summary>
public sealed record IaCargarAlcance : AccionInterfazAutoexplicativa;
