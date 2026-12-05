namespace Accesibilidad.Web.Servicios;

// DTOs que reflejan el JSON camelCase de Accesibilidad.Api. Los enums llegan como texto y se conservan como texto:
// el frontend muestra lo que devuelve la API y no reinterpreta valores de dominio.

// ---------- Solicitudes (esquemas del Swagger) ----------

public sealed class CrearEvaluacionSolicitud
{
    public string? Sistema { get; set; }
    public string? UrlAmbiente { get; set; }

    /// <summary>Solo si hay URL. La contraseña viaja en claro por HTTPS y la API la cifra antes de guardarla.</summary>
    public string? UsuarioAmbientePrueba { get; set; }
    public string? ContrasenaAmbientePrueba { get; set; }

    /// <summary>Etiqueta de negocio: MuyAlto, Alto, Medio o Basico.</summary>
    public string? NivelObjetivo { get; set; }
    public List<string> PerfilesEvaluados { get; set; } = new();
}

/// <summary>Alta manual: { id, nombre, descripcion? } (sin página fuente).</summary>
public sealed class AgregarFuncionSolicitud
{
    public string? Id { get; set; }
    public string? Nombre { get; set; }
    public string? Descripcion { get; set; }
}

public sealed class ActualizarFuncionSolicitud
{
    public string? Accion { get; set; }
    public string? Nombre { get; set; }
    public string? Descripcion { get; set; }
    public string? PaginaFuente { get; set; }
}

public sealed class RespuestaSolicitud
{
    public string? FuncionId { get; set; }
    public string? CriterioId { get; set; }
    public string? Valor { get; set; }
    public string? Observacion { get; set; }
    public string? Evidencia { get; set; }
}

public sealed class LoteRespuestasSolicitud
{
    public List<RespuestaSolicitud> Respuestas { get; set; } = new();
}

public sealed class IdiomaSolicitud
{
    public string? Codigo { get; set; }
    public bool Requerido { get; set; }
    public bool Implementado { get; set; }
}

public sealed class LoteIdiomasSolicitud
{
    public List<IdiomaSolicitud> Idiomas { get; set; } = new();
}

/// <summary>Contrato de POST /evaluaciones/{id}/funciones/importar (sección 7). Los nulos no se envían.</summary>
public sealed class ImportacionFuncionesDto
{
    public string? EvaluacionId { get; set; }
    public List<FuncionImportacionDto> Funciones { get; set; } = new();
    public List<string> IdiomasRequeridos { get; set; } = new();
}

/// <summary>
/// Función del contrato de /importar tal como la usa la Web (propuesta del extractor LLM). No tiene página fuente: si
/// la respuesta trae "paginaFuente" o "pagina_fuente", el deserializador la descarta y nunca se reenvía a /importar.
/// </summary>
public sealed class FuncionImportacionDto
{
    public string? Id { get; set; }
    public string? Nombre { get; set; }
    public string? Descripcion { get; set; }
    public string? Estado { get; set; }
}

// ---------- Respuestas ----------

/// <summary>Respuesta de POST /evaluaciones/{id}/funciones/extraer (propuesta del extractor LLM; no persiste nada).</summary>
public sealed class ResultadoExtraccionDto
{
    public ImportacionFuncionesDto Importacion { get; set; } = new();
    public string Fuente { get; set; } = "";
    public List<string> ReglasDeNegocio { get; set; } = new();
    public string Notas { get; set; } = "";
    public List<string> Advertencias { get; set; } = new();
    public string Proveedor { get; set; } = "";
    public string Modelo { get; set; } = "";
    public string NombreArchivo { get; set; } = "";
    public int CaracteresDocumento { get; set; }
    public int CaracteresEnviados { get; set; }
    public bool Truncado { get; set; }
}

/// <summary>Respuesta de POST /evaluaciones/{id}/funciones/importar.</summary>
public sealed class ResultadoImportacionDto
{
    public int FuncionesCreadas { get; set; }
    public int IdiomasRegistrados { get; set; }
    public List<FuncionDto> Funciones { get; set; } = new();
}

/// <summary>GET /evaluaciones/{id}/tiempo-estimado (prueba piloto de accesibilidad, noviembre 2026).</summary>
/// <remarks>Duraciones en segundos (el piloto registró MM:SS). Los textos llegan ya formateados por la API.</remarks>
public sealed class TiempoEstimadoDto
{
    public int Segundos { get; set; }
    public string Texto { get; set; } = "";
    public string Fuente { get; set; } = "";
    public List<DesgloseTiempoPerfilDto> Desglose { get; set; } = new();
}

