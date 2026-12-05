using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Seleccion;

namespace KEM.Web.Clientes;

/// <summary>Textos de presentación de estados y disponibilidad (sin reglas de negocio).</summary>
public static class Presentacion
{
    public static string Disponibilidad(DisponibilidadMetrica d) => d switch
    {
        DisponibilidadMetrica.Implementada => "Implementada",
        DisponibilidadMetrica.PrototipoDisponible => "Pendiente · prototipo disponible",
        _ => "Pendiente · sin prototipo"
    };

    public static string ClaseDisponibilidad(DisponibilidadMetrica d) => d switch
    {
        DisponibilidadMetrica.Implementada => "badge ok",
        DisponibilidadMetrica.PrototipoDisponible => "badge pending",
        _ => "badge none"
    };

    public static string EstadoSeleccion(EstadoSeleccionSubcaracteristica e) => e switch
    {
        EstadoSeleccionSubcaracteristica.Completa => "Selección completa",
        EstadoSeleccionSubcaracteristica.Parcial => "Selección parcial",
        EstadoSeleccionSubcaracteristica.SinMetricas => "Sin métricas seleccionadas",
        _ => "No seleccionada"
    };

    public static string Estado(EstadoMetricaEjecucion e) => e switch
    {
        EstadoMetricaEjecucion.Pendiente => "Pendiente",
        EstadoMetricaEjecucion.EnProgreso => "En progreso",
        EstadoMetricaEjecucion.Evaluada => "Evaluada",
        EstadoMetricaEjecucion.NoAplicable => "No aplicable",
        EstadoMetricaEjecucion.NoImplementada => "No implementada",
        _ => "Excluida"
    };

    public static string ClaseEstado(EstadoMetricaEjecucion e) => e switch
    {
        EstadoMetricaEjecucion.Evaluada => "badge ok",
        EstadoMetricaEjecucion.EnProgreso => "badge",
        EstadoMetricaEjecucion.Pendiente => "badge",
        EstadoMetricaEjecucion.NoImplementada => "badge pending",
        _ => "badge none"
    };

    public static string Tipo(TipoMedida t) => t == TipoMedida.Generica ? "G · genérica" : "S · específica";
}
