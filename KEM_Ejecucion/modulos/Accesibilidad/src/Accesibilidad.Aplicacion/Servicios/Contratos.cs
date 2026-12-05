using Accesibilidad.Aplicacion.Metricas;
using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Servicios;

// ---- Solicitudes (los enums llegan como texto para devolver errores claros) ----

/// <summary>
/// NivelObjetivo es la etiqueta de negocio: MuyAlto, Alto, Medio o Basico (ver ObjetivoEvaluacion). La fecha la pone
/// el servidor y el evaluador queda "Anónimo". La contraseña llega en claro (HTTPS) y se cifra antes de persistir.
/// </summary>
public sealed record CrearEvaluacionSolicitud(
    string? Sistema,
    string? UrlAmbiente,
    string? UsuarioAmbientePrueba,
    string? ContrasenaAmbientePrueba,
    string? NivelObjetivo,
    List<string>? PerfilesEvaluados)
{
    /// <summary>Nunca imprime la contraseña (los records la incluirían en ToString).</summary>
    public override string ToString() =>
        $"CrearEvaluacionSolicitud {{ Sistema = {Sistema}, UrlAmbiente = {UrlAmbiente}, NivelObjetivo = {NivelObjetivo}, " +
        $"TieneUsuario = {!string.IsNullOrEmpty(UsuarioAmbientePrueba)}, TieneContrasena = {!string.IsNullOrEmpty(ContrasenaAmbientePrueba)} }}";
}

/// <summary>
/// Accion: "Confirmar", "Editar" o "Descartar". Nombre/Descripcion/PaginaFuente solo para Editar, que no cambia el id
/// ni el estado (nombre obligatorio, máx. 80; descripción opcional, máx. 300).
/// </summary>
public sealed record ActualizarFuncionSolicitud(
    string? Accion,
    string? Nombre,
    string? Descripcion,
    string? PaginaFuente);

/// <summary>
/// Alta manual: { id, nombre, descripcion? }. Un "paginaFuente" enviado por un cliente legacy se ignora (no es 400) y la
/// función queda con PaginaFuente = null.
/// </summary>
public sealed record AgregarFuncionSolicitud(
    string? Id,
    string? Nombre,
    string? Descripcion);

public sealed record RespuestaSolicitud(
    string? FuncionId,
    string? CriterioId,
    string? Valor,
    string? Observacion,
    string? Evidencia);

public sealed record LoteRespuestasSolicitud(List<RespuestaSolicitud>? Respuestas);

public sealed record IdiomaSolicitud(string? Codigo, bool Requerido, bool Implementado);

public sealed record LoteIdiomasSolicitud(List<IdiomaSolicitud>? Idiomas);

// ---- Vistas ----

public sealed record FuncionDto(
    string Id, string Nombre, string Descripcion, string? PaginaFuente, EstadoFuncion Estado, string Origen,
    DateTime? FechaUltimaEdicion = null)
{
    public static FuncionDto Desde(Funcion f) =>
        new(f.Id, f.Nombre, f.Descripcion, f.PaginaFuente, f.Estado, f.Origen, f.FechaUltimaEdicion);
}

public sealed record IdiomaDto(string Codigo, bool Requerido, bool Implementado, string Fuente);

public sealed record RespuestaDto(
    string FuncionId, string CriterioId, ValorRespuesta Valor, string? Observacion, string? RutaEvidencia, DateTime FechaRegistro);

public sealed record EvaluacionDto(
    Guid Id,
    string Sistema,
    string UrlAmbiente,
    DateTime Fecha,
    string Evaluador,
    string DocumentoOrigen,
    NivelWcag NivelObjetivo,
    string ObjetivoDeclarado,
    CredencialesAmbienteDto CredencialesAmbiente,
    IReadOnlyList<PerfilDiscapacidad> PerfilesEvaluados,
    IReadOnlyList<FuncionDto> Funciones,
    IReadOnlyList<IdiomaDto> Idiomas,
    IReadOnlyList<RespuestaDto> Respuestas)
{
    public static EvaluacionDto Desde(Evaluacion e) => new(
        e.Id, e.Sistema, e.UrlAmbiente, e.Fecha, e.Evaluador, e.DocumentoOrigen, e.NivelObjetivo, e.ObjetivoDeclarado,
        new CredencialesAmbienteDto(
            !string.IsNullOrEmpty(e.UsuarioAmbientePrueba), !string.IsNullOrEmpty(e.ContrasenaAmbientePruebaCifrada)),
        e.PerfilesEvaluados,
        e.Funciones.OrderBy(f => f.Id).Select(FuncionDto.Desde).ToList(),
        e.Idiomas.OrderBy(i => i.Codigo).Select(i => new IdiomaDto(i.Codigo, i.Requerido, i.Implementado, i.Fuente)).ToList(),
        e.Respuestas.OrderBy(r => r.FuncionId).ThenBy(r => r.CriterioId)
            .Select(r => new RespuestaDto(r.FuncionId, r.CriterioId, r.Valor, r.Observacion, r.RutaEvidencia, r.FechaRegistro)).ToList());
}

/// <summary>Solo dice si hay credenciales guardadas; nunca las devuelve.</summary>
public sealed record CredencialesAmbienteDto(bool TieneUsuario, bool TieneContrasena);

/// <summary>
/// Diagnóstico interno (solo Development): comprueba que la contraseña guardada se descifra, sin devolverla.
/// </summary>
public sealed record DiagnosticoCredencialesDto(
    string? UsuarioAmbientePrueba, bool TieneContrasena, bool? DescifradoCorrecto, int? LongitudContrasena);

public sealed record CriterioDto(
    string Id, string NombreEs, string NombreEn, NivelWcag Nivel, IReadOnlyCollection<PerfilDiscapacidad> Perfiles,
    string Pregunta, string ComoVerificar, string Recomendacion)
{
    public static CriterioDto Desde(Criterio c) =>
        new(c.Id, c.NombreEs, c.NombreEn, c.Nivel, c.Perfiles, c.Pregunta, c.ComoVerificar, c.Recomendacion);
}

public sealed record PendientesDto(Guid EvaluacionId, NivelWcag NivelObjetivo, int Total, IReadOnlyList<ParPendiente> Pendientes);

public sealed record ResultadoImportacionDto(int FuncionesCreadas, int IdiomasRegistrados, IReadOnlyList<FuncionDto> Funciones);

public sealed record ResultadoLoteRespuestasDto(int Registradas, int Actualizadas);
