using Accesibilidad.Aplicacion.Configuracion;
using Accesibilidad.Aplicacion.Metricas;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Dominio;
using Accesibilidad.Infraestructura.Catalogo;

namespace Accesibilidad.Pruebas.Unitarias;

/// <summary>
/// Constructor de evaluaciones sintéticas en memoria sobre el catálogo real. Todos los datos son sintéticos.
/// </summary>
public sealed class Escenario
{
    public static readonly ICatalogoCriterios Catalogo =
        CatalogoCriteriosJson.CargarDesdeArchivo(Path.Combine(AppContext.BaseDirectory, "Datos", "criterios_catalogo.json"));

    public Evaluacion Evaluacion { get; }

    public Escenario(NivelWcag nivelObjetivo, params PerfilDiscapacidad[] perfiles)
    {
        Evaluacion = new Evaluacion
        {
            Id = Guid.NewGuid(),
            Sistema = "Sistema sintético de prueba",
            NivelObjetivo = nivelObjetivo,
            PerfilesEvaluados = perfiles.ToList(),
        };
    }

    public Escenario ConFunciones(int cantidad)
    {
        for (var i = 1; i <= cantidad; i++)
            Evaluacion.Funciones.Add(new Funcion
            {
                Id = $"F-{i:00}",
                EvaluacionId = Evaluacion.Id,
                Nombre = $"Función sintética {i}",
                Estado = EstadoFuncion.Confirmada,
            });
        return this;
    }

    /// <summary>Responde con <paramref name="valor"/> todos los pares exigidos por D8 (nivel ≤ L, perfil evaluado).</summary>
    public Escenario ResponderTodo(ValorRespuesta valor)
    {
        foreach (var f in Evaluacion.FuncionesEvaluables)
            foreach (var c in Catalogo.Todos.Where(c => c.EstaDentroDe(Evaluacion.NivelObjetivo) && c.PerteneceAAlguno(Evaluacion.PerfilesEvaluados)))
                Responder(f.Id, c.Id, valor);
        return this;
    }

    /// <summary>Registra o reemplaza la respuesta del par sin pasar por las validaciones del servicio.</summary>
    public Escenario Responder(string funcionId, string criterioId, ValorRespuesta valor, string? observacion = null)
    {
        Evaluacion.Respuestas.RemoveAll(r => r.FuncionId == funcionId && r.CriterioId == criterioId);
        Evaluacion.Respuestas.Add(new Respuesta
        {
            EvaluacionId = Evaluacion.Id,
            FuncionId = funcionId,
            CriterioId = criterioId,
            Valor = valor,
            Observacion = observacion,
        });
        return this;
    }

    public Escenario ConIdiomas(int requeridos, int implementados)
    {
        string[] codigos = { "es", "en", "pt", "qu", "fr" };
        for (var i = 0; i < requeridos; i++)
            Evaluacion.Idiomas.Add(new IdiomaEvaluado
            {
                EvaluacionId = Evaluacion.Id,
                Codigo = codigos[i],
                Requerido = true,
                Implementado = i < implementados,
            });
        return this;
    }

    public ResultadoCalculo Calcular(ConfiguracionMetricas? config = null) =>
        new CalculadorMetricas(Catalogo, config ?? new ConfiguracionMetricas()).Calcular(Evaluacion);

    public ResultadoMetricas Metricas(ConfiguracionMetricas? config = null)
    {
        var r = Calcular(config);
        Assert.False(r.TienePendientes, $"Hay {r.Pendientes.Count} pendientes inesperados.");
        return r.Metricas!;
    }

    /// <summary>Criterio del catálogo que pertenece a <paramref name="perfil"/> y es de nivel <paramref name="nivel"/>.</summary>
    public static Criterio Criterio(PerfilDiscapacidad perfil, NivelWcag nivel, int indice = 0) =>
        Catalogo.Todos.Where(c => c.PerteneceA(perfil) && c.Nivel == nivel).ElementAt(indice);
}
