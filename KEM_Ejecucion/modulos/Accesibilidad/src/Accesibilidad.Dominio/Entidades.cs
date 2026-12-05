namespace Accesibilidad.Dominio;

/// <summary>Evaluación de un sistema (Ficha › "Identificación").</summary>
public sealed class Evaluacion
{
    public Guid Id { get; set; }
    public string Sistema { get; set; } = string.Empty;
    public string UrlAmbiente { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public string Evaluador { get; set; } = string.Empty;
    public string DocumentoOrigen { get; set; } = string.Empty;

    /// <summary>D4: obligatorio; define el rango acumulativo de criterios que se piden y se cuentan.</summary>
    public NivelWcag NivelObjetivo { get; set; }

    /// <summary>
    /// Etiqueta de negocio elegida al crear la evaluación (MuyAlto, Alto, Medio o Basico). Es lo que el evaluador
    /// esperaba; NivelObjetivo es lo que se evalúa. Medio y Basico evalúan ambos A.
    /// </summary>
    public string ObjetivoDeclarado { get; set; } = "Medio";

    /// <summary>Usuario del ambiente de prueba (opcional), para las herramientas automatizadas.</summary>
    public string? UsuarioAmbientePrueba { get; set; }

    /// <summary>Contraseña del ambiente de prueba cifrada con Data Protection. Nunca se guarda en claro.</summary>
    public string? ContrasenaAmbientePruebaCifrada { get; set; }

    public List<PerfilDiscapacidad> PerfilesEvaluados { get; set; } = new();
    public List<Funcion> Funciones { get; set; } = new();
    public List<IdiomaEvaluado> Idiomas { get; set; } = new();
    public List<Respuesta> Respuestas { get; set; } = new();

    /// <summary>
    /// F en la sección 8: solo las funciones confirmadas por el evaluador (Confirmada, o Editada de versiones
    /// anteriores, que era una confirmación con cambios). Propuesta, Agregada y Descartada no generan pares ni cuentan;
    /// sus respuestas guardadas se conservan y vuelven a contar si la función se confirma.
    /// </summary>
    public IEnumerable<Funcion> FuncionesEvaluables => Funciones.Where(f => f.Confirmada);

    /// <summary>
    /// Valor del par (función, criterio). Un par sin respuesta registrada vale Pendiente (D3: valor inicial).
    /// </summary>
    public ValorRespuesta ValorDe(string funcionId, string criterioId) =>
        Respuestas.FirstOrDefault(r => r.FuncionId == funcionId && r.CriterioId == criterioId)?.Valor
        ?? ValorRespuesta.Pendiente;
}

/// <summary>Unidad evaluada (D1): una acción del sistema, p. ej. "Iniciar sesión".</summary>
public sealed class Funcion
{
    /// <summary>Identificador dentro de la evaluación, p. ej. "F-01".</summary>
    public string Id { get; set; } = string.Empty;
    public Guid EvaluacionId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    /// <summary>
    /// Página del SRS donde aparece la función. Opcional: solo la trae el contrato JSON de /importar (sección 7); el
    /// alta manual y el extractor LLM la dejan en null.
    /// </summary>
    public string? PaginaFuente { get; set; }
    public EstadoFuncion Estado { get; set; } = EstadoFuncion.Propuesta;

    /// <summary>Confirmada por el evaluador: entra en la matriz y en el cálculo (F, sección 8).</summary>
    public bool Confirmada => Estado is EstadoFuncion.Confirmada or EstadoFuncion.Editada;

    /// <summary>Última edición de nombre o descripción (UTC); null si nunca se editó.</summary>
    public DateTime? FechaUltimaEdicion { get; set; }

    /// <summary>Procedencia: "ImportadoJson" (contrato de la sección 7) o "Manual".</summary>
    public string Origen { get; set; } = string.Empty;
}

/// <summary>Respuesta única por (EvaluacionId, FuncionId, CriterioId) (D2).</summary>
public sealed class Respuesta
{
    public Guid EvaluacionId { get; set; }
    public string FuncionId { get; set; } = string.Empty;
    public string CriterioId { get; set; } = string.Empty;
    public ValorRespuesta Valor { get; set; } = ValorRespuesta.Pendiente;
    public string? Observacion { get; set; }

    /// <summary>Ruta relativa o URL http(s) de la evidencia (Ficha › "Registro de criterios y evidencia").</summary>
    public string? RutaEvidencia { get; set; }

    public DateTime FechaRegistro { get; set; }
}

/// <summary>Idioma requerido o implementado (insumo de X22, UAc-2-S).</summary>
public sealed class IdiomaEvaluado
{
    public Guid EvaluacionId { get; set; }

    /// <summary>Código de idioma, p. ej. "es" o "en".</summary>
    public string Codigo { get; set; } = string.Empty;
    public bool Requerido { get; set; }
    public bool Implementado { get; set; }

    /// <summary>"Manual" por ahora; "ImportadoJson" si vino del contrato de la sección 7.</summary>
    public string Fuente { get; set; } = "Manual";
}
