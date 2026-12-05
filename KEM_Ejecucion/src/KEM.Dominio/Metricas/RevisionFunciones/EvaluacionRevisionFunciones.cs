using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using KEM.Dominio.Calculo;

namespace KEM.Dominio.Metricas.RevisionFunciones;

/// <summary>Origen de una función del inventario (trazabilidad de los datos de demostración).</summary>
public enum OrigenFuncion
{
    /// <summary>Pegada o editada por el evaluador (mecanismo de importación de los prototipos).</summary>
    Manual,
    /// <summary>Extracción simulada desde el SRS (ULe-1-G; sustituible por el extractor definitivo).</summary>
    ExtraccionSimulada,
    /// <summary>Inventario de demostración precargado desde datos configurables.</summary>
    Precarga
}

/// <summary>Respuesta de la revisión documental de una función (prototipos: <c>documented</c> / <c>missing</c>).</summary>
public enum RevisionFuncion
{
    SinRevisar,
    /// <summary>L_M1: «Se encuentra documentada» · AR_M1: «Está descrito en el SRS».</summary>
    Documentada,
    /// <summary>L_M1: «No se encuentra documentada, pero debería estarlo» · AR_M1: «No está descrito en el SRS, pero debería estarlo».</summary>
    NoDocumentada,
    /// <summary>
    /// Solo ULe-1-G: «No se encuentra documentada y no necesita estarlo». La función queda fuera de B (y de A).
    /// Se persiste como texto «NoNecesaria» (cabe en la columna existente; no requiere migración).
    /// </summary>
    NoNecesaria
}

/// <summary>
/// Reglas que diferencian los procedimientos de L_M1 (ULe-1-G) y AR_M1 (UAp-1-G), tomadas del JavaScript de cada
/// prototipo. El flujo común (inventario → verificación → revisión → resultado) es idéntico en ambos.
/// </summary>
public sealed record ReglasRevisionFunciones(
    // AR_M1 srsReady(): sin SRS adjunto y confirmado no se puede importar ni pasar de la etapa 1.
    bool RequiereDocumentoConfirmado,
    // AR_M1 loadManual(): al cambiar el SRS se borran revisiones y observaciones y se vuelve a la etapa 1.
    bool ReiniciaRevisionAlCambiarDocumento,
    // AR_M1: «El SRS no contiene texto legible.» → el documento se rechaza.
    bool ExigeTextoLegible,
    // ULe-1-G (corrección del inc. 3): la documentación de usuario puede ser un repositorio web en lugar de un archivo.
    bool PermiteEnlaceWeb = false,
    // ULe-1-G (corrección de la autora): tercera respuesta «no necesita estar documentada», excluida de B.
    bool PermiteNoNecesaria = false)
{
    /// <summary>L_M1 · ULe-1-G: documentación de usuario opcional (archivo o enlace web); cambiarla no reinicia la revisión.</summary>
    public static ReglasRevisionFunciones CompletitudOrientacionUsuario { get; } = new(false, false, false, PermiteEnlaceWeb: true, PermiteNoNecesaria: true);

    /// <summary>AR_M1 · UAp-1-G: SRS obligatorio y confirmado; cambiarlo reinicia la revisión; debe tener texto.</summary>
    public static ReglasRevisionFunciones CompletitudDescripcion { get; } = new(true, true, true);
}

/// <summary>Función del inventario evaluado (entidad del agregado).</summary>
public sealed class FuncionInventario
{
    public const int LongitudMaximaNombre = 250;
    public const int LongitudMaximaReferencia = 250;
    public const int LongitudMaximaObservacion = 3000;

    public Guid Id { get; }
    public string Nombre { get; internal set; }
    public string Referencia { get; internal set; }
    public OrigenFuncion Origen { get; }
    /// <summary>null = sin verificar; true = implementada / existe en el sistema; false = no.</summary>
    public bool? Implementada { get; internal set; }
    public RevisionFuncion Revision { get; internal set; }
    public string Observacion { get; internal set; }

    internal FuncionInventario(Guid id, string nombre, string referencia, OrigenFuncion origen,
        bool? implementada = null, RevisionFuncion revision = RevisionFuncion.SinRevisar, string observacion = "")
    {
        Id = id;
        Nombre = nombre;
        Referencia = referencia;
        Origen = origen;
        Implementada = implementada;
        Revision = revision;
        Observacion = observacion;
    }

