using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Errores;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Puertos;
using KEM.Aplicacion.Servicios;
using KEM.Dominio;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Aplicacion.Metricas.Procedimientos;

/// <summary>
/// Estrategia de una métrica implementada con un procedimiento propio (incrementos 4–6). Registrarla en DI la marca
/// como «Implementada» (D-07). «No aplicable» solo cuando la regla del prototipo lo muestra (B = 0 → «No aplica»).
/// </summary>
public sealed record EstrategiaProcedimiento(
    string MetricaId,
    string Version,
    bool PermiteNoAplicable = false,
    string? JustificacionNoAplica = null) : IEstrategiaMetrica;

/// <summary>Operaciones comunes de los procedimientos, sin conocer el tipo de su DTO (fichas e imágenes).</summary>
public interface IProcedimientoMetrica
{
    string MetricaId { get; }
    Task<ArchivoDescargable> DescargarFichaAsync(Guid ejecucionId, CancellationToken ct);
    Task<ArchivoDescargable> ObtenerImagenAsync(Guid ejecucionId, OrigenImagen origen, string clave, CancellationToken ct);
    /// <summary>Resultado de la medida si la evaluación está completa; null si no (incremento 9, resultados para la fase previa).</summary>
    Task<ResultadoMedida?> ObtenerResultadoAsync(Guid ejecucionId, CancellationToken ct);
}

/// <summary>Puertos que necesita cualquier procedimiento (agrupados para no repetir constructores).</summary>
public sealed class DependenciasProcedimiento(
    IRepositorioEjecuciones ejecuciones,
    IRepositorioEstadosMetrica estados,
    IRegistroEstrategiasMetrica registro,
    ServicioCatalogo catalogo,
    IAlmacenEvidencias evidencias,
    IFuenteRecursosMetrica recursos,
    IReloj reloj,
    IGeneradorIdentificadores ids,
    ITransaccionesMetrica transacciones)
{
    public IRepositorioEjecuciones Ejecuciones { get; } = ejecuciones;
    public IRepositorioEstadosMetrica Estados { get; } = estados;
    public IRegistroEstrategiasMetrica Registro { get; } = registro;
    public ServicioCatalogo Catalogo { get; } = catalogo;
    public IAlmacenEvidencias Evidencias { get; } = evidencias;
    public IFuenteRecursosMetrica Recursos { get; } = recursos;
    public IReloj Reloj { get; } = reloj;
    public IGeneradorIdentificadores Ids { get; } = ids;
    public ITransaccionesMetrica Transacciones { get; } = transacciones;
}

/// <summary>Estado cargado de (ejecución, métrica) durante un caso de uso.</summary>
public sealed class ContextoProcedimiento<TEval>(Ejecucion ejecucion, EstrategiaProcedimiento estrategia, TEval evaluacion, bool nueva)
    where TEval : class, IEvaluacionMetrica
{
    public Ejecucion Ejecucion { get; } = ejecucion;
    public EstrategiaProcedimiento Estrategia { get; } = estrategia;
    /// <summary>Se puede sustituir (actualización explícita del alcance o «Nueva evaluación»).</summary>
    public TEval Evaluacion { get; set; } = evaluacion;
    /// <summary>True si aún no existe estado guardado (la evaluación se creó desde el alcance configurado).</summary>
    public bool Nueva { get; } = nueva;
    /// <summary>Aviso para el evaluador resultante de la acción (equivale a los «toast» del prototipo).</summary>
    public string? Mensaje { get; set; }
}

