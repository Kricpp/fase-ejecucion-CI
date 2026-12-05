using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.MonitoreoEstado;

namespace KEM.Aplicacion.Contratos.V1;

// UOp-5-S · Monitoreo del estado de funciones (M5). Ruta: /api/v1/ejecuciones/{id}/metricas/UOp-5-S/procedimiento

/// <summary>Estado de la evaluación UOp-5-S.</summary>
public sealed record EvaluacionMonitoreoEstadoDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    string Evaluador,
    IReadOnlyList<FuncionMonitoreo> Funciones,
    int Paso,
    bool IndicacionesVistas,
    IReadOnlyList<bool> PasosPermitidos,
    int A,
    int B,
    int Respondidas,
    ResultadoMedidaDto? Resultado,
    string? Mensaje,
    /// <summary>Funciones candidatas del archivo auxiliar local (0 si no hay); se cargan con «Cargar funciones propuestas».</summary>
    int PropuestasDisponibles = 0,
    string? SistemaPropuesto = null);

/// <summary>Acciones del evaluador en UOp-5-S (discriminador «tipo»).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(MoIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(MoNavegar), "navegar")]
[JsonDerivedType(typeof(MoDatos), "datos")]
[JsonDerivedType(typeof(MoAgregarFuncion), "agregar-funcion")]
[JsonDerivedType(typeof(MoEditarFuncion), "editar-funcion")]
[JsonDerivedType(typeof(MoEliminarFuncion), "eliminar-funcion")]
[JsonDerivedType(typeof(MoResponder), "responder")]
[JsonDerivedType(typeof(MoObservar), "observar")]
[JsonDerivedType(typeof(MoReiniciarRespuestas), "reiniciar-respuestas")]
[JsonDerivedType(typeof(MoNuevaEvaluacion), "nueva-evaluacion")]
[JsonDerivedType(typeof(MoCargarPropuestas), "cargar-propuestas")]
public abstract record AccionMonitoreoEstado;

public sealed record MoIndicacionesVistas : AccionMonitoreoEstado;
/// <summary>Etapa: 0 Funciones, 1 Verificación, 2 Resultados.</summary>
public sealed record MoNavegar(int Paso) : AccionMonitoreoEstado;
/// <summary>Sistema y evaluador; un campo null se conserva.</summary>
public sealed record MoDatos(string? Sistema, string? Evaluador) : AccionMonitoreoEstado;
public sealed record MoAgregarFuncion(string? Nombre, IReadOnlyList<string>? Estados, string? Motivo) : AccionMonitoreoEstado;
public sealed record MoEditarFuncion(string FuncionId, string? Nombre, IReadOnlyList<string>? Estados, string? Motivo) : AccionMonitoreoEstado;
public sealed record MoEliminarFuncion(string FuncionId) : AccionMonitoreoEstado;
/// <summary>«¿Permite conocer su estado?» Sí (true) / No (false).</summary>
public sealed record MoResponder(string FuncionId, bool Valor) : AccionMonitoreoEstado;
public sealed record MoObservar(string FuncionId, string? Observacion) : AccionMonitoreoEstado;
public sealed record MoReiniciarRespuestas : AccionMonitoreoEstado;
public sealed record MoNuevaEvaluacion : AccionMonitoreoEstado;
/// <summary>Precarga local de funciones candidatas (datos-demostracion/UOp-5-S/monitoreo-propuesto.json); sin SRS ni IA.</summary>
public sealed record MoCargarPropuestas : AccionMonitoreoEstado;
