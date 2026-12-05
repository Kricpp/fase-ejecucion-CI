using Accesibilidad.Aplicacion.Configuracion;

namespace Accesibilidad.Aplicacion.Reportes;

public sealed record PendienteModelo(string Codigo, string Descripcion);

/// <summary>Pendientes P1–P5 del modelo que siguen abiertos (sección 3 del encargo).</summary>
public static class PendientesModelo
{
    public static readonly IReadOnlyList<PendienteModelo> Todos = new[]
    {
        new PendienteModelo("P1", "Umbral aprobado por perfil (meta de X21_d): no definido."),
        new PendienteModelo("P2", "Alcance de la clasificación (por perfil o global): implementado por perfil, por confirmar."),
        new PendienteModelo("P3", "Cláusula ISO/IEC 25023 que respalda el índice (X21 + X22) / 2: por confirmar."),
        new PendienteModelo("P4", "Mapeo de reglas de Axe-Core a criterios WCAG: siguiente etapa."),
        new PendienteModelo("P5", "Validación oficial de la correspondencia criterio-perfil: el catálogo usa la asignación de trabajo."),
    };

    public static IReadOnlyList<PendienteModelo> Abiertos(ConfiguracionMetricas config)
    {
        var cerrados = new HashSet<string>(config.PendientesCerrados, StringComparer.OrdinalIgnoreCase);
        // P1 se cierra solo cuando existe un umbral configurado.
        if (config.UmbralAprobadoPorPerfil is { Count: > 0 }) cerrados.Add("P1");
        else cerrados.Remove("P1");
        return Todos.Where(p => !cerrados.Contains(p.Codigo)).ToList();
    }
}
