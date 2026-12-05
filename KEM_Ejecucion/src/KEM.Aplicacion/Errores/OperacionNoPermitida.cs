namespace KEM.Aplicacion.Errores;

/// <summary>
/// La operación existe pero no está permitida en el modo actual (p. ej. crear o seleccionar a mano cuando KEM está
/// conectado a la fase previa). La API lo traduce a ProblemDetails 403.
/// </summary>
public sealed class OperacionNoPermitida(string mensaje) : Exception(mensaje);