    public static FuncionInventario Rehidratar(Guid id, string nombre, string referencia, OrigenFuncion origen,
        bool? implementada, RevisionFuncion revision, string observacion) =>
        new(id, nombre, referencia, origen, implementada, revision, observacion);

    public bool Revisada => Revision != RevisionFuncion.SinRevisar;
}

/// <summary>Documento de referencia vinculado a la evaluación (documentación de usuario o SRS).</summary>
public sealed record DocumentoVinculado(Guid Id, string Nombre);

/// <summary>Cómo se consulta la documentación de referencia de la métrica.</summary>
public enum ModalidadDocumentacion
{
    /// <summary>Documento adjunto (PDF, DOCX, TXT, MD) que se abre en el visor de KEM.</summary>
    ArchivoAdjunto,
    /// <summary>Repositorio web que el evaluador consulta en una pestaña nueva (KEM no descarga su contenido).</summary>
    EnlaceWeb
}

/// <summary>
/// Documentación de usuario publicada en la web (ULe-1-G). Solo se admiten URL absolutas http/https: el valor se
/// muestra como enlace y nunca se descarga, interpreta ni envía a terceros.
/// </summary>
public sealed record EnlaceDocumentacion
{
    public const int LongitudMaximaNombre = 200;
    public const int LongitudMaximaUrl = 2000;

    public string Nombre { get; }
    public string Url { get; }

    private EnlaceDocumentacion(string nombre, string url) { Nombre = nombre; Url = url; }

    public static EnlaceDocumentacion Crear(string? nombre, string? url)
    {
        var n = (nombre ?? "").Trim();
        var u = (url ?? "").Trim();
        if (n.Length == 0) throw new ErrorDominio("Escribe el nombre de la documentación de usuario.");
        if (n.Length > LongitudMaximaNombre)
            throw new ErrorDominio($"El nombre de la documentación admite hasta {LongitudMaximaNombre} caracteres.");
        if (u.Length == 0) throw new ErrorDominio("Escribe la URL de la documentación de usuario.");
        if (u.Length > LongitudMaximaUrl) throw new ErrorDominio($"La URL admite hasta {LongitudMaximaUrl} caracteres.");
        if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) || u.Any(char.IsControl) || u.Any(char.IsWhiteSpace))
            throw new ErrorDominio("Escribe una URL válida que empiece por http:// o https://.");
        return new EnlaceDocumentacion(n, u);
    }
}

/// <summary>
/// Agregado del procedimiento compartido por ULe-1-G (L_M1) y UAp-1-G (AR_M1): inventario de funciones,
/// verificación, revisión documental individual y cálculo X = A/B. Las diferencias metodológicas se expresan con
/// <see cref="ReglasRevisionFunciones"/>; los textos de cada métrica viven en la interfaz y en el catálogo.
/// </summary>
public sealed partial class EvaluacionRevisionFunciones
{
    public const int PasoPreparar = 0;
    public const int PasoVerificar = 1;
    public const int PasoRevisar = 2;
    public const int PasoResultado = 3;
    public const int MaximoFunciones = 500;

    private readonly List<FuncionInventario> _funciones = [];

    public Guid EjecucionId { get; }
    public string MetricaId { get; }
    public ReglasRevisionFunciones Reglas { get; }
    public IReadOnlyList<FuncionInventario> Funciones => _funciones;
    public DocumentoVinculado? Documento { get; private set; }
    /// <summary>Modalidad elegida; nula mientras el evaluador no elija (se propone la configurada para la demostración).</summary>
    public ModalidadDocumentacion? Modalidad { get; private set; }
    /// <summary>Repositorio web de la documentación (solo con <see cref="ReglasRevisionFunciones.PermiteEnlaceWeb"/>).</summary>
    public EnlaceDocumentacion? Enlace { get; private set; }
    /// <summary>Modalidad vigente: la elegida o, por defecto, archivo adjunto.</summary>
    public ModalidadDocumentacion ModalidadVigente => Modalidad ?? ModalidadDocumentacion.ArchivoAdjunto;
    public bool DocumentoConfirmado { get; private set; }
    /// <summary>SRS adjuntado para la extracción (simulada) del inventario inicial de ULe-1-G.</summary>
    public DocumentoVinculado? SrsExtraccion { get; private set; }
    /// <summary>Etiqueta del inventario de demostración utilizado (aviso visible, p. ej. «sintético»).</summary>
    public string? EtiquetaDemostracion { get; private set; }
    public int Paso { get; private set; }
    public int IndiceRevision { get; private set; }
    public bool IndicacionesVistas { get; private set; }
    public DateTimeOffset ActualizadaEn { get; private set; }

