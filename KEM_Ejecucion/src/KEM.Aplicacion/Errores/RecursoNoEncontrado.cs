namespace KEM.Aplicacion.Errores;

/// <summary>El recurso solicitado no existe. La API lo traduce a ProblemDetails 404.</summary>
public sealed class RecursoNoEncontrado(string mensaje) : Exception(mensaje);
