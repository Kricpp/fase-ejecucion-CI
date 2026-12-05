using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Errores;
using KEM.Aplicacion.Puertos;
using KEM.Aplicacion.Servicios;
using KEM.Dominio;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.RevisionFunciones;

namespace KEM.Aplicacion.Metricas.RevisionFunciones;

/// <summary>Archivo recibido desde la interfaz (sin confiar en su nombre ni en su contenido).</summary>
public sealed record ArchivoCargado(string Nombre, byte[] Contenido);

/// <summary>Contenido de una evidencia para el visor o la descarga.</summary>
public sealed record ContenidoEvidencia(string Nombre, string Extension, byte[] Contenido);

/// <summary>
/// Casos de uso del procedimiento compartido de revisión de funciones (ULe-1-G y UAp-1-G). Cada operación valida que la
/// métrica esté seleccionada e implementada en la ejecución, aplica la regla del dominio, persiste y sincroniza el
/// estado de la métrica en el panel (En progreso / Evaluada / No aplicable).
/// </summary>
public sealed class ServicioRevisionFunciones(
    IRepositorioEjecuciones ejecuciones,
    IRepositorioEvaluacionesFunciones evaluaciones,
    IRegistroEstrategiasMetrica registro,
    ServicioCatalogo catalogo,
    IAlmacenEvidencias evidencias,
    ILectorDocumentos lector,
    IExtractorFuncionesSrs extractor,
    IFuenteDatosDemostracion datosDemostracion,
    IReloj reloj,
    IGeneradorIdentificadores ids,
    ITransaccionesMetrica transacciones)
{
    public const long TamanoMaximoDocumento = 20 * 1024 * 1024;
    public const int LongitudMaximaNombreArchivo = 200;
    public static readonly IReadOnlyList<string> ExtensionesPermitidas = [".pdf", ".docx", ".txt", ".md"];

    private sealed record Contexto(Ejecucion Ejecucion, EstrategiaRevisionFunciones Estrategia, EvaluacionRevisionFunciones Evaluacion);

    // ───────────── Consultas ─────────────

    public async Task<EvaluacionRevisionFuncionesDto> ObtenerAsync(Guid ejecucionId, string metricaId, CancellationToken ct) =>
        await ADtoAsync(await CargarAsync(ejecucionId, metricaId, ct), ct);

    public async Task<ContenidoEvidencia> ObtenerDocumentoAsync(Guid ejecucionId, string metricaId, bool srsExtraccion, CancellationToken ct)
    {
        var c = await CargarAsync(ejecucionId, metricaId, ct);
        var vinculado = srsExtraccion ? c.Evaluacion.SrsExtraccion : c.Evaluacion.Documento;
        if (vinculado is null) throw new RecursoNoEncontrado("No hay un documento adjunto.");
        var meta = await evidencias.ObtenerAsync(vinculado.Id, ct);
        var bytes = await evidencias.LeerContenidoAsync(vinculado.Id, ct);
        if (meta is null || bytes is null) throw new RecursoNoEncontrado("El documento adjunto ya no está disponible.");
        return new ContenidoEvidencia(meta.Nombre, meta.Extension, bytes);
    }

    /// <summary>Descarga del SRS de referencia configurado para la métrica.</summary>
    public async Task<ContenidoEvidencia> ObtenerSrsReferenciaAsync(Guid ejecucionId, string metricaId, CancellationToken ct)
    {
        await CargarAsync(ejecucionId, metricaId, ct);
        var srs = await datosDemostracion.ObtenerSrsReferenciaAsync(metricaId, ct)
                  ?? throw new RecursoNoEncontrado("No hay un SRS de referencia configurado para esta métrica.");
        return new ContenidoEvidencia(srs.Nombre, Path.GetExtension(srs.Nombre).ToLowerInvariant(), srs.Contenido);
    }

    public async Task<FichaDescargable> GenerarFichaAsync(Guid ejecucionId, string metricaId, CancellationToken ct)
    {
        var c = await CargarAsync(ejecucionId, metricaId, ct);
        if (!c.Evaluacion.Completa)
            throw new ErrorDominio("Completa la verificación y la revisión de todas las funciones para descargar la ficha.");
        return GeneradorFichaRevisionFunciones.Generar(c.Estrategia, c.Evaluacion, c.Ejecucion, reloj.Ahora);
    }

    // ───────────── Inventario ─────────────

    public Task<EvaluacionRevisionFuncionesDto> ImportarInventarioAsync(Guid ejecucionId, string metricaId, ImportarInventarioSolicitud s, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
        {
            c.Evaluacion.ImportarLista(s?.Texto, OrigenFuncion.Manual, ids.Nuevo, reloj.Ahora);
            c.Evaluacion.Navegar(EvaluacionRevisionFunciones.PasoVerificar, null, reloj.Ahora);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    /// <summary>
    /// «Cargar funciones del SRS»: carga el inventario preconfigurado (archivo reemplazable; sin IA). En UAp-1-G, si el
    /// evaluador no adjuntó ningún documento y hay un SRS de referencia configurado, ese SRS pasa a ser el documento
    /// confirmado de la evaluación (no se exige carga manual); un documento ya adjunto no se reemplaza ni se confirma solo.
    /// Las funciones se registran con origen «Precarga» y no se presentan como extraídas.
    /// </summary>
    public Task<EvaluacionRevisionFuncionesDto> PrecargarInventarioAsync(Guid ejecucionId, string metricaId, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, async c =>
        {
            var inventario = await datosDemostracion.ObtenerInventarioAsync(metricaId, ct)
                             ?? throw new ErrorDominio("No hay un inventario de demostración configurado para esta métrica.");
            if (c.Estrategia.Reglas.RequiereDocumentoConfirmado && c.Evaluacion.Documento is null
                && await datosDemostracion.ObtenerSrsReferenciaAsync(metricaId, ct) is { } srs)
            {
                var (nombre, extension, _) = Validar(new ArchivoCargado(srs.Nombre, srs.Contenido), null, c.Estrategia.Reglas.ExigeTextoLegible);
                var evidencia = await evidencias.GuardarAsync(ids.Nuevo(), c.Ejecucion.Id, metricaId, c.Estrategia.RolDocumento,
                    nombre, extension, srs.Contenido, reloj.Ahora, ct);
                c.Evaluacion.VincularDocumento(new DocumentoVinculado(evidencia.Id, nombre), reloj.Ahora);
                c.Evaluacion.ConfirmarDocumento(true, reloj.Ahora);
            }
            c.Evaluacion.AgregarFunciones(inventario.Funciones.Select(f => (f.Nombre, f.Referencia)), OrigenFuncion.Precarga,
                inventario.Etiqueta, ids.Nuevo, reloj.Ahora);
            c.Evaluacion.Navegar(EvaluacionRevisionFunciones.PasoVerificar, null, reloj.Ahora);
            return [];
        });

    /// <summary>
    /// ULe-1-G: adjunta el SRS y obtiene el inventario inicial mediante <see cref="IExtractorFuncionesSrs"/> (hoy una
    /// simulación claramente identificada). El SRS se conserva como evidencia; no se envía a terceros.
    /// </summary>
    public Task<EvaluacionRevisionFuncionesDto> ExtraerInventarioDesdeSrsAsync(Guid ejecucionId, string metricaId, ArchivoCargado archivo, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, async c =>
        {
            if (c.Estrategia.ModoInventario != ModoInventarioDemostracion.ExtraccionSimuladaDesdeSrs)
                throw new ErrorDominio("Esta métrica no obtiene su inventario desde el SRS.");
            var (nombre, extension, leido) = Validar(archivo, c.Evaluacion.SrsExtraccion?.Nombre, exigeTexto: true);
            var inventario = await extractor.ExtraerAsync(metricaId, leido, ct);
            // Primero las reglas del dominio (pueden rechazar el inventario); después se guarda la evidencia.
            c.Evaluacion.AgregarFunciones(inventario.Funciones.Select(f => (f.Nombre, f.Referencia)),
                extractor.EsSimulacion ? OrigenFuncion.ExtraccionSimulada : OrigenFuncion.Manual,
                inventario.Etiqueta, ids.Nuevo, reloj.Ahora);
            var evidencia = await evidencias.GuardarAsync(ids.Nuevo(), c.Ejecucion.Id, metricaId, RolDocumento.SrsExtraccion,
                nombre, extension, archivo.Contenido, reloj.Ahora, ct);
            var anterior = c.Evaluacion.VincularSrsExtraccion(new DocumentoVinculado(evidencia.Id, nombre), reloj.Ahora);
            c.Evaluacion.Navegar(EvaluacionRevisionFunciones.PasoVerificar, null, reloj.Ahora);
            return anterior is null ? [] : [anterior.Id];
        });

    public Task<EvaluacionRevisionFuncionesDto> EditarFuncionAsync(Guid ejecucionId, string metricaId, Guid funcionId, EditarFuncionSolicitud s, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
        {
            c.Evaluacion.EditarFuncion(funcionId, s?.Nombre, s?.Referencia, reloj.Ahora);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    public Task<EvaluacionRevisionFuncionesDto> QuitarFuncionAsync(Guid ejecucionId, string metricaId, Guid funcionId, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
        {
            c.Evaluacion.QuitarFuncion(funcionId, reloj.Ahora);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    // ───────────── Verificación, revisión y navegación ─────────────

    public Task<EvaluacionRevisionFuncionesDto> VerificarFuncionAsync(Guid ejecucionId, string metricaId, Guid funcionId, VerificacionFuncionSolicitud s, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
        {
            c.Evaluacion.MarcarImplementacion(funcionId, s.Implementada, reloj.Ahora);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    public Task<EvaluacionRevisionFuncionesDto> RevisarFuncionAsync(Guid ejecucionId, string metricaId, Guid funcionId, RevisionFuncionSolicitud s, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
        {
            if (s.Revision == RevisionFuncion.SinRevisar) throw new ErrorDominio("Selecciona una respuesta válida.");
            c.Evaluacion.Revisar(funcionId, s.Revision, s.Observacion, reloj.Ahora);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    public Task<EvaluacionRevisionFuncionesDto> NavegarAsync(Guid ejecucionId, string metricaId, NavegacionInternaSolicitud s, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
        {
            c.Evaluacion.Navegar(s.Paso, s.IndiceRevision, reloj.Ahora);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    public Task<EvaluacionRevisionFuncionesDto> MarcarIndicacionesVistasAsync(Guid ejecucionId, string metricaId, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
        {
            c.Evaluacion.MarcarIndicacionesVistas(reloj.Ahora);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    // ───────────── Documento de referencia ─────────────

    /// <summary>Adjunta (o cambia) la documentación de usuario (ULe-1-G) o el SRS (UAp-1-G).</summary>
    public Task<EvaluacionRevisionFuncionesDto> CargarDocumentoAsync(Guid ejecucionId, string metricaId, ArchivoCargado archivo, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, async c =>
        {
            var (nombre, extension, _) = Validar(archivo, c.Evaluacion.Documento?.Nombre, c.Estrategia.Reglas.ExigeTextoLegible);
            var evidencia = await evidencias.GuardarAsync(ids.Nuevo(), c.Ejecucion.Id, metricaId, c.Estrategia.RolDocumento,
                nombre, extension, archivo.Contenido, reloj.Ahora, ct);
            var anterior = c.Evaluacion.VincularDocumento(new DocumentoVinculado(evidencia.Id, nombre), reloj.Ahora);
            return anterior is null ? [] : [anterior.Id];
        });

    /// <summary>ULe-1-G: documentación de usuario mediante enlace web (no exige archivo adjunto).</summary>
    public Task<EvaluacionRevisionFuncionesDto> UsarEnlaceDocumentacionAsync(Guid ejecucionId, string metricaId, EnlaceDocumentacionSolicitud s, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
        {
            c.Evaluacion.UsarEnlaceWeb(EnlaceDocumentacion.Crear(s?.Nombre, s?.Url), reloj.Ahora);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    /// <summary>ULe-1-G: cambia entre enlace web y archivo adjunto sin perder el otro (ni respuestas ni progreso).</summary>
    public Task<EvaluacionRevisionFuncionesDto> CambiarModalidadDocumentacionAsync(Guid ejecucionId, string metricaId, ModalidadDocumentacionSolicitud s, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, async c =>
        {
            if (!c.Estrategia.Reglas.PermiteEnlaceWeb) throw new ErrorDominio("Esta métrica no admite documentación mediante enlace web.");
            if (s?.Modalidad == ModalidadDocumentacion.EnlaceWeb)
            {
                var enlace = c.Evaluacion.Enlace ?? (await DocumentacionConfiguradaAsync(metricaId, ct))?.Enlace
                             ?? throw new ErrorDominio("Escribe la URL de la documentación de usuario.");
                c.Evaluacion.UsarEnlaceWeb(enlace, reloj.Ahora);
            }
            else c.Evaluacion.UsarArchivoAdjunto(reloj.Ahora);
            return [];
        });

    public Task<EvaluacionRevisionFuncionesDto> ConfirmarDocumentoAsync(Guid ejecucionId, string metricaId, ConfirmacionDocumentoSolicitud s, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
        {
            c.Evaluacion.ConfirmarDocumento(s.Confirmado, reloj.Ahora);
            return Task.FromResult<IReadOnlyList<Guid>>([]);
        });

    /// <summary>«Reiniciar evaluación» (confirmado en la interfaz): borra documentos, funciones y respuestas.</summary>
    public Task<EvaluacionRevisionFuncionesDto> ReiniciarAsync(Guid ejecucionId, string metricaId, CancellationToken ct) =>
        ModificarAsync(ejecucionId, metricaId, ct, c =>
            Task.FromResult<IReadOnlyList<Guid>>(c.Evaluacion.Reiniciar(reloj.Ahora).Select(d => d.Id).ToList()));

    // ───────────── Infraestructura del caso de uso ─────────────

    private async Task<EvaluacionRevisionFuncionesDto> ModificarAsync(Guid ejecucionId, string metricaId, CancellationToken ct,
        Func<Contexto, Task<IReadOnlyList<Guid>>> accion)
    {
        // Incidencia I-01: lectura, modificación y escritura de (ejecución, métrica) se serializan y son atómicas; la
        // carga se hace DESPUÉS de obtener el bloqueo para no partir de una copia antigua.
        Contexto c;
        await using (var tx = await transacciones.IniciarAsync(ejecucionId, metricaId, ct))
        {
            c = await CargarAsync(ejecucionId, metricaId, ct);
            var evidenciasLiberadas = await accion(c);
            await evaluaciones.GuardarAsync(c.Evaluacion, ct);
            await SincronizarProgresoAsync(c, ct);
            foreach (var id in evidenciasLiberadas) await evidencias.EliminarAsync(id, ct);
            await tx.ConfirmarAsync(ct);
        }
        return await ADtoAsync(c, ct);
    }

    private async Task<Contexto> CargarAsync(Guid ejecucionId, string metricaId, CancellationToken ct)
    {
        var ejecucion = await ejecuciones.ObtenerAsync(ejecucionId, ct)
                        ?? throw new RecursoNoEncontrado($"La ejecución '{ejecucionId}' no existe.");
        catalogo.ObtenerMetrica(metricaId); // 404 si la métrica no existe en el catálogo
        if (registro.Obtener(metricaId) is not EstrategiaRevisionFunciones estrategia)
            throw new RecursoNoEncontrado($"La métrica '{metricaId}' no usa el procedimiento de revisión de funciones.");
        var estado = PanelEjecucion.Calcular(catalogo.CatalogoSeleccionable(), ejecucion).Estado(metricaId);
        if (estado is null || !estado.Ejecutable)
            throw new ErrorDominio($"La métrica '{metricaId}' no está disponible para ejecución en esta ejecución.");
        var evaluacion = await evaluaciones.ObtenerAsync(ejecucionId, metricaId, estrategia.Reglas, ct)
                         ?? new EvaluacionRevisionFunciones(ejecucionId, metricaId, estrategia.Reglas, reloj.Ahora);
        // ULe-1-G: si el evaluador aún no eligió modalidad, se propone el repositorio web configurado (no es una
        // respuesta: no cambia el estado de la métrica; se guarda con la siguiente acción del evaluador).
        if (estrategia.Reglas.PermiteEnlaceWeb && evaluacion.Modalidad is null)
            evaluacion.ProponerEnlaceConfigurado((await DocumentacionConfiguradaAsync(metricaId, ct))?.Enlace);
        return new Contexto(ejecucion, estrategia, evaluacion);
    }

    /// <summary>Documentación configurada; un archivo de configuración inválido no bloquea la evaluación.</summary>
    private async Task<DocumentacionConfigurada?> DocumentacionConfiguradaAsync(string metricaId, CancellationToken ct)
    {
        try { return await datosDemostracion.ObtenerDocumentacionAsync(metricaId, ct); }
        catch (ErrorDominio) { return null; }
    }

    /// <summary>Completa → Evaluada (B &gt; 0) o No aplicable (B = 0, regla del prototipo); con datos → En progreso.</summary>
    private async Task SincronizarProgresoAsync(Contexto c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var actual = c.Ejecucion.ProgresoDe(e.MetricaId);
        (EstadoProgreso Estado, string? Justificacion)? deseado =
            e.Completa ? (e.Resultado().Aplica ? (EstadoProgreso.Evaluada, null) : (EstadoProgreso.NoAplicable, c.Estrategia.JustificacionNoAplica))
            : e.TieneDatos ? (EstadoProgreso.EnProgreso, null)
            : null;

        if (deseado is null)
        {
            if (actual is null) return;
            c.Ejecucion.DescartarProgreso(e.MetricaId, reloj.Ahora);
        }
        else
        {
            if (actual is not null && actual.Estado == deseado.Value.Estado && actual.VersionMetrica == c.Estrategia.Version) return;
            c.Ejecucion.RegistrarProgreso(e.MetricaId, deseado.Value.Estado, c.Estrategia.Version,
                c.Estrategia.PermiteNoAplicable, deseado.Value.Justificacion, reloj.Ahora);
        }
        // Solo la fila de esta métrica (antes se reescribía la ejecución completa: incidencia I-01).
        await ejecuciones.GuardarProgresoMetricaAsync(c.Ejecucion.Id, e.MetricaId, c.Ejecucion.ProgresoDe(e.MetricaId),
            c.Ejecucion.ActualizadaEn, ct);
    }

    /// <summary>Valida nombre, extensión, tamaño y legibilidad (el contenido se trata como dato no confiable).</summary>
    private (string Nombre, string Extension, DocumentoLeido Leido) Validar(ArchivoCargado? archivo, string? disponible, bool exigeTexto)
    {
        if (archivo?.Contenido is null || archivo.Contenido.Length == 0) throw new ErrorDominio("Selecciona un archivo con contenido.");
        var nombre = NombreSeguro(archivo.Nombre);
        var extension = Path.GetExtension(nombre).ToLowerInvariant();
        if (!ExtensionesPermitidas.Contains(extension)) throw new ErrorDominio("Selecciona un archivo PDF, DOCX, TXT o Markdown.");
        if (archivo.Contenido.LongLength > TamanoMaximoDocumento)
            throw new ErrorDominio($"El archivo supera el tamaño máximo de {TamanoMaximoDocumento / (1024 * 1024)} MB.");

        // Mensajes de loadManual() de los prototipos.
        var noSeAbrio = disponible is null
            ? $"No se pudo abrir {nombre}. Comprueba el formato y vuelve a seleccionarlo."
            : $"No se pudo abrir {nombre}. Sigue disponible {disponible}.";
        DocumentoLeido leido;
        try { leido = lector.Leer(extension, archivo.Contenido); }
        catch (DocumentoIlegible) { throw new ErrorDominio(noSeAbrio); }
        if (exigeTexto && !leido.TieneTexto) throw new ErrorDominio($"{noSeAbrio} El SRS no contiene texto legible.");
        return (nombre, extension, leido);
    }

    private static string NombreSeguro(string? nombre)
    {
        var limpio = new string(Path.GetFileName((nombre ?? "").Replace('\\', '/').Split('/')[^1])
            .Where(ch => !char.IsControl(ch)).ToArray()).Trim();
        if (limpio.Length == 0) limpio = "documento";
        if (limpio.Length > LongitudMaximaNombreArchivo)
        {
            var ext = Path.GetExtension(limpio);
            limpio = limpio[..(LongitudMaximaNombreArchivo - ext.Length)] + ext;
        }
        return limpio;
    }

    private async Task<EvaluacionRevisionFuncionesDto> ADtoAsync(Contexto c, CancellationToken ct)
    {
        var e = c.Evaluacion;
        InventarioFunciones? inventario = null;
        string? errorInventario = null;
        try { inventario = await datosDemostracion.ObtenerInventarioAsync(e.MetricaId, ct); }
        catch (ErrorDominio ex) { errorInventario = ex.Message; } // archivo de demostración mal formado: se informa, no bloquea
        var estado = PanelEjecucion.Calcular(catalogo.CatalogoSeleccionable(), c.Ejecucion).Estado(e.MetricaId)?.Estado
                     ?? EstadoMetricaEjecucion.Pendiente;
        ResultadoProporcionDto? resultado = null;
        if (e.Completa)
        {
            var r = e.Resultado();
            resultado = new ResultadoProporcionDto(r.A, r.B, r.X, r.Aplica, FormatoResultado.Porcentaje(r.X));
        }

        SrsReferenciaDto? srsReferencia = null;
        try { if (await datosDemostracion.ObtenerSrsReferenciaAsync(e.MetricaId, ct) is { } sr) srsReferencia = new(sr.Nombre, sr.Etiqueta); }
        catch (ErrorDominio) { /* configuración inválida: no bloquea la evaluación */ }

        return new EvaluacionRevisionFuncionesDto(
            e.EjecucionId, e.MetricaId, c.Estrategia.Version, e.Reglas,
            e.Funciones.Select(f => new FuncionInventarioDto(f.Id, f.Nombre, f.Referencia, f.Origen, f.Implementada, f.Revision, f.Observacion)).ToList(),
            await DocumentoAsync(e.Documento, ct), e.DocumentoConfirmado, await DocumentoAsync(e.SrsExtraccion, ct),
            e.EtiquetaDemostracion, e.Paso, e.IndiceRevision, e.IndicacionesVistas,
            Enumerable.Range(0, 4).Select(e.Permitido).ToList(),
            e.Verificadas, e.Implementadas.Count, e.Revisadas, resultado, estado,
            new InventarioDemostracionDto(c.Estrategia.ModoInventario, inventario is not null, inventario?.Etiqueta ?? errorInventario,
                inventario?.Sintetico ?? false, inventario?.Funciones.Count ?? 0),
            e.ModalidadVigente,
            e.Enlace is { } en ? new EnlaceDocumentacionDto(en.Nombre, en.Url) : null,
            e.Reglas.PermiteEnlaceWeb && await DocumentacionConfiguradaAsync(e.MetricaId, ct) is { } cfg
                ? new EnlaceDocumentacionDto(cfg.Enlace.Nombre, cfg.Enlace.Url) : null,
            e.NoNecesarias, srsReferencia);
    }

    private async Task<DocumentoEvaluacionDto?> DocumentoAsync(DocumentoVinculado? d, CancellationToken ct)
    {
        if (d is null) return null;
        var meta = await evidencias.ObtenerAsync(d.Id, ct);
        return meta is null ? null : new DocumentoEvaluacionDto(meta.Id, meta.Nombre, meta.Extension, meta.Tamano, meta.CargadaEn);
    }
}