    public EvaluacionRevisionFunciones(Guid ejecucionId, string metricaId, ReglasRevisionFunciones reglas, DateTimeOffset ahora)
    {
        if (ejecucionId == Guid.Empty) throw new ErrorDominio("El identificador de la ejecución no es válido.");
        if (string.IsNullOrWhiteSpace(metricaId)) throw new ErrorDominio("La métrica no es válida.");
        EjecucionId = ejecucionId;
        MetricaId = metricaId;
        Reglas = reglas ?? throw new ArgumentNullException(nameof(reglas));
        ActualizadaEn = ahora;
    }

    public static EvaluacionRevisionFunciones Rehidratar(Guid ejecucionId, string metricaId, ReglasRevisionFunciones reglas,
        IEnumerable<FuncionInventario> funciones, DocumentoVinculado? documento, bool documentoConfirmado,
        DocumentoVinculado? srsExtraccion, string? etiquetaDemostracion, int paso, int indiceRevision,
        bool indicacionesVistas, DateTimeOffset actualizadaEn,
        ModalidadDocumentacion? modalidad = null, EnlaceDocumentacion? enlace = null)
    {
        var e = new EvaluacionRevisionFunciones(ejecucionId, metricaId, reglas, actualizadaEn)
        {
            Documento = documento,
            DocumentoConfirmado = documentoConfirmado,
            SrsExtraccion = srsExtraccion,
            EtiquetaDemostracion = etiquetaDemostracion,
            Paso = Math.Clamp(paso, PasoPreparar, PasoResultado),
            IndiceRevision = Math.Max(0, indiceRevision),
            IndicacionesVistas = indicacionesVistas,
            Modalidad = reglas.PermiteEnlaceWeb ? modalidad : null,
            Enlace = reglas.PermiteEnlaceWeb ? enlace : null
        };
        if (e.Modalidad == ModalidadDocumentacion.EnlaceWeb && e.Enlace is null) e.Modalidad = null;
        e._funciones.AddRange(funciones);
        return e;
    }

    // ───────────── Consultas (prototipos: implemented(), verified(), reviewed(), allowed()) ─────────────

    public IReadOnlyList<FuncionInventario> Implementadas => _funciones.Where(f => f.Implementada == true).ToList();
    public int Verificadas => _funciones.Count(f => f.Implementada is not null);
    public int Revisadas => _funciones.Count(f => f.Implementada == true && f.Revisada);

    /// <summary>AR_M1 srsReady(): documento adjunto y confirmado. Sin la regla, siempre listo.</summary>
    public bool DocumentoListo => !Reglas.RequiereDocumentoConfirmado || (Documento is not null && DocumentoConfirmado);

    public bool TieneDatos => _funciones.Count > 0 || Documento is not null || SrsExtraccion is not null;

    public bool Permitido(int paso)
    {
        if (paso == PasoPreparar) return true;
        if (paso is < PasoPreparar or > PasoResultado || !DocumentoListo || _funciones.Count == 0) return false;
        if (paso == PasoVerificar) return true;
        var todasVerificadas = Verificadas == _funciones.Count;
        return todasVerificadas && (paso < PasoResultado || Revisadas == Implementadas.Count);
    }

    /// <summary>Procedimiento terminado: todas las funciones verificadas y todas las implementadas revisadas.</summary>
    public bool Completa => Permitido(PasoResultado);

    /// <summary>
    /// X = A/B. A: implementadas/existentes revisadas como documentadas; B: implementadas/existentes, excepto las que
    /// (ULe-1-G) no necesitan estar documentadas. Si B = 0 se mantiene la regla «No aplica».
    /// </summary>
    public ResultadoProporcion Resultado()
    {
        var consideradas = Implementadas.Where(f => f.Revision != RevisionFuncion.NoNecesaria).ToList();
        return ResultadoProporcion.Calcular(consideradas.Count(f => f.Revision == RevisionFuncion.Documentada), consideradas.Count);
    }

