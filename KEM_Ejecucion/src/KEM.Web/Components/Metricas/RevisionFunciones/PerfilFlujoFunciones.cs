namespace KEM.Web.Components.Metricas.RevisionFunciones;

/// <summary>
/// Textos de interfaz del procedimiento compartido, por métrica. Fuente: HTML/JS de L_M1 (ULe-1-G) y AR_M1 (UAp-1-G).
/// En UAp-1-G se sustituye «escenario de uso» por «función» (adaptación metodológica aprobada A-01); los textos
/// originales y su versión adaptada se registran en docs/TRAZABILIDAD.md. Los textos marcados «KEM inc. 3» son nuevos
/// (extracción simulada, precarga, fórmula confirmada) y no sustituyen ningún texto del prototipo.
/// </summary>
public sealed record PerfilFlujoFunciones
{
    public required string Subcaracteristica { get; init; }
    public required string[] Pasos { get; init; }
    // Etapa 1 · Preparar
    public required string EtiquetaDocumento { get; init; }
    public required string AyudaDocumento { get; init; }
    public required string AdjuntarDocumento { get; init; }
    public required string CambiarDocumento { get; init; }
    public string? ConfirmacionDocumento { get; init; }
    /// <summary>Solo métricas con documentación por enlace web (ULe-1-G): botón que abre el repositorio en otra pestaña.</summary>
    public string? ConsultarDocumentacion { get; init; }
    public required string EtiquetaInventario { get; init; }
    public required string AyudaInventario { get; init; }
    public required string EjemploInventario { get; init; }
    public required string EtiquetaReferencia { get; init; }
    // Etapa 2 · Verificar
    public required string DescripcionVerificacion { get; init; }
    public required string ColumnaVerificacion { get; init; }
    public required string PreguntaVerificacion { get; init; } // {0} = función
    public required string SiguienteVerificacion { get; init; }
    // Etapa 3 · Revisar
    public required string DocumentoNoAdjunto { get; init; }
    public required string CargandoDocumento { get; init; }
    public required string IrAdjuntar { get; init; }
    public required string PreguntaRevision { get; init; }
    public required string AyudaRevision { get; init; }
    public required string OpcionDocumentada { get; init; }
    public required string OpcionNoDocumentada { get; init; }
    /// <summary>Solo ULe-1-G: tercera respuesta (excluye la función de B).</summary>
    public string? OpcionNoNecesaria { get; init; }
    // Inventario preconfigurado (archivo en datos-demostracion/inventarios; sin SRS ni IA).
    public required string TituloPrecarga { get; init; }
    public required string BotonPrecarga { get; init; }
    public required string AyudaPrecarga { get; init; }
    public required string SinFuncionesRevision { get; init; }
    public required string TituloVisor { get; init; }
    // Etapa 4 · Resultado
    public required string EtiquetaResultado { get; init; }
    public required string EtiquetaB { get; init; }
    public required string EtiquetaA { get; init; }
    public required string NotaFormula { get; init; }
    public required string ColumnaRevisionResultado { get; init; }
    public required string SinFuncionesResultado { get; init; }

