using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.ConsistenciaOperativa;
using KEM.Dominio.Metricas.EsteticaInterfaz;

namespace KEM.Aplicacion.Contratos.V1;

// Incremento 7 · UOp-1-G (consistencia operativa) y UIn-1-S (estética de la interfaz · CALISTA).
// Además de las rutas comunes: GET …/procedimiento/exportar/{json|csv}.

public sealed record EvaluacionConsistenciaOperativaDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    IReadOnlyList<TareaOperativa> Tareas,
    IReadOnlyList<GrupoOperativo> Grupos,
    IReadOnlyDictionary<string, string> Asignacion,
    IReadOnlyDictionary<string, RespuestaGrupo> Respuestas,
    IReadOnlyDictionary<string, string> Opciones,
    bool Confirmada,
    int Actual,
    int Paso,
    bool IndicacionesVistas,
    IReadOnlyList<bool> PasosPermitidos,
    bool GruposValidos,
    int MaximoGrupos,
    IReadOnlyList<string> GruposRespondidos,
    IReadOnlyList<string> Inconsistentes,
    int A,
    int B,
    ResultadoMedidaDto? Resultado,
    string? Mensaje);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(CoIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(CoAsignar), "asignar")]
[JsonDerivedType(typeof(CoRenombrar), "renombrar")]
[JsonDerivedType(typeof(CoCrearGrupo), "crear-grupo")]
[JsonDerivedType(typeof(CoEliminarGrupo), "eliminar-grupo")]
[JsonDerivedType(typeof(CoAgruparPorTipo), "agrupar-por-tipo")]
[JsonDerivedType(typeof(CoConfirmar), "confirmar")]
[JsonDerivedType(typeof(CoNavegar), "navegar")]
[JsonDerivedType(typeof(CoResponder), "responder")]
[JsonDerivedType(typeof(CoMarcarAfectada), "marcar-afectada")]
[JsonDerivedType(typeof(CoAnotar), "anotar")]
[JsonDerivedType(typeof(CoDejarPendiente), "dejar-pendiente")]
[JsonDerivedType(typeof(CoReiniciar), "reiniciar")]
public abstract record AccionConsistenciaOperativa;

public sealed record CoIndicacionesVistas : AccionConsistenciaOperativa;
/// <summary>GrupoId nulo o vacío = «Sin grupo».</summary>
public sealed record CoAsignar(string TareaId, string? GrupoId) : AccionConsistenciaOperativa;
public sealed record CoRenombrar(string GrupoId, string Nombre) : AccionConsistenciaOperativa;
public sealed record CoCrearGrupo : AccionConsistenciaOperativa;
public sealed record CoEliminarGrupo(string GrupoId) : AccionConsistenciaOperativa;
public sealed record CoAgruparPorTipo : AccionConsistenciaOperativa;
public sealed record CoConfirmar : AccionConsistenciaOperativa;
public sealed record CoNavegar(int Paso, int? Grupo) : AccionConsistenciaOperativa;
public sealed record CoResponder(string GrupoId, string Eleccion) : AccionConsistenciaOperativa;
public sealed record CoMarcarAfectada(string GrupoId, string TareaId, bool Afectada) : AccionConsistenciaOperativa;
public sealed record CoAnotar(string GrupoId, string Nota) : AccionConsistenciaOperativa;
public sealed record CoDejarPendiente(string GrupoId) : AccionConsistenciaOperativa;
public sealed record CoReiniciar : AccionConsistenciaOperativa;

public sealed record EvaluacionEsteticaInterfazDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    IReadOnlyList<PantallaCalista> Pantallas,
    string Rigor,
    double Umbral,
    string EstadoUmbral,
    IReadOnlyList<string> Seleccion,
    bool Confirmada,
    bool Consultada,
    int Actual,
    int Paso,
    bool IndicacionesVistas,
    IReadOnlyList<bool> PasosPermitidos,
    IReadOnlyList<string> Cumplen,
    int A,
    int B,
    ResultadoMedidaDto? Resultado,
    string? Mensaje);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(EiIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(EiSeleccionar), "seleccionar")]
[JsonDerivedType(typeof(EiSeleccionarTodas), "seleccionar-todas")]
[JsonDerivedType(typeof(EiQuitarSeleccion), "quitar-seleccion")]
[JsonDerivedType(typeof(EiConfirmar), "confirmar")]
[JsonDerivedType(typeof(EiConsultar), "consultar")]
[JsonDerivedType(typeof(EiNavegar), "navegar")]
[JsonDerivedType(typeof(EiReiniciar), "reiniciar")]
public abstract record AccionEsteticaInterfaz;

public sealed record EiIndicacionesVistas : AccionEsteticaInterfaz;
public sealed record EiSeleccionar(string PantallaId, bool Incluir) : AccionEsteticaInterfaz;
public sealed record EiSeleccionarTodas : AccionEsteticaInterfaz;
public sealed record EiQuitarSeleccion : AccionEsteticaInterfaz;
public sealed record EiConfirmar : AccionEsteticaInterfaz;
public sealed record EiConsultar : AccionEsteticaInterfaz;
public sealed record EiNavegar(int Paso, int? Actual) : AccionEsteticaInterfaz;
public sealed record EiReiniciar : AccionEsteticaInterfaz;
