namespace ErrorProtectionEval.Models;

public class Evaluacion
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Version { get; set; }
    public string? DocumentoFuente { get; set; }
    public string? Evaluador { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.Now;

    /// <summary>"en_progreso" | "fase_a" | "fase_b" | "completada"</summary>
    public string Estado { get; set; } = "en_progreso";

    public double? PromedioGeneral { get; set; }
    /// <summary>"Bajo" | "Medio" | "Alto" | "Muy alto"</summary>
    public string? NivelProteccion { get; set; }
    public double? UEp1G { get; set; }
    public double? UEp2S { get; set; }
    public double? UEp3S { get; set; }

    public List<Paso> Pasos { get; set; } = new();
    public List<ErrorItem> Errores { get; set; } = new();
}