    /// <summary>Funciones implementadas excluidas de B por no necesitar documentación (ULe-1-G).</summary>
    public int NoNecesarias => Implementadas.Count(f => f.Revision == RevisionFuncion.NoNecesaria);

    // ───────────── Inventario ─────────────

    /// <summary>
    /// Importa una lista pegada (una función por línea). Como en los prototipos: elimina viñetas y numeración,
    /// ignora líneas vacías, limita a 250 caracteres y omite duplicados (sin distinguir mayúsculas, tildes ni espacios).
    /// </summary>
    public int ImportarLista(string? texto, OrigenFuncion origen, Func<Guid> nuevoId, DateTimeOffset ahora)
    {
        ExigirDocumentoListo();
        var nombres = (texto ?? "")
            .Split('\n')
            .Select(l => Vineta().Replace(l.Trim(), "").Trim())
            .Where(l => l.Length > 0)
            .ToList();
        if (nombres.Count == 0) throw new ErrorDominio("Pega al menos una función.");
        return Agregar(nombres.Select(n => (n, "")), origen, nuevoId, ahora);
    }

    /// <summary>Agrega funciones de una fuente configurada (extracción simulada o precarga de demostración).</summary>
    public int AgregarFunciones(IEnumerable<(string Nombre, string? Referencia)> funciones, OrigenFuncion origen,
        string? etiquetaDemostracion, Func<Guid> nuevoId, DateTimeOffset ahora)
    {
        ExigirDocumentoListo();
        var lista = funciones.Select(f => (f.Nombre?.Trim() ?? "", f.Referencia?.Trim() ?? "")).Where(f => f.Item1.Length > 0).ToList();
        if (lista.Count == 0) throw new ErrorDominio("El inventario de demostración no contiene funciones.");
        var agregadas = Agregar(lista, origen, nuevoId, ahora);
        if (!string.IsNullOrWhiteSpace(etiquetaDemostracion)) EtiquetaDemostracion = etiquetaDemostracion.Trim();
        return agregadas;
    }

    private int Agregar(IEnumerable<(string Nombre, string Referencia)> funciones, OrigenFuncion origen, Func<Guid> nuevoId, DateTimeOffset ahora)
    {
        var lista = funciones.ToList();
        if (lista.Any(f => f.Nombre.Length > FuncionInventario.LongitudMaximaNombre))
            throw new ErrorDominio($"Escribe un nombre de hasta {FuncionInventario.LongitudMaximaNombre} caracteres por línea.");
        if (lista.Any(f => f.Referencia.Length > FuncionInventario.LongitudMaximaReferencia))
            throw new ErrorDominio($"La referencia no puede superar {FuncionInventario.LongitudMaximaReferencia} caracteres.");

        var vistas = _funciones.Select(f => ClaveNombre(f.Nombre)).ToHashSet(StringComparer.Ordinal);
        var nuevas = new List<FuncionInventario>();
        foreach (var (nombre, referencia) in lista)
        {
            if (!vistas.Add(ClaveNombre(nombre))) continue;
            nuevas.Add(new FuncionInventario(nuevoId(), nombre, referencia, origen));
        }
        if (_funciones.Count + nuevas.Count > MaximoFunciones)
            throw new ErrorDominio($"El inventario no puede superar {MaximoFunciones} funciones.");
        _funciones.AddRange(nuevas);
        ActualizadaEn = ahora;
        return nuevas.Count;
    }

