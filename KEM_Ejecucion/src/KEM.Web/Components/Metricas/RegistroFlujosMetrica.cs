using KEM.Web.Components.Metricas.RevisionFunciones;

namespace KEM.Web.Components.Metricas;

/// <summary>
/// Registro de componentes de flujo por métrica. Cada métrica implementada aporta su propio componente Blazor
/// —con sus pasos particulares— y se registra aquí sin modificar las existentes.
/// Parámetros que recibe el componente: <c>EjecucionId</c> (Guid), <c>MetricaId</c> (string),
/// <c>Navegacion</c> (<see cref="KEM.Aplicacion.Contratos.V1.NavegacionMetricaDto"/>) y
/// <c>OnEstadoCambiado</c> (EventCallback&lt;EstadoMetricaEjecucion&gt;).
/// </summary>
public static class RegistroFlujosMetrica
{
    private static readonly Dictionary<string, Type> Flujos = new(StringComparer.Ordinal)
    {
        // Incremento 3
        ["ULe-1-G"] = typeof(FlujoULe1G),
        ["UAp-1-G"] = typeof(FlujoUAp1G),
        // Incremento 4
        ["ULe-2-S"] = typeof(Procedimientos.FlujoULe2S),
        ["ULe-4-S"] = typeof(Procedimientos.FlujoULe4S),
        ["UOp-4-S"] = typeof(Procedimientos.FlujoUOp4S),
        ["UOp-5-S"] = typeof(Procedimientos.FlujoUOp5S),
        ["UOp-6-S"] = typeof(Procedimientos.FlujoUOp6S),
        ["UOp-7-S"] = typeof(Procedimientos.FlujoUOp7S),
        ["UOp-8-S"] = typeof(Procedimientos.FlujoUOp8S),
        ["UOp-9-S"] = typeof(Procedimientos.FlujoUOp9S),
        // Incremento 7
        ["UAp-2-S"] = typeof(Procedimientos.FlujoRevisionPriorizada),
        ["UAp-3-S"] = typeof(Procedimientos.FlujoRevisionPriorizada),
        ["ULe-3-S"] = typeof(Procedimientos.FlujoRevisionPriorizada),
        ["UOp-2-G"] = typeof(Procedimientos.FlujoRevisionPriorizada),
        ["UOp-3-S"] = typeof(Procedimientos.FlujoUOp3S),
        ["UOp-1-G"] = typeof(Procedimientos.FlujoUOp1G),
        ["UIn-1-S"] = typeof(Procedimientos.FlujoUIn1S),
    };

    public static Type? Obtener(string metricaId) => Flujos.GetValueOrDefault(metricaId);

    public static IReadOnlyCollection<string> Registradas => Flujos.Keys;
}
