using System.Text.Json.Serialization;
using KEM.Dominio.Metricas.ValoresPredeterminados;

namespace KEM.Aplicacion.Contratos.V1;

// ULe-2-S · Valores predeterminados de entrada (L_M2). Ruta: /api/v1/ejecuciones/{id}/metricas/ULe-2-S/procedimiento

/// <summary>Estado de la evaluación ULe-2-S (reutiliza los records inmutables del dominio).</summary>
public sealed record EvaluacionValoresPredeterminadosDto(
    EncabezadoProcedimientoDto Encabezado,
    string Sistema,
    bool Ejemplo,
    IReadOnlyList<PantallaEntrada> Pantallas,
    int Paso,
    string? CampoActual,
    bool IndicacionesVistas,
    IReadOnlyList<bool> PasosPermitidos,
    int CapturasRevisadas,
    int CapturasTotales,
    int PantallasConfirmadas,
    int CamposTotales,
    int CamposVerificados,
    int CamposNoAplican,
    ResultadoMedidaDto? Resultado,
    bool DeteccionSimulada,
    string? Mensaje);

/// <summary>Acciones del evaluador en ULe-2-S (discriminador «tipo»).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tipo")]
[JsonDerivedType(typeof(VpIndicacionesVistas), "indicaciones-vistas")]
[JsonDerivedType(typeof(VpNavegar), "navegar")]
[JsonDerivedType(typeof(VpAgregarCaptura), "agregar-captura")]
[JsonDerivedType(typeof(VpEditarCaptura), "editar-captura")]
[JsonDerivedType(typeof(VpQuitarCaptura), "quitar-captura")]
[JsonDerivedType(typeof(VpConfirmarCaptura), "confirmar-captura")]
[JsonDerivedType(typeof(VpAgregarCampo), "agregar-campo")]
[JsonDerivedType(typeof(VpEditarCampo), "editar-campo")]
[JsonDerivedType(typeof(VpQuitarCampo), "quitar-campo")]
[JsonDerivedType(typeof(VpDetectarEtiquetas), "detectar-etiquetas")]
[JsonDerivedType(typeof(VpImportarCampos), "importar-campos")]
[JsonDerivedType(typeof(VpVerificar), "verificar")]
[JsonDerivedType(typeof(VpObservar), "observar")]
[JsonDerivedType(typeof(VpAdjuntarEvidencia), "adjuntar-evidencia")]
[JsonDerivedType(typeof(VpQuitarEvidencia), "quitar-evidencia")]
[JsonDerivedType(typeof(VpReiniciar), "reiniciar")]
[JsonDerivedType(typeof(VpCargarAlcance), "cargar-alcance")]
public abstract record AccionValoresPredeterminados;

public sealed record VpIndicacionesVistas : AccionValoresPredeterminados;
public sealed record VpNavegar(int Paso, string? CampoId) : AccionValoresPredeterminados;
/// <summary>Con imagen (multipart): añade una captura a la pantalla.</summary>
public sealed record VpAgregarCaptura(string PantallaId, string? Nombre) : AccionValoresPredeterminados;
/// <summary>Renombra; con imagen (multipart) además la reemplaza (se quitan sus campos y respuestas).</summary>
public sealed record VpEditarCaptura(string PantallaId, string CapturaId, string Nombre) : AccionValoresPredeterminados;
public sealed record VpQuitarCaptura(string PantallaId, string CapturaId) : AccionValoresPredeterminados;
public sealed record VpConfirmarCaptura(string PantallaId, string CapturaId) : AccionValoresPredeterminados;
public sealed record VpAgregarCampo(string PantallaId, string CapturaId, string Nombre, string? Seccion, double[]? Ubicacion) : AccionValoresPredeterminados;
public sealed record VpEditarCampo(string CampoId, string Nombre, string? Seccion, double[]? Ubicacion) : AccionValoresPredeterminados;
public sealed record VpQuitarCampo(string CampoId) : AccionValoresPredeterminados;
/// <summary>«Detectar etiquetas»: DETECCIÓN SIMULADA (candidatos configurados; no se analiza la imagen).</summary>
public sealed record VpDetectarEtiquetas(string PantallaId, string CapturaId) : AccionValoresPredeterminados;
/// <summary>«Importar de IA»: JSON pegado por el evaluador [{name, group, box}] (KEM no llama a ninguna IA).</summary>
public sealed record VpImportarCampos(string PantallaId, string CapturaId, string Json) : AccionValoresPredeterminados;
public sealed record VpVerificar(string CampoId, RespuestaLlenado Respuesta) : AccionValoresPredeterminados;
public sealed record VpObservar(string CampoId, string? Observacion) : AccionValoresPredeterminados;
/// <summary>Con imagen (multipart): evidencia opcional del llenado.</summary>
public sealed record VpAdjuntarEvidencia(string CampoId, string? Nombre) : AccionValoresPredeterminados;
public sealed record VpQuitarEvidencia(string CampoId) : AccionValoresPredeterminados;
public sealed record VpReiniciar : AccionValoresPredeterminados;
/// <summary>«Importar alcance»: carga (reinicio controlado) el alcance configurado en datos-demostracion.</summary>
public sealed record VpCargarAlcance : AccionValoresPredeterminados;