public sealed class DesgloseTiempoPerfilDto
{
    public string Perfil { get; set; } = "";
    public int SegundosTotal { get; set; }
    public string TextoTotal { get; set; } = "";
    public List<TramoTiempoDto> Tramos { get; set; } = new();
}

public sealed class TramoTiempoDto
{
    public string Nivel { get; set; } = "";
    public int SegundosIncremental { get; set; }
    public int SegundosAcumulado { get; set; }
    public string TextoIncremental { get; set; } = "";
}

/// <summary>Fila de GET /evaluaciones.</summary>
public sealed class EvaluacionResumenDto
{
    public Guid Id { get; set; }
    public string Sistema { get; set; } = "";
    public string NivelObjetivo { get; set; } = "";
    public List<string> PerfilesEvaluados { get; set; } = new();
    public string Evaluador { get; set; } = "";
    public DateTime Fecha { get; set; }
}

public sealed class EvaluacionDto
{
    public Guid Id { get; set; }
    public string Sistema { get; set; } = "";
    public string UrlAmbiente { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string Evaluador { get; set; } = "";
    public string DocumentoOrigen { get; set; } = "";
    public string NivelObjetivo { get; set; } = "";
    public string ObjetivoDeclarado { get; set; } = "";
    public CredencialesAmbienteDto CredencialesAmbiente { get; set; } = new();
    public List<string> PerfilesEvaluados { get; set; } = new();
    public List<FuncionDto> Funciones { get; set; } = new();
    public List<IdiomaDto> Idiomas { get; set; } = new();
    public List<RespuestaDto> Respuestas { get; set; } = new();
}

/// <summary>Respuesta de GET /catalogo/criterios-por-perfil (la API cuenta; la Web solo muestra).</summary>
public sealed class ConteoCriteriosObjetivoDto
{
    public string Objetivo { get; set; } = "";
    public string NivelWcag { get; set; } = "";
    public List<ConteoCriteriosPerfilDto> Perfiles { get; set; } = new();
}

public sealed class ConteoCriteriosPerfilDto
{
    public string Perfil { get; set; } = "";
    public int Criterios { get; set; }
}

/// <summary>La API solo dice si hay credenciales guardadas; nunca las devuelve.</summary>
public sealed class CredencialesAmbienteDto
{
    public bool TieneUsuario { get; set; }
    public bool TieneContrasena { get; set; }
}

public sealed class FuncionDto
{
    public string Id { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string? PaginaFuente { get; set; }
    public string Estado { get; set; } = "";

    /// <summary>Se conserva en los datos, pero la tabla de Funciones ya no lo muestra.</summary>
    public string Origen { get; set; } = "";

    /// <summary>Última edición de nombre o descripción (UTC).</summary>
    public DateTime? FechaUltimaEdicion { get; set; }
}

public sealed class IdiomaDto
{
    public string Codigo { get; set; } = "";
    public bool Requerido { get; set; }
    public bool Implementado { get; set; }
    public string Fuente { get; set; } = "";
}

public sealed class RespuestaDto
{
    public string FuncionId { get; set; } = "";
    public string CriterioId { get; set; } = "";
    public string Valor { get; set; } = "";
    public string? Observacion { get; set; }
    public string? RutaEvidencia { get; set; }
    public DateTime FechaRegistro { get; set; }
}

public sealed class CriterioDto
{
    public string Id { get; set; } = "";
    public string NombreEs { get; set; } = "";
    public string NombreEn { get; set; } = "";
    public string Nivel { get; set; } = "";
    public List<string> Perfiles { get; set; } = new();
    public string Pregunta { get; set; } = "";
    public string ComoVerificar { get; set; } = "";
    public string Recomendacion { get; set; } = "";
}

public sealed class ParPendienteDto
{
    public string FuncionId { get; set; } = "";
    public string FuncionNombre { get; set; } = "";
    public string CriterioId { get; set; } = "";
    public string CriterioNombre { get; set; } = "";
    public string Nivel { get; set; } = "";
    public List<string> PerfilesEvaluadosDelCriterio { get; set; } = new();
}

public sealed class PendientesDto
{
    public Guid EvaluacionId { get; set; }
    public string NivelObjetivo { get; set; } = "";
    public int Total { get; set; }
    public List<ParPendienteDto> Pendientes { get; set; } = new();
}

public sealed class ResultadoLoteRespuestasDto
{
    public int Registradas { get; set; }
    public int Actualizadas { get; set; }
}

public sealed class NivelPerfilDto
{
    public string Nivel { get; set; } = "";
    public string Estado { get; set; } = "";
    public int CriteriosNoCumplidos { get; set; }
}

public sealed class IncumplimientoDto
{
    public string FuncionId { get; set; } = "";
    public string FuncionNombre { get; set; } = "";
    public string CriterioId { get; set; } = "";
    public string CriterioNombre { get; set; } = "";
    public string Nivel { get; set; } = "";
    public string? Observacion { get; set; }
    public string? RutaEvidencia { get; set; }
}

public sealed class FuncionEnPerfilDto
{
    public string FuncionId { get; set; } = "";
    public string Nombre { get; set; } = "";
    public int CriteriosContados { get; set; }
    public bool? Usable { get; set; }
}

public sealed class MetricaPerfilDto
{
    public string Perfil { get; set; } = "";
    public int A { get; set; }
    public int B { get; set; }
    public double? X21 { get; set; }
    public string Rango { get; set; } = "";
    public string? RangoEtiqueta { get; set; }
    public List<NivelPerfilDto> Niveles { get; set; } = new();
    public bool SinDatos { get; set; }
    public double? Umbral { get; set; }
    public bool? AlcanzaUmbral { get; set; }
    public List<IncumplimientoDto> Incumplimientos { get; set; } = new();
    public List<FuncionEnPerfilDto> Funciones { get; set; } = new();
}

public sealed class MetricaIdiomasDto
{
    public int Requeridos { get; set; }
    public int Implementados { get; set; }
    public double? X22 { get; set; }
    public List<string> Cumplidos { get; set; } = new();
    public List<string> Faltantes { get; set; } = new();
}

public sealed class ResultadoMetricasDto
{
    public Guid EvaluacionId { get; set; }
    public string NivelObjetivo { get; set; } = "";
    public List<MetricaPerfilDto> Perfiles { get; set; } = new();
    public double? X21 { get; set; }
    public List<string> PerfilesSinDatos { get; set; } = new();
    public MetricaIdiomasDto Idiomas { get; set; } = new();
    public double? IndiceGeneral { get; set; }
    public double? IndiceGeneralPorcentaje { get; set; }
    public List<string> Avisos { get; set; } = new();
}

public sealed class EncabezadoReporteDto
{
    public Guid EvaluacionId { get; set; }
    public string Sistema { get; set; } = "";
    public string UrlAmbiente { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string Evaluador { get; set; } = "";
    public string DocumentoOrigen { get; set; } = "";
    public string NivelObjetivo { get; set; } = "";
    public List<string> PerfilesEvaluados { get; set; } = new();
    public int FuncionesEvaluadas { get; set; }
    public int FuncionesDescartadas { get; set; }
}

public sealed class PerfilReporteDto
{
    public string Perfil { get; set; } = "";
    public int A { get; set; }
    public int B { get; set; }
    public double? X21 { get; set; }
    public bool SinDatos { get; set; }
    public string Rango { get; set; } = "";
    public string? RangoEtiqueta { get; set; }
    public List<NivelPerfilDto> Niveles { get; set; } = new();
    public double? Umbral { get; set; }
    public bool? AlcanzaUmbral { get; set; }
    public List<IncumplimientoDto> NoCumple { get; set; } = new();
}

public sealed class PendienteModeloDto
{
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
}

public sealed class ReporteDto
{
    public EncabezadoReporteDto Evaluacion { get; set; } = new();
    public List<PerfilReporteDto> Perfiles { get; set; } = new();
    public double? X21 { get; set; }
    public List<string> PerfilesSinDatos { get; set; } = new();
    public MetricaIdiomasDto Idiomas { get; set; } = new();
    public double? IndiceGeneral { get; set; }
    public double? IndiceGeneralPorcentaje { get; set; }
    public List<string> Avisos { get; set; } = new();
    public List<PendienteModeloDto> PendientesAbiertos { get; set; } = new();
}

/// <summary>
/// ProblemDetails (RFC 9457) devuelto por la API. Incluye las extensiones "errors" (400/409) y
/// "total"/"pendientes" (422 por pares pendientes, regla D8).
/// </summary>
public sealed class ProblemaApi
{
    public string? Type { get; set; }
    public string? Title { get; set; }
    public int? Status { get; set; }
    public string? Detail { get; set; }
    public string? Instance { get; set; }
    public Dictionary<string, string[]>? Errors { get; set; }
    public int? Total { get; set; }
    public List<ParPendienteDto>? Pendientes { get; set; }
}
