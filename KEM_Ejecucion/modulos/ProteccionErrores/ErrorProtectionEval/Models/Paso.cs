namespace ErrorProtectionEval.Models;

/// <summary>Paso del Análisis Jerárquico de Tareas (HTA) generado por el LLM.</summary>
public class Paso
{
    public int Id { get; set; }
    public int EvaluacionId { get; set; }
    public string TareaId { get; set; } = "";
    public string Tarea { get; set; } = "";
    public string PasoId { get; set; } = "";
    public string Accion { get; set; } = "";
}
