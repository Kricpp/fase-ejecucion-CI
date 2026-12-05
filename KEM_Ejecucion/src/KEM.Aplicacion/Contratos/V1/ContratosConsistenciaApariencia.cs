using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.ConsistenciaApariencia;

namespace KEM.Aplicacion.Contratos.V1;

// UOp-8-S · Appearance consistency (M8). Ruta: /api/v1/ejecuciones/{id}/metricas/UOp-8-S/procedimiento

/// <summary>Estado de la evaluación UOp-8-S (unidad: pantalla agrupada; X = 1 − A/B).</summary>
public sealed record EvaluacionConsistenciaAparienciaDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    string Alcance,
    string Evaluador,
    IReadOnlyList<PantallaApariencia> Pantallas,
    IReadOnlyList<GrupoApariencia> Grupos,
    IReadOnlyList<MarcaApariencia> Marcas,
    IReadOnlyList<string> SinAgrupar,
    IReadOnlyList<string> Problemas,
    int Paso,
    string? GrupoActivo,
    bool IndicacionesVistas,
    int A,
    int B,
    int GruposConfirmados,
    ResultadoMedidaDto? Resultado,
    string? Mensaje);

/// <summary>Acciones del evaluador en UOp-8-S (discriminador «tipo»).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(AcIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(AcNavegar), "navegar")]
[JsonDerivedType(typeof(AcIrAComparar), "ir-a-comparar")]
[JsonDerivedType(typeof(AcActivarGrupo), "activar-grupo")]
[JsonDerivedType(typeof(AcCrearGrupo), "crear-grupo")]
[JsonDerivedType(typeof(AcEditarGrupo), "editar-grupo")]
[JsonDerivedType(typeof(AcEliminarGrupo), "eliminar-grupo")]
[JsonDerivedType(typeof(AcMover), "mover")]
[JsonDerivedType(typeof(AcReordenar), "reordenar")]
[JsonDerivedType(typeof(AcMarcar), "marcar")]
[JsonDerivedType(typeof(AcAspectos), "aspectos")]
[JsonDerivedType(typeof(AcObservar), "observar")]
[JsonDerivedType(typeof(AcConfirmarGrupo), "confirmar-grupo")]
[JsonDerivedType(typeof(AcEvaluador), "evaluador")]
[JsonDerivedType(typeof(AcNuevaEvaluacion), "nueva-evaluacion")]
[JsonDerivedType(typeof(AcCargarAlcance), "cargar-alcance")]
public abstract record AccionConsistenciaApariencia;

public sealed record AcIndicacionesVistas : AccionConsistenciaApariencia;
/// <summary>Etapa: 0 Agrupar, 1 Comparar, 2 Resultados (navegación libre, como el menú lateral del prototipo).</summary>
public sealed record AcNavegar(int Paso) : AccionConsistenciaApariencia;
/// <summary>«Comparar grupos →»: exige la agrupación completa.</summary>
public sealed record AcIrAComparar : AccionConsistenciaApariencia;
public sealed record AcActivarGrupo(string GrupoId) : AccionConsistenciaApariencia;
public sealed record AcCrearGrupo : AccionConsistenciaApariencia;
/// <summary>Nombre y criterio del grupo; un campo null se conserva.</summary>
public sealed record AcEditarGrupo(string GrupoId, string? Nombre, string? Criterio) : AccionConsistenciaApariencia;
public sealed record AcEliminarGrupo(string GrupoId) : AccionConsistenciaApariencia;
/// <summary>Mueve una pantalla a un grupo (GrupoId null = «Sin agrupar»), opcionalmente antes de otra pantalla.</summary>
public sealed record AcMover(string PantallaId, string? GrupoId, string? AntesDe) : AccionConsistenciaApariencia;
/// <summary>Coloca la pantalla en la posición indicada dentro de su grupo.</summary>
public sealed record AcReordenar(string PantallaId, int Posicion) : AccionConsistenciaApariencia;
public sealed record AcMarcar(string PantallaId, bool Discordante) : AccionConsistenciaApariencia;
public sealed record AcAspectos(string PantallaId, IReadOnlyList<string> Aspectos) : AccionConsistenciaApariencia;
public sealed record AcObservar(string PantallaId, string? Observacion) : AccionConsistenciaApariencia;
public sealed record AcConfirmarGrupo(string GrupoId) : AccionConsistenciaApariencia;
public sealed record AcEvaluador(string? Evaluador) : AccionConsistenciaApariencia;
/// <summary>Conserva inventario y alcance; borra grupos, marcas, observaciones y evaluador.</summary>
public sealed record AcNuevaEvaluacion : AccionConsistenciaApariencia;
/// <summary>«Cargar inventario o avance»: reemplaza la evaluación por el inventario configurado en datos-demostracion/UOp-8-S.</summary>
public sealed record AcCargarAlcance : AccionConsistenciaApariencia;
