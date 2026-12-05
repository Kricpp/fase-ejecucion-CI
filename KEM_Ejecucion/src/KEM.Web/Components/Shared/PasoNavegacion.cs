namespace KEM.Web.Components.Shared;

/// <summary>Paso de la navegación lateral. Si <see cref="Href"/> es null el paso está bloqueado.</summary>
public sealed record PasoNavegacion(int Numero, string Texto, string? Href, bool Actual, string? MotivoBloqueo = null);
