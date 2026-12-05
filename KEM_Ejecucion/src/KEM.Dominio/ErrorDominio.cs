namespace KEM.Dominio;

/// <summary>Violación de una regla del dominio. La API la traduce a ProblemDetails 422/400.</summary>
public sealed class ErrorDominio(string mensaje) : Exception(mensaje);
