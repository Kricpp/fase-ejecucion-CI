using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.PersonalizacionInterfaz;

namespace KEM.Aplicacion.Contratos.V1;

// UOp-4-S · User interface customizability (M4). Ruta: /api/v1/ejecuciones/{id}/metricas/UOp-4-S/procedimiento

/// <summary>Estado de la evaluación UOp-4-S (unidad de evaluación: pantalla).</summary>
public sealed record EvaluacionPersonalizacionInterfazDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    string Evaluador,
    IReadOnlyList<PantallaPersonalizacion> Pantallas,
    int Paso,
    int Indice,
    bool IndicacionesVistas,
    int A,
    int B,
    int Revisadas,
    int Total,
    int Deberian,
    int NoRequieren,
    int Pendientes,
    ResultadoMedidaDto? Resultado,
    string? Mensaje);

/// <summary>Acciones del evaluador en UOp-4-S (discriminador «tipo»).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(PiIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(PiNavegar), "navegar")]
[JsonDerivedType(typeof(PiDatos), "datos")]
[JsonDerivedType(typeof(PiResponder), "responder")]
[JsonDerivedType(typeof(PiObservar), "observar")]
[JsonDerivedType(typeof(PiLimpiarRespuesta), "limpiar-respuesta")]
[JsonDerivedType(typeof(PiAgregarPantalla), "agregar-pantalla")]
[JsonDerivedType(typeof(PiEditarPantalla), "editar-pantalla")]
[JsonDerivedType(typeof(PiEliminarPantalla), "eliminar-pantalla")]
[JsonDerivedType(typeof(PiVaciar), "vaciar")]
[JsonDerivedType(typeof(PiReiniciar), "reiniciar")]
[JsonDerivedType(typeof(PiCargarAlcance), "cargar-alcance")]
public abstract record AccionPersonalizacionInterfaz;

public sealed record PiIndicacionesVistas : AccionPersonalizacionInterfaz;
/// <summary>Etapa (0 Inventario, 1 Evaluación, 2 Resultados) e índice de la pantalla.</summary>
public sealed record PiNavegar(int Paso, int? Indice) : AccionPersonalizacionInterfaz;
/// <summary>Sistema y evaluador; un campo null se conserva.</summary>
public sealed record PiDatos(string? Sistema, string? Evaluador) : AccionPersonalizacionInterfaz;
public sealed record PiResponder(string PantallaId, SituacionPersonalizacion Situacion) : AccionPersonalizacionInterfaz;
public sealed record PiObservar(string PantallaId, string? Observacion) : AccionPersonalizacionInterfaz;
public sealed record PiLimpiarRespuesta(string PantallaId) : AccionPersonalizacionInterfaz;
/// <summary>«Añadir pantalla» (multipart con la captura obligatoria).</summary>
public sealed record PiAgregarPantalla(string? Nombre, string? Modulo, string? Submodulo, string? Criticidad, string? Frecuencia) : AccionPersonalizacionInterfaz;
/// <summary>«Editar pantalla» (captura opcional; reemplazarla borra respuesta y observación).</summary>
public sealed record PiEditarPantalla(string PantallaId, string? Nombre, string? Modulo, string? Submodulo, string? Criticidad, string? Frecuencia) : AccionPersonalizacionInterfaz;
public sealed record PiEliminarPantalla(string PantallaId) : AccionPersonalizacionInterfaz;
public sealed record PiVaciar : AccionPersonalizacionInterfaz;
public sealed record PiReiniciar : AccionPersonalizacionInterfaz;
/// <summary>Carga (reinicio controlado) el inventario configurado en datos-demostracion/UOp-4-S.</summary>
public sealed record PiCargarAlcance : AccionPersonalizacionInterfaz;
