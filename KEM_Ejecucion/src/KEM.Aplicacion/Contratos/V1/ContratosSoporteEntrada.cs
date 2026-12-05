using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.SoporteEntrada;

namespace KEM.Aplicacion.Contratos.V1;

// UOp-9-S · Input device support (M9). Ruta: /api/v1/ejecuciones/{id}/metricas/UOp-9-S/procedimiento

/// <summary>Estado de la evaluación UOp-9-S (unidad: función priorizada; X = A/B).</summary>
public sealed record EvaluacionSoporteEntradaDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    IReadOnlyList<string> Formas,
    IReadOnlyList<string> Catalogo,
    IReadOnlyList<ModuloEntrada> Modulos,
    IReadOnlyList<FuncionEntrada> Funciones,
    int Paso,
    bool IndicacionesVistas,
    int Total,
    int Revisadas,
    int Pendientes,
    int A,
    int B,
    ResultadoMedidaDto? Resultado,
    string? Mensaje);

/// <summary>Acciones del evaluador en UOp-9-S (discriminador «tipo»).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(SeIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(SeNavegar), "navegar")]
[JsonDerivedType(typeof(SeFormas), "formas")]
[JsonDerivedType(typeof(SeGuardarFuncion), "guardar-funcion")]
[JsonDerivedType(typeof(SeEliminarFuncion), "eliminar-funcion")]
[JsonDerivedType(typeof(SeMarcar), "marcar")]
[JsonDerivedType(typeof(SeRevisar), "revisar")]
[JsonDerivedType(typeof(SeObservar), "observar")]
[JsonDerivedType(typeof(SeReiniciar), "reiniciar-respuestas")]
[JsonDerivedType(typeof(SeCargarAlcance), "cargar-alcance")]
public abstract record AccionSoporteEntrada;

public sealed record SeIndicacionesVistas : AccionSoporteEntrada;
/// <summary>0 Evaluación (matriz), 1 Resultados (exige todas las funciones revisadas).</summary>
public sealed record SeNavegar(int Paso) : AccionSoporteEntrada;
/// <summary>Diálogo «Formas de entrada»: opciones marcadas y «Otra».</summary>
public sealed record SeFormas(IReadOnlyList<string> Seleccionadas, string? Otra) : AccionSoporteEntrada;
/// <summary>Agregar (FuncionId null) o editar una función.</summary>
public sealed record SeGuardarFuncion(string? FuncionId, string? Modulo, string? Nombre) : AccionSoporteEntrada;
public sealed record SeEliminarFuncion(string FuncionId) : AccionSoporteEntrada;
public sealed record SeMarcar(string FuncionId, GrupoSoporte Grupo, string Forma, bool Valor) : AccionSoporteEntrada;
public sealed record SeRevisar(string FuncionId, bool Revisada) : AccionSoporteEntrada;
public sealed record SeObservar(string FuncionId, string? Observacion) : AccionSoporteEntrada;
public sealed record SeReiniciar : AccionSoporteEntrada;
/// <summary>Reinicio controlado con el alcance configurado en datos-demostracion/UOp-9-S.</summary>
public sealed record SeCargarAlcance : AccionSoporteEntrada;