/// <summary>
/// Base de los procedimientos de medición. Garantiza para todas las métricas nuevas el patrón corregido de I-01:
/// transacción + bloqueo por (ejecución, métrica), carga DESPUÉS del bloqueo, escritura solo del estado y del avance de
/// esa métrica (<see cref="IRepositorioEjecuciones.GuardarProgresoMetricaAsync"/>). Los cálculos los hace el Dominio.
/// </summary>
public abstract class ProcedimientoMetrica<TEval, TEstado, TDto>(DependenciasProcedimiento d) : IProcedimientoMetrica
    where TEval : class, IEvaluacionMetrica
    where TEstado : class
{
    public const long TamanoMaximoImagen = LimitesProcedimiento.TamanoMaximoImagen;

    protected DependenciasProcedimiento D { get; } = d;

    public abstract string MetricaId { get; }

    /// <summary>Versión del esquema de la instantánea persistida (se incrementa si cambia su forma).</summary>
    protected abstract int VersionEsquema { get; }

    /// <summary>Evaluación nueva a partir del alcance configurado (sin respuestas del evaluador).</summary>
    protected abstract Task<TEval> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct);

    protected abstract TEval Rehidratar(TEstado estado);

    protected abstract TEstado Instantanea(TEval evaluacion);

    /// <summary>Procedencia del alcance de la evaluación (null si lo formó el evaluador desde cero).</summary>
    protected abstract OrigenAlcance? Origen(TEval evaluacion);

    /// <summary>Capturas cargadas por el evaluador (se liberan al sustituir la evaluación).</summary>
    protected abstract IEnumerable<Guid> EvidenciasDe(TEval evaluacion);

    /// <summary>Huella actual del alcance configurado (null si no hay recurso).</summary>
    protected abstract Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct);

    protected abstract Task<TDto> ADtoAsync(ContextoProcedimiento<TEval> c, EncabezadoProcedimientoDto encabezado, CancellationToken ct);

    /// <summary>Ficha en el formato del prototipo. Solo se invoca con la evaluación completa.</summary>
    protected abstract Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<TEval> c, CancellationToken ct);

    /// <summary>Mensaje cuando se pide la ficha antes de completar (texto del prototipo).</summary>
    protected virtual string MensajeFichaIncompleta => "Completa la evaluación antes de descargar la ficha.";

    /// <summary>Si la ficha puede descargarse (por defecto, solo con la evaluación completa).</summary>
    protected virtual bool FichaDisponible(TEval evaluacion) => evaluacion.Completa;

    /// <summary>El prototipo admite capturas GIF además de PNG, JPG y WEBP (p. ej. M4).</summary>
    protected virtual bool AdmiteGif => false;

    /// <summary>Mensaje del prototipo cuando la captura no es válida.</summary>
    protected virtual string MensajeImagenNoValida => "Selecciona PNG, JPG o WEBP de hasta 12 MB.";

    // ───────────── Casos de uso comunes ─────────────

    public async Task<TDto> ObtenerAsync(Guid ejecucionId, CancellationToken ct)
    {
        var c = await CargarAsync(ejecucionId, ct);
        return await ADtoAsync(c, await EncabezadoAsync(c, ct), ct);
    }

    public async Task<ResultadoMedida?> ObtenerResultadoAsync(Guid ejecucionId, CancellationToken ct)
    {
        var c = await CargarAsync(ejecucionId, ct);
        return c.Nueva || !c.Evaluacion.Completa ? null : c.Evaluacion.Resultado();
    }

    public async Task<ArchivoDescargable> DescargarFichaAsync(Guid ejecucionId, CancellationToken ct)
    {
        var c = await CargarAsync(ejecucionId, ct);
        if (!FichaDisponible(c.Evaluacion)) throw new ErrorDominio(MensajeFichaIncompleta);
        return await GenerarFichaAsync(c, ct);
    }

    public async Task<ArchivoDescargable> ObtenerImagenAsync(Guid ejecucionId, OrigenImagen origen, string clave, CancellationToken ct)
    {
        _ = await D.Ejecuciones.ObtenerAsync(ejecucionId, ct) ?? throw new RecursoNoEncontrado($"La ejecución '{ejecucionId}' no existe.");
        ImagenRef referencia;
        try { referencia = new ImagenRef(origen, clave); }
        catch (ErrorDominio) { throw new RecursoNoEncontrado("La imagen no existe."); }
        var archivo = await LeerImagenAsync(ejecucionId, referencia, ct) ?? throw new RecursoNoEncontrado("La imagen no existe.");
        return new ArchivoDescargable(archivo.Nombre, archivo.TipoContenido, archivo.Contenido);
    }

    /// <summary>
    /// Actualización explícita del alcance (los recursos de demostración cambiaron) o «Nueva evaluación»: reinicio
    /// controlado que reemplaza alcance y respuestas de ESTA métrica y libera sus capturas.
    /// </summary>
    public Task<TDto> ReemplazarPorAlcanceConfiguradoAsync(Guid ejecucionId, CancellationToken ct) =>
        ModificarAsync(ejecucionId, ct, async c =>
        {
            var liberadas = EvidenciasDe(c.Evaluacion).ToList();
            var anterior = c.Evaluacion;
            c.Evaluacion = await CrearNuevaAsync(ejecucionId, ct);
            ConservarAlReemplazar(anterior, c.Evaluacion);
            return liberadas.Except(EvidenciasDe(c.Evaluacion)).ToList();
        });

    /// <summary>
    /// Datos de interfaz que sobreviven al reinicio controlado (p. ej. indicaciones ya vistas). Nunca respuestas del
    /// evaluador: el reemplazo del alcance las descarta.
    /// </summary>
    protected virtual void ConservarAlReemplazar(TEval anterior, TEval nueva) { }

    // ───────────── Infraestructura del caso de uso ─────────────

    /// <summary>
    /// Ejecuta una acción del evaluador de forma atómica y aislada (I-01). La acción devuelve las evidencias que dejan
    /// de usarse (se eliminan dentro de la misma transacción).
    /// </summary>
    protected async Task<TDto> ModificarAsync(Guid ejecucionId, CancellationToken ct,
        Func<ContextoProcedimiento<TEval>, Task<IReadOnlyList<Guid>>> accion)
    {
        ContextoProcedimiento<TEval> c;
        await using (var tx = await D.Transacciones.IniciarAsync(ejecucionId, MetricaId, ct))
        {
            c = await CargarAsync(ejecucionId, ct);
            var liberadas = await accion(c);
            await D.Estados.GuardarAsync(ejecucionId, MetricaId, VersionEsquema, Instantanea(c.Evaluacion), D.Reloj.Ahora, ct);
            await SincronizarProgresoAsync(c, ct);
            foreach (var id in liberadas.Distinct()) await D.Evidencias.EliminarAsync(id, ct);
            await tx.ConfirmarAsync(ct);
        }
        return await ADtoAsync(c, await EncabezadoAsync(c, ct), ct);
    }

    /// <summary>Acción síncrona del dominio sin evidencias liberadas.</summary>
    protected Task<TDto> ModificarAsync(Guid ejecucionId, CancellationToken ct, Action<ContextoProcedimiento<TEval>> accion) =>
        ModificarAsync(ejecucionId, ct, c =>
        {
            accion(c);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    /// <summary>Estado actual para exportaciones y consultas (sin escribir).</summary>
    protected Task<ContextoProcedimiento<TEval>> CargarParaLecturaAsync(Guid ejecucionId, CancellationToken ct) => CargarAsync(ejecucionId, ct);

    private async Task<ContextoProcedimiento<TEval>> CargarAsync(Guid ejecucionId, CancellationToken ct)
    {
        var ejecucion = await D.Ejecuciones.ObtenerAsync(ejecucionId, ct)
                        ?? throw new RecursoNoEncontrado($"La ejecución '{ejecucionId}' no existe.");
        D.Catalogo.ObtenerMetrica(MetricaId);
        if (D.Registro.Obtener(MetricaId) is not EstrategiaProcedimiento estrategia)
            throw new RecursoNoEncontrado($"La métrica '{MetricaId}' no tiene un procedimiento registrado.");
        var estado = PanelEjecucion.Calcular(D.Catalogo.CatalogoSeleccionable(), ejecucion).Estado(MetricaId);
        if (estado is null || !estado.Ejecutable)
            throw new ErrorDominio($"La métrica '{MetricaId}' no está disponible para ejecución en esta ejecución.");

        var guardado = await D.Estados.ObtenerAsync<TEstado>(ejecucionId, MetricaId, ct);
        return guardado is null
            ? new ContextoProcedimiento<TEval>(ejecucion, estrategia, await CrearNuevaAsync(ejecucionId, ct), nueva: true)
            : new ContextoProcedimiento<TEval>(ejecucion, estrategia, Rehidratar(guardado), nueva: false);
    }

    /// <summary>Completa → Evaluada (B &gt; 0) o No aplicable (B = 0 si la regla lo permite); con datos → En progreso.</summary>
    private async Task SincronizarProgresoAsync(ContextoProcedimiento<TEval> c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var actual = c.Ejecucion.ProgresoDe(MetricaId);
        (EstadoProgreso Estado, string? Justificacion)? deseado = null;
        if (e.Completa && e.Resultado() is { } r)
            deseado = r.Aplica ? (EstadoProgreso.Evaluada, null) : (EstadoProgreso.NoAplicable, c.Estrategia.JustificacionNoAplica);
        else if (e.TieneDatos)
            deseado = (EstadoProgreso.EnProgreso, null);

        if (deseado is null)
        {
            if (actual is null) return;
            c.Ejecucion.DescartarProgreso(MetricaId, D.Reloj.Ahora);
        }
        else
        {
            if (actual is not null && actual.Estado == deseado.Value.Estado && actual.VersionMetrica == c.Estrategia.Version) return;
            c.Ejecucion.RegistrarProgreso(MetricaId, deseado.Value.Estado, c.Estrategia.Version,
                c.Estrategia.PermiteNoAplicable, deseado.Value.Justificacion, D.Reloj.Ahora);
        }
        await D.Ejecuciones.GuardarProgresoMetricaAsync(c.Ejecucion.Id, MetricaId, c.Ejecucion.ProgresoDe(MetricaId),
            c.Ejecucion.ActualizadaEn, ct);
    }

    private async Task<EncabezadoProcedimientoDto> EncabezadoAsync(ContextoProcedimiento<TEval> c, CancellationToken ct)
    {
        var estado = PanelEjecucion.Calcular(D.Catalogo.CatalogoSeleccionable(), c.Ejecucion).Estado(MetricaId)?.Estado
                     ?? EstadoMetricaEjecucion.Pendiente;
        AlcanceProcedimientoDto? alcance = null;
        if (Origen(c.Evaluacion) is { } o)
        {
            string? aviso = null;
            var actualizable = false;
            try
            {
                var huella = await HuellaAlcanceConfiguradoAsync(ct);
                actualizable = !c.Nueva && huella is not null && o.Huella.Length > 0 && huella != o.Huella;
            }
            catch (ErrorDominio ex) { aviso = ex.Message; } // recurso mal formado: se informa, no bloquea
            alcance = new AlcanceProcedimientoDto(o.Etiqueta, o.Fuente, o.Ilustrativo, actualizable, aviso);
        }
        return new EncabezadoProcedimientoDto(c.Ejecucion.Id, MetricaId, c.Estrategia.Version, estado, alcance);
    }

    // ───────────── Imágenes ─────────────

    /// <summary>
    /// Valida y guarda una captura del evaluador como evidencia de (ejecución, métrica) dentro de la transacción en
    /// curso. Solo PNG, JPEG o WEBP de hasta 12 MB (regla de los prototipos), comprobados por su contenido.
    /// </summary>
    protected async Task<Guid> GuardarImagenAsync(ContextoProcedimiento<TEval> c, ArchivoCargado? archivo, RolDocumento rol, CancellationToken ct)
    {
        if (archivo?.Contenido is null || archivo.Contenido.Length == 0) throw new ErrorDominio("Selecciona una captura.");
        if (archivo.Contenido.LongLength > TamanoMaximoImagen) throw new ErrorDominio(MensajeImagenNoValida);
        var extension = TipoImagen(archivo.Contenido, AdmiteGif) ?? throw new ErrorDominio(MensajeImagenNoValida);
        var nombre = Path.GetFileNameWithoutExtension(new string((archivo.Nombre ?? "captura").Replace('\\', '/').Split('/')[^1]
            .Where(ch => !char.IsControl(ch)).ToArray())).Trim();
        if (nombre.Length == 0) nombre = "captura";
        if (nombre.Length > 150) nombre = nombre[..150];
        var id = D.Ids.Nuevo();
        await D.Evidencias.GuardarAsync(id, c.Ejecucion.Id, MetricaId, rol, nombre + extension, extension, archivo.Contenido, D.Reloj.Ahora, ct);
        return id;
    }

    /// <summary>Contenido de una imagen referenciada por la evaluación (para el visor y las fichas).</summary>
    protected async Task<ArchivoBinario?> LeerImagenAsync(Guid ejecucionId, ImagenRef referencia, CancellationToken ct)
    {
        if (referencia.Origen == OrigenImagen.Demostracion)
            return await D.Recursos.ObtenerImagenAsync(MetricaId, referencia.Clave, ct);
        var id = Guid.Parse(referencia.Clave);
        var meta = await D.Evidencias.ObtenerAsync(id, ct);
        if (meta is null || meta.EjecucionId != ejecucionId || !string.Equals(meta.MetricaId, MetricaId, StringComparison.Ordinal)
            || meta.Rol is not (RolDocumento.CapturaEvaluacion or RolDocumento.EvidenciaVerificacion))
            return null;
        var bytes = await D.Evidencias.LeerContenidoAsync(id, ct);
        return bytes is null ? null : new ArchivoBinario(meta.Nombre, TipoContenido(meta.Extension), bytes);
    }

    /// <summary>Data URI para incrustar la imagen en una ficha descargable autocontenida (como el prototipo).</summary>
    protected async Task<string?> DataUriAsync(Guid ejecucionId, ImagenRef? referencia, CancellationToken ct)
    {
        if (referencia is null) return null;
        var a = await LeerImagenAsync(ejecucionId, referencia, ct);
        return a is null ? null : $"data:{a.TipoContenido};base64,{Convert.ToBase64String(a.Contenido)}";
    }

    private static string? TipoImagen(byte[] b, bool admiteGif)
    {
        if (admiteGif && b.Length >= 6 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8') return ".gif";
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b.Length >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return ".webp";
        return null;
    }

    public static string TipoContenido(string extension) => extension.ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".webp" => "image/webp",
        ".svg" => "image/svg+xml",
        ".gif" => "image/gif",
        _ => "application/octet-stream"
    };
}

/// <summary>Límites comunes (prototipos: capturas PNG/JPG/WEBP de hasta 12 MB).</summary>
public static class LimitesProcedimiento
{
    public const long TamanoMaximoImagen = 12 * 1024 * 1024;
}

/// <summary>Registro de procedimientos por métrica (endpoints genéricos de ficha e imágenes).</summary>
public sealed class RegistroProcedimientos(IEnumerable<IProcedimientoMetrica> procedimientos)
{
    private readonly Dictionary<string, IProcedimientoMetrica> _porMetrica =
        procedimientos.ToDictionary(p => p.MetricaId, StringComparer.Ordinal);

    public IProcedimientoMetrica Obtener(string metricaId) =>
        _porMetrica.GetValueOrDefault(metricaId)
        ?? throw new RecursoNoEncontrado($"La métrica '{metricaId}' no tiene un procedimiento de medición registrado.");
}

/// <summary>Procedimiento con DTO y acciones tipados (usado por los endpoints genéricos de la API).</summary>
public interface IProcedimientoConAcciones<TDto, in TAccion> : IProcedimientoMetrica
{
    Task<TDto> ObtenerAsync(Guid ejecucionId, CancellationToken ct);
    /// <param name="imagen">Captura enviada con la acción (multipart), si la acción la admite.</param>
    Task<TDto> EjecutarAsync(Guid ejecucionId, TAccion accion, ArchivoCargado? imagen, CancellationToken ct);
}
