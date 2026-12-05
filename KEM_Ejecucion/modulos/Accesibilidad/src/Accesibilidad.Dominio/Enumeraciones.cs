namespace Accesibilidad.Dominio;

/// <summary>Perfiles de discapacidad del modelo (Ficha › "Identificación" › Perfiles evaluados).</summary>
public enum PerfilDiscapacidad
{
    Visual,
    Fisica,
    AuditivaHabla,
    Cognitiva,
}

/// <summary>
/// Niveles de conformidad WCAG 2.2. Los valores numéricos son ordinales: A &lt; AA &lt; AAA,
/// lo que permite expresar el rango acumulativo de D4 como <c>criterio.Nivel &lt;= NivelObjetivo</c>.
/// </summary>
public enum NivelWcag
{
    A = 1,
    AA = 2,
    AAA = 3,
}

/// <summary>Valor de la respuesta a un par (función, criterio). D3.</summary>
public enum ValorRespuesta
{
    Pendiente,
    Cumple,
    NoCumple,
    NoAplica,
}

/// <summary>Estado de una función en la validación del evaluador (Ficha › "Pasos del flujo", paso 3).</summary>
public enum EstadoFuncion
{
    Propuesta,
    Confirmada,
    Editada,
    Agregada,
    Descartada,
}

/// <summary>Rango de accesibilidad (Ficha › "Clasificación por nivel WCAG"; regla operativa en D7).</summary>
public enum RangoAccesibilidad
{
    Basico,
    Medio,
    Alto,
    MuyAlto,

    /// <summary>
    /// D7 (confirmada): B_L(d) = 0, es decir, ninguna función tiene criterios verificados (Cumple/NoCumple) para d.
    /// No es un rango cumplido, no recibe el rango máximo y el perfil no entra en el promedio de X21.
    /// </summary>
    SinDatos,
}

/// <summary>
/// Procedencia de los datos de funciones e idiomas (Ficha › "Pasos del flujo", paso 2).
/// Las entidades siguen guardando el origen como texto ("Manual", "ImportadoJson"); este enum nombra los
/// valores y agrega ExtraidoDeDocumento, que identifica una propuesta generada por el extractor LLM.
/// </summary>
public enum FuenteDatos
{
    Manual,
    ImportadoJson,
    ExtraidoDeDocumento,
}

/// <summary>
/// Estado de un nivel WCAG para un perfil (salida por nivel de /resultados y /reporte). Solo expone D7; no la cambia.
/// </summary>
public enum EstadoNivel
{
    /// <summary>Hay al menos un Cumple o NoCumple en el nivel y ningún NoCumple (NoAplica cuenta como cumplido).</summary>
    Cumple,

    /// <summary>Al menos un par (f,c) del nivel y perfil tiene NoCumple.</summary>
    NoCumple,

    /// <summary>Ningún par del nivel y perfil tiene Cumple ni NoCumple.</summary>
    SinDatos,
}