    /// <summary>
    /// Edita nombre y referencia. Si cambia el nombre (comparado sin tildes ni mayúsculas), se reinician la verificación,
    /// la revisión y la observación, como en los prototipos.
    /// </summary>
    public void EditarFuncion(Guid id, string? nombre, string? referencia, DateTimeOffset ahora)
    {
        var f = Funcion(id);
        var n = nombre?.Trim() ?? "";
        if (n.Length == 0) throw new ErrorDominio("Escribe el nombre de la función.");
        if (_funciones.Any(x => x != f && ClaveNombre(x.Nombre) == ClaveNombre(n)))
            throw new ErrorDominio("Esta función ya está en el inventario.");
        var r = referencia?.Trim() ?? "";
        if (n.Length > FuncionInventario.LongitudMaximaNombre || r.Length > FuncionInventario.LongitudMaximaReferencia)
            throw new ErrorDominio($"El nombre y la referencia admiten hasta {FuncionInventario.LongitudMaximaNombre} caracteres.");
        if (ClaveNombre(n) != ClaveNombre(f.Nombre))
        {
            f.Implementada = null;
            f.Revision = RevisionFuncion.SinRevisar;
            f.Observacion = "";
        }
        f.Nombre = n;
        f.Referencia = r;
        ActualizadaEn = ahora;
    }

    public void QuitarFuncion(Guid id, DateTimeOffset ahora)
    {
        _funciones.Remove(Funcion(id));
        if (_funciones.Count == 0) EtiquetaDemostracion = null;
        ActualizadaEn = ahora;
    }

    // ───────────── Verificación y revisión ─────────────

    public void MarcarImplementacion(Guid id, bool implementada, DateTimeOffset ahora)
    {
        Funcion(id).Implementada = implementada;
        ActualizadaEn = ahora;
    }

    /// <summary>Registra la respuesta de revisión y, opcionalmente, la observación de una función implementada.</summary>
    public void Revisar(Guid id, RevisionFuncion? revision, string? observacion, DateTimeOffset ahora)
    {
        var f = Funcion(id);
        if (f.Implementada != true)
            throw new ErrorDominio("Solo se revisan las funciones confirmadas en la verificación.");
        if (!Permitido(PasoRevisar))
            throw new ErrorDominio("Completa la verificación de todas las funciones antes de revisar la documentación.");
        if (observacion is not null)
        {
            if (observacion.Length > FuncionInventario.LongitudMaximaObservacion)
                throw new ErrorDominio($"La observación no puede superar {FuncionInventario.LongitudMaximaObservacion} caracteres.");
            f.Observacion = observacion;
        }
        if (revision is { } r)
        {
            if (!Enum.IsDefined(r) || (r == RevisionFuncion.NoNecesaria && !Reglas.PermiteNoNecesaria))
                throw new ErrorDominio("Selecciona una respuesta válida.");
            f.Revision = r;
        }
        ActualizadaEn = ahora;
    }

    // ───────────── Documento de referencia ─────────────

    /// <summary>
    /// Vincula un nuevo documento y devuelve el anterior (para eliminar su evidencia). Con la regla de AR_M1, el cambio
    /// de SRS reinicia revisiones y observaciones, anula la confirmación y vuelve a la etapa de preparación.
    /// </summary>
    public DocumentoVinculado? VincularDocumento(DocumentoVinculado documento, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(documento);
        var anterior = Documento;
        if (Reglas.RequiereDocumentoConfirmado) DocumentoConfirmado = false;
        if (Reglas.ReiniciaRevisionAlCambiarDocumento && anterior is not null)
        {
            foreach (var f in _funciones)
            {
                f.Revision = RevisionFuncion.SinRevisar;
                f.Observacion = "";
            }
            Paso = PasoPreparar;
        }
        Documento = documento;
        ActualizadaEn = ahora;
        return anterior;
    }

    public void ConfirmarDocumento(bool confirmado, DateTimeOffset ahora)
    {
        if (Documento is null) throw new ErrorDominio("Adjunta el documento antes de confirmarlo.");
        DocumentoConfirmado = confirmado;
        if (!DocumentoListo && Paso > PasoPreparar) Paso = PasoPreparar;
        ActualizadaEn = ahora;
    }

    /// <summary>Vincula el SRS usado para la extracción (simulada) del inventario inicial; devuelve el anterior.</summary>
    public DocumentoVinculado? VincularSrsExtraccion(DocumentoVinculado documento, DateTimeOffset ahora)
    {
        var anterior = SrsExtraccion;
        SrsExtraccion = documento ?? throw new ArgumentNullException(nameof(documento));
        ActualizadaEn = ahora;
        return anterior;
    }

    // ───────────── Documentación por enlace web (ULe-1-G) ─────────────

