namespace ErrorProtectionEval.Models;

/// <summary>Error humano identificado (HEA SHERPA) + respuestas Q1-Q6 del evaluador.</summary>
public class ErrorItem
{
    public int Id { get; set; }
    public int EvaluacionId { get; set; }

    /// <summary>Identificador lógico generado por el LLM ("E001", "E002", ...). Lo usan las cadenas.</summary>
    public string ErrorId { get; set; } = "";

    /// <summary>FK lógico → Paso.PasoId</summary>
    public string PasoId { get; set; } = "";
    public string CodigoSherpa { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Consecuencia { get; set; } = "";
    /// <summary>"skill" | "rule" | "knowledge"</summary>
    public string Mecanismo { get; set; } = "";

    // Cadenas
    public string? OrigenId { get; set; }
    public string? DerivadoIds { get; set; }
    public string? PuntoRecuperacion { get; set; }

    // Q1-Q6 (Fase B)
    public bool? Q1 { get; set; }
    public bool? Q2 { get; set; }
    public bool? Q3 { get; set; }
    public bool? Q4 { get; set; }
    public bool? Q5 { get; set; }
    public bool? Q6 { get; set; }
    public string? ComentarioQ1 { get; set; }
    public string? ComentarioQ2 { get; set; }
    public string? ComentarioQ3 { get; set; }
    public string? ComentarioQ4 { get; set; }
    public string? ComentarioQ5 { get; set; }
    public string? ComentarioQ6 { get; set; }

    // Criticidad (solo errores sin protección)
    public string? Probabilidad { get; set; }
    public string? Severidad { get; set; }
    public string? Criticidad { get; set; }
}