    public static PerfilFlujoFunciones CompletitudOrientacionUsuario { get; } = new()
    {
        Subcaracteristica = "Capacidad de aprendizaje",
        Pasos = ["Preparar evaluación", "Verificar funciones", "Revisar documentación", "Resultado"],
        EtiquetaDocumento = "Documentación de usuario",
        AyudaDocumento = "Manual de usuario, guía de uso o ayuda del sistema. Formatos: PDF, Word (.docx), TXT o Markdown.",
        AdjuntarDocumento = "Adjuntar documentación",
        CambiarDocumento = "Cambiar documento",
        EtiquetaInventario = "Lista de funciones",
        AyudaInventario = "Pega una función del sistema por línea, aunque no aparezca en la documentación.",
        EjemploInventario = "Registrar una venta con factura\nConsultar ventas registradas",
        EtiquetaReferencia = "Referencia de la función (opcional)",
        DescripcionVerificacion = "Marca si cada función está disponible en el sistema.",
        ColumnaVerificacion = "¿Está implementada?",
        PreguntaVerificacion = "¿Está implementada la función {0}?",
        SiguienteVerificacion = "Revisar documentación",
        DocumentoNoAdjunto = "Puedes adjuntar el manual o una guía de uso.",
        ConsultarDocumentacion = "Consultar documentación",
        CargandoDocumento = "Cargando documentación…",
        IrAdjuntar = "Ir a adjuntar documentación",
        PreguntaRevision = "¿La función se encuentra documentada?",
        AyudaRevision = "Comprueba si el manual o la ayuda explican cómo usarla.",
        OpcionDocumentada = "Se encuentra documentada",
        OpcionNoDocumentada = "No se encuentra documentada, pero debería estarlo",
        OpcionNoNecesaria = "No se encuentra documentada y no necesita estarlo",
        TituloPrecarga = "Funciones preconfiguradas · SIGES – Gestión Comercial",
        BotonPrecarga = "Cargar funciones del SRS",
        AyudaPrecarga = "Inventario preconfigurado a partir del SRS de referencia y del alcance; no es una extracción automática. La revisión se hace frente al manual de usuario.",
        SinFuncionesRevision = "No hay funciones implementadas para revisar.",
        TituloVisor = "Visor de documentación",
        EtiquetaResultado = "Completitud de la documentación",
        EtiquetaB = "Funciones que requieren documentación",
        EtiquetaA = "Funciones documentadas con suficiente detalle",
        // KEM inc. 3: fórmula y variables confirmadas por la autora (ISO/IEC 25023:2016).
        NotaFormula = "X = A/B · A: funciones descritas suficientemente en la documentación de usuario y/o mecanismos de ayuda; B: funciones implementadas que requieren ser documentadas.",
        ColumnaRevisionResultado = "Estado de la documentación",
        SinFuncionesResultado = "No hay funciones implementadas para evaluar."
    };

    public static PerfilFlujoFunciones CompletitudDescripcion { get; } = new()
    {
        Subcaracteristica = "Reconocimiento de la adecuación",
        Pasos = ["Preparar evaluación", "Verificar funciones", "Revisar SRS", "Resultado"],
        EtiquetaDocumento = "SRS · Especificación de requisitos de software",
        AyudaDocumento = "Adjunta exclusivamente el SRS del sistema. Formatos: PDF, Word (.docx), TXT o Markdown. No se admite el manual de usuario ni otras guías. Si cambias el SRS, se reiniciarán las respuestas de la revisión.",
        AdjuntarDocumento = "Adjuntar SRS",
        CambiarDocumento = "Cambiar SRS",
        ConfirmacionDocumento = "Confirmo que el archivo adjunto es el SRS del sistema evaluado.",
        EtiquetaInventario = "Lista de funciones",
        AyudaInventario = "Pega una función por línea, incluidas las que existen en el sistema pero no aparecen en el SRS.",
        EjemploInventario = "Registrar una venta con factura\nConsultar ventas registradas",
        EtiquetaReferencia = "Referencia de la función en el SRS (opcional)",
        DescripcionVerificacion = "Confirma si cada función puede realizarse en el sistema. Solo las existentes se incluyen en la evaluación.",
        ColumnaVerificacion = "¿Existe en el sistema?",
        PreguntaVerificacion = "¿Existe en el sistema la función {0}?",
        SiguienteVerificacion = "Revisar SRS",
        DocumentoNoAdjunto = "Debes adjuntar el SRS para continuar.",
        CargandoDocumento = "Cargando SRS…",
        IrAdjuntar = "Ir a adjuntar SRS",
        PreguntaRevision = "¿La función está descrita en el SRS?",
        AyudaRevision = "Comprueba si el SRS permite identificar el propósito de la función, qué puede hacer el usuario y el resultado esperado. Una mención aislada del nombre no basta.",
        OpcionDocumentada = "Está descrita en el SRS",
        OpcionNoDocumentada = "No está descrita en el SRS, pero debería estarlo",
        TituloPrecarga = "Funciones candidatas · SIGES – Gestión Comercial",
        BotonPrecarga = "Cargar funciones del SRS",
        AyudaPrecarga = "Inventario preconfigurado, independiente de ULe-1-G; no es una extracción automática. Si no adjuntas otro documento, se usa el SRS de referencia y la revisión se hace únicamente frente a él.",
        SinFuncionesRevision = "No hay funciones existentes para revisar.",
        TituloVisor = "Visor del SRS",
        EtiquetaResultado = "Completitud de la descripción",
        EtiquetaB = "B · Funciones existentes",
        EtiquetaA = "A · Funciones descritas en el SRS",
        NotaFormula = "X = A/B · El porcentaje expresa la proporción de funciones descritas en el SRS dentro del alcance evaluado.",
        ColumnaRevisionResultado = "Descripción en el SRS",
        SinFuncionesResultado = "No hay funciones existentes para evaluar. El resultado no aplica."
    };
}