    /// <summary>
    /// Usa un repositorio web como documentación de usuario. No exige archivo adjunto ni reinicia la revisión; el
    /// archivo adjunto que hubiera se conserva por si el evaluador vuelve a esa modalidad.
    /// </summary>
    public void UsarEnlaceWeb(EnlaceDocumentacion enlace, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(enlace);
        if (!Reglas.PermiteEnlaceWeb) throw new ErrorDominio("Esta métrica no admite documentación mediante enlace web.");
        Enlace = enlace;
        Modalidad = ModalidadDocumentacion.EnlaceWeb;
        ActualizadaEn = ahora;
    }

    /// <summary>Vuelve a la modalidad de archivo adjunto (el enlace se conserva para poder volver a usarlo).</summary>
    public void UsarArchivoAdjunto(DateTimeOffset ahora)
    {
        if (!Reglas.PermiteEnlaceWeb) return; // UAp-1-G: siempre archivo (SRS)
        Modalidad = ModalidadDocumentacion.ArchivoAdjunto;
        ActualizadaEn = ahora;
    }

    /// <summary>
    /// Propone la documentación configurada (p. ej. el repositorio de SIGES) solo si el evaluador aún no eligió
    /// modalidad. No cuenta como dato de la evaluación (no cambia el estado de la métrica).
    /// </summary>
    public bool ProponerEnlaceConfigurado(EnlaceDocumentacion? enlace)
    {
        if (!Reglas.PermiteEnlaceWeb || Modalidad is not null || enlace is null) return false;
        Enlace = enlace;
        Modalidad = ModalidadDocumentacion.EnlaceWeb;
        return true;
    }

    // ───────────── Navegación interna ─────────────

    /// <summary>Navega a una etapa; si no está permitida, cae en la última permitida (prototipos: navigate()).</summary>
    public void Navegar(int paso, int? indiceRevision, DateTimeOffset ahora)
    {
        if (!Permitido(paso)) paso = Permitido(PasoRevisar) ? PasoRevisar : Permitido(PasoVerificar) ? PasoVerificar : PasoPreparar;
        Paso = paso;
        if (indiceRevision is { } i) IndiceRevision = Math.Clamp(i, 0, Math.Max(0, Implementadas.Count - 1));
        ActualizadaEn = ahora;
    }

    public void MarcarIndicacionesVistas(DateTimeOffset ahora)
    {
        IndicacionesVistas = true;
        ActualizadaEn = ahora;
    }

    /// <summary>
    /// «Reiniciar evaluación»: borra documentos, funciones y respuestas. Devuelve los documentos desvinculados para
    /// eliminar sus evidencias. Las indicaciones se consideran vistas (prototipos: intro:true). La modalidad y el
    /// enlace web se conservan: identifican dónde está la documentación, no son respuestas de la evaluación.
    /// </summary>
    public IReadOnlyList<DocumentoVinculado> Reiniciar(DateTimeOffset ahora)
    {
        var documentos = new[] { Documento, SrsExtraccion }.OfType<DocumentoVinculado>().ToList();
        _funciones.Clear();
        Documento = null;
        SrsExtraccion = null;
        DocumentoConfirmado = false;
        EtiquetaDemostracion = null;
        Paso = PasoPreparar;
        IndiceRevision = 0;
        IndicacionesVistas = true;
        ActualizadaEn = ahora;
        return documentos;
    }

    private void ExigirDocumentoListo()
    {
        if (!DocumentoListo) throw new ErrorDominio("Adjunta el SRS y confirma que corresponde al sistema evaluado.");
    }

    private FuncionInventario Funcion(Guid id) =>
        _funciones.FirstOrDefault(f => f.Id == id) ?? throw new ErrorDominio("La función no existe en el inventario.");

    /// <summary>Clave de comparación de nombres (prototipos: nameKey = NFD sin marcas, minúsculas, espacios colapsados).</summary>
    public static string ClaveNombre(string valor)
    {
        var sb = new StringBuilder(valor.Length);
        foreach (var c in valor.Normalize(NormalizationForm.FormD))
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark) continue;
            sb.Append(char.ToLowerInvariant(c));
        }
        return Espacios().Replace(sb.ToString().Trim(), " ");
    }

    [GeneratedRegex(@"^(?:[-*•]\s+|\d+[.)]\s+)")]
    private static partial Regex Vineta();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();
}
