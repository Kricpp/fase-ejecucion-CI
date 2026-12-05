using System.Net.Http.Json;
using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Metricas.RevisionFunciones;

namespace KEM.Web.Clientes;

/// <summary>Error devuelto por la API (ProblemDetails) o de conectividad, con mensaje apto para mostrar.</summary>
public sealed class ErrorApiKem(string mensaje, int? estado = null, IReadOnlyList<string>? metricasAfectadas = null) : Exception(mensaje)
{
    public int? Estado { get; } = estado;
    /// <summary>En un 409 de selección: métricas con avance que el cambio excluiría.</summary>
    public IReadOnlyList<string> MetricasAfectadas { get; } = metricasAfectadas ?? [];
}

/// <summary>Cliente tipado de la API v1 de la fase de ejecución.</summary>
public sealed class ClienteKemApi(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = OpcionesJsonKem.Crear();

    public Task<CatalogoDto> ObtenerCatalogoAsync(CancellationToken ct = default) =>
        EnviarAsync<CatalogoDto>(() => http.GetAsync("api/v1/catalogo", ct), ct);

    public Task<MetricaDetalleDto> ObtenerMetricaAsync(string id, CancellationToken ct = default) =>
        EnviarAsync<MetricaDetalleDto>(() => http.GetAsync($"api/v1/catalogo/metricas/{Uri.EscapeDataString(id)}", ct), ct);

    public Task<EjecucionDto> CrearEjecucionAsync(CrearEjecucionSolicitud solicitud, CancellationToken ct = default) =>
        EnviarAsync<EjecucionDto>(() => http.PostAsJsonAsync("api/v1/ejecuciones", solicitud, Json, ct), ct);

    public Task<EjecucionDto> ObtenerEjecucionAsync(Guid id, CancellationToken ct = default) =>
        EnviarAsync<EjecucionDto>(() => http.GetAsync($"api/v1/ejecuciones/{id}", ct), ct);

    public Task<EjecucionDto> GuardarSeleccionAsync(Guid id, GuardarSeleccionSolicitud solicitud, CancellationToken ct = default) =>
        EnviarAsync<EjecucionDto>(() => http.PutAsJsonAsync($"api/v1/ejecuciones/{id}/seleccion", solicitud, Json, ct), ct);

    public Task<IReadOnlyList<EjecucionResumenDto>> ListarEjecucionesAsync(int limite = 10, CancellationToken ct = default) =>
        EnviarAsync<IReadOnlyList<EjecucionResumenDto>>(() => http.GetAsync($"api/v1/ejecuciones?limite={limite}", ct), ct);

    public Task<PanelEjecucionDto> ObtenerPanelAsync(Guid id, CancellationToken ct = default) =>
        EnviarAsync<PanelEjecucionDto>(() => http.GetAsync($"api/v1/ejecuciones/{id}/panel", ct), ct);

    public Task<NavegacionMetricaDto> ObtenerNavegacionMetricaAsync(Guid id, string metricaId, CancellationToken ct = default) =>
        EnviarAsync<NavegacionMetricaDto>(() => http.GetAsync($"api/v1/ejecuciones/{id}/metricas/{Uri.EscapeDataString(metricaId)}", ct), ct);

    public Task<ModoKemDto> ObtenerModoAsync(CancellationToken ct = default) =>
        EnviarAsync<ModoKemDto>(() => http.GetAsync("api/v1/configuracion/modo", ct), ct);

    public Task<IReadOnlyList<EvaluacionRecibidaDto>> ListarRecibidasAsync(int limite = 50, CancellationToken ct = default) =>
        EnviarAsync<IReadOnlyList<EvaluacionRecibidaDto>>(() => http.GetAsync($"api/v1/ejecuciones/recibidas?limite={limite}", ct), ct);

    /// <summary>Origen externo (fase previa) y módulos vinculados de la ejecución; null si se creó en KEM (incremento 9).</summary>
    public async Task<VinculoEjecucionDto?> ObtenerVinculoAsync(Guid id, CancellationToken ct = default)
    {
        HttpResponseMessage r;
        try
        {
            r = await http.GetAsync($"api/v1/ejecuciones/{id}/vinculo", ct);
        }
        catch (HttpRequestException)
        {
            throw new ErrorApiKem("No se pudo conectar con la API de KEM. Verifica que KEM.Api esté en ejecución.");
        }
        using (r)
        {
            if (r.StatusCode == System.Net.HttpStatusCode.NoContent) return null;
            if (!r.IsSuccessStatusCode) throw new ErrorApiKem($"La API respondió con el estado {(int)r.StatusCode}.", (int)r.StatusCode);
            return await r.Content.ReadFromJsonAsync<VinculoEjecucionDto>(Json, ct);
        }
    }

    // ───────────── Revisión de funciones (ULe-1-G, UAp-1-G) ─────────────

    private static string Ruta(Guid id, string metricaId, string sufijo = "") =>
        $"api/v1/ejecuciones/{id}/metricas/{Uri.EscapeDataString(metricaId)}/revision-funciones{sufijo}";

    public Task<EvaluacionRevisionFuncionesDto> ObtenerRevisionFuncionesAsync(Guid id, string m, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.GetAsync(Ruta(id, m), ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> ImportarInventarioAsync(Guid id, string m, string texto, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PostAsJsonAsync(Ruta(id, m, "/inventario"), new ImportarInventarioSolicitud(texto), Json, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> PrecargarInventarioAsync(Guid id, string m, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PostAsync(Ruta(id, m, "/inventario/demostracion"), null, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> ExtraerInventarioDesdeSrsAsync(Guid id, string m, byte[] contenido, string nombre, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PostAsync(Ruta(id, m, "/extraccion-srs"), Archivo(contenido, nombre), ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> EditarFuncionAsync(Guid id, string m, Guid funcionId, EditarFuncionSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PutAsJsonAsync(Ruta(id, m, $"/funciones/{funcionId}"), s, Json, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> QuitarFuncionAsync(Guid id, string m, Guid funcionId, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.DeleteAsync(Ruta(id, m, $"/funciones/{funcionId}"), ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> VerificarFuncionAsync(Guid id, string m, Guid funcionId, bool implementada, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PutAsJsonAsync(Ruta(id, m, $"/funciones/{funcionId}/verificacion"), new VerificacionFuncionSolicitud(implementada), Json, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> RevisarFuncionAsync(Guid id, string m, Guid funcionId, RevisionFuncionSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PutAsJsonAsync(Ruta(id, m, $"/funciones/{funcionId}/revision"), s, Json, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> NavegarRevisionFuncionesAsync(Guid id, string m, int paso, int? indice, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PutAsJsonAsync(Ruta(id, m, "/navegacion"), new NavegacionInternaSolicitud(paso, indice), Json, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> MarcarIndicacionesVistasAsync(Guid id, string m, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PostAsync(Ruta(id, m, "/indicaciones-vistas"), null, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> CargarDocumentoAsync(Guid id, string m, byte[] contenido, string nombre, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PostAsync(Ruta(id, m, "/documento"), Archivo(contenido, nombre), ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> ConfirmarDocumentoAsync(Guid id, string m, bool confirmado, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PutAsJsonAsync(Ruta(id, m, "/documento/confirmacion"), new ConfirmacionDocumentoSolicitud(confirmado), Json, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> UsarEnlaceDocumentacionAsync(Guid id, string m, string nombre, string url, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PutAsJsonAsync(Ruta(id, m, "/documentacion/enlace"), new EnlaceDocumentacionSolicitud(nombre, url), Json, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> CambiarModalidadDocumentacionAsync(Guid id, string m, ModalidadDocumentacion modalidad, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PutAsJsonAsync(Ruta(id, m, "/documentacion/modalidad"), new ModalidadDocumentacionSolicitud(modalidad), Json, ct), ct);

    public Task<EvaluacionRevisionFuncionesDto> ReiniciarRevisionFuncionesAsync(Guid id, string m, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionRevisionFuncionesDto>(() => http.PostAsync(Ruta(id, m, "/reinicio"), null, ct), ct);

    // ───────────── Procedimientos de medición (incrementos 4–6) ─────────────

    private static string RutaProcedimiento(Guid id, string metricaId, string sufijo = "") =>
        $"api/v1/ejecuciones/{id}/metricas/{Uri.EscapeDataString(metricaId)}/procedimiento{sufijo}";

    public Task<TDto> ObtenerProcedimientoAsync<TDto>(Guid id, string metricaId, CancellationToken ct = default) =>
        EnviarAsync<TDto>(() => http.GetAsync(RutaProcedimiento(id, metricaId), ct), ct);

    /// <summary>Catálogo de consulta de las métricas de revisión priorizada.</summary>
    public Task<CatalogoRevisionDto> ObtenerCatalogoRevisionAsync(Guid id, string metricaId, string categoria, string texto, int pagina,
        CancellationToken ct = default) =>
        EnviarAsync<CatalogoRevisionDto>(() => http.GetAsync(RutaProcedimiento(id, metricaId,
            $"/catalogo?categoria={Uri.EscapeDataString(categoria)}&texto={Uri.EscapeDataString(texto)}&pagina={pagina}"), ct), ct);

    /// <summary>Acción polimórfica: se serializa como su tipo base para incluir el discriminador «tipo».</summary>
    public Task<TDto> EjecutarAccionAsync<TDto, TAccion>(Guid id, string metricaId, TAccion accion, CancellationToken ct = default)
        where TAccion : class =>
        EnviarAsync<TDto>(() => http.PostAsJsonAsync(RutaProcedimiento(id, metricaId, "/acciones"), accion, Json, ct), ct);

    public Task<TDto> EjecutarAccionConImagenAsync<TDto, TAccion>(Guid id, string metricaId, TAccion accion, byte[] contenido, string nombre,
        CancellationToken ct = default) where TAccion : class =>
        EnviarAsync<TDto>(() =>
        {
            var form = Archivo(contenido, nombre);
            form.Add(new StringContent(JsonSerializer.Serialize(accion, Json), System.Text.Encoding.UTF8), "accion");
            return http.PostAsync(RutaProcedimiento(id, metricaId, "/acciones/imagen"), form, ct);
        }, ct);

    /// <summary>Ficha o imagen de un procedimiento para los endpoints de descarga de la Web.</summary>
    public async Task<(byte[] Contenido, string TipoContenido, string? Nombre)> DescargarProcedimientoAsync(Guid id, string metricaId, string sufijo, CancellationToken ct = default)
    {
        HttpResponseMessage r;
        try { r = await http.GetAsync(RutaProcedimiento(id, metricaId, sufijo), ct); }
        catch (HttpRequestException) { throw new ErrorApiKem("No se pudo conectar con la API de KEM."); }
        using (r)
        {
            if (!r.IsSuccessStatusCode) throw new ErrorApiKem($"La API respondió con el estado {(int)r.StatusCode}.", (int)r.StatusCode);
            return (await r.Content.ReadAsByteArrayAsync(ct),
                r.Content.Headers.ContentType?.ToString() ?? "application/octet-stream",
                r.Content.Headers.ContentDisposition?.FileNameStar ?? r.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        }
    }

    /// <summary>Contenido binario (documento o ficha) para los endpoints de descarga de la Web.</summary>
    public async Task<(byte[] Contenido, string TipoContenido, string? Nombre)> DescargarAsync(Guid id, string m, string recurso, CancellationToken ct = default)
    {
        var sufijo = recurso switch
        {
            "documento" => "/documento/contenido",
            "srs-extraccion" => "/documento/contenido?srsExtraccion=true",
            "ficha" => "/ficha",
            "srs-referencia" => "/srs-referencia",
            _ => throw new ErrorApiKem("Recurso no válido.", 404)
        };
        HttpResponseMessage r;
        try { r = await http.GetAsync(Ruta(id, m, sufijo), ct); }
        catch (HttpRequestException) { throw new ErrorApiKem("No se pudo conectar con la API de KEM."); }
        using (r)
        {
            if (!r.IsSuccessStatusCode) throw new ErrorApiKem($"La API respondió con el estado {(int)r.StatusCode}.", (int)r.StatusCode);
            return (await r.Content.ReadAsByteArrayAsync(ct),
                r.Content.Headers.ContentType?.ToString() ?? "application/octet-stream",
                r.Content.Headers.ContentDisposition?.FileNameStar ?? r.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        }
    }

    private static MultipartFormDataContent Archivo(byte[] contenido, string nombre)
    {
        var form = new MultipartFormDataContent();
        var parte = new ByteArrayContent(contenido);
        parte.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        form.Add(parte, "archivo", nombre);
        return form;
    }

    private static async Task<T> EnviarAsync<T>(Func<Task<HttpResponseMessage>> enviar, CancellationToken ct)
    {
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await enviar();
        }
        catch (HttpRequestException)
        {
            throw new ErrorApiKem("No se pudo conectar con la API de KEM. Verifica que KEM.Api esté en ejecución.");
        }

        using (respuesta)
        {
            if (respuesta.IsSuccessStatusCode)
                return await respuesta.Content.ReadFromJsonAsync<T>(Json, ct)
                       ?? throw new ErrorApiKem("La API devolvió una respuesta vacía.");

            string mensaje = $"La API respondió con el estado {(int)respuesta.StatusCode}.";
            IReadOnlyList<string>? afectadas = null;
            try
            {
                var problema = await respuesta.Content.ReadFromJsonAsync<ProblemaApi>(Json, ct);
                if (!string.IsNullOrWhiteSpace(problema?.Detail)) mensaje = problema.Detail;
                else if (!string.IsNullOrWhiteSpace(problema?.Title)) mensaje = problema.Title;
                afectadas = problema?.MetricasAfectadas;
            }
            catch (JsonException) { /* cuerpo no ProblemDetails */ }
            catch (NotSupportedException) { /* sin contenido JSON */ }

            throw new ErrorApiKem(mensaje, (int)respuesta.StatusCode, afectadas);
        }
    }

    private sealed record ProblemaApi(string? Title, string? Detail, int? Status, IReadOnlyList<string>? MetricasAfectadas);
}
