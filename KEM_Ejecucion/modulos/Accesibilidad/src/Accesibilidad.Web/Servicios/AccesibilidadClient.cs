using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Accesibilidad.Web.Servicios;

/// <summary>Resultado de una llamada: el valor si fue exitosa, o el ProblemDetails de la API.</summary>
public sealed class RespuestaApi<T>
{
    public T? Valor { get; init; }
    public ProblemaApi? Problema { get; init; }
    public int CodigoEstado { get; init; }
    public bool Exito => Problema is null;

    /// <summary>422 con lista de pendientes (regla D8): no es un error fatal, faltan respuestas.</summary>
    public bool TienePendientes => CodigoEstado == (int)HttpStatusCode.UnprocessableEntity && Problema?.Pendientes is not null;
}

/// <summary>
/// Cliente tipado de Accesibilidad.Api. La URL base viene de "ApiBaseUrl" (appsettings.json) y se asigna al
/// registrar el HttpClient; las páginas nunca escriben URLs.
/// </summary>
public sealed class AccesibilidadClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http;

    public AccesibilidadClient(HttpClient http) => _http = http;

    public Uri? UrlBase => _http.BaseAddress;

    // ---- Evaluaciones ----

    public Task<RespuestaApi<List<EvaluacionResumenDto>>> ListarEvaluacionesAsync(CancellationToken ct = default) =>
        EnviarAsync<List<EvaluacionResumenDto>>(() => _http.GetAsync("evaluaciones", ct), ct);

    public Task<RespuestaApi<EvaluacionDto>> CrearEvaluacionAsync(CrearEvaluacionSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionDto>(() => _http.PostAsJsonAsync("evaluaciones", s, Json, ct), ct);

    public Task<RespuestaApi<EvaluacionDto>> ObtenerEvaluacionAsync(Guid id, CancellationToken ct = default) =>
        EnviarAsync<EvaluacionDto>(() => _http.GetAsync($"evaluaciones/{id}", ct), ct);

    // ---- Catálogo ----

    public Task<RespuestaApi<List<CriterioDto>>> ListarCriteriosAsync(string? nivel = null, string? perfil = null, CancellationToken ct = default)
    {
        var filtros = new List<string>();
        if (!string.IsNullOrWhiteSpace(nivel)) filtros.Add("nivel=" + Uri.EscapeDataString(nivel));
        if (!string.IsNullOrWhiteSpace(perfil)) filtros.Add("perfil=" + Uri.EscapeDataString(perfil));
        var ruta = "catalogo/criterios" + (filtros.Count > 0 ? "?" + string.Join("&", filtros) : "");
        return EnviarAsync<List<CriterioDto>>(() => _http.GetAsync(ruta, ct), ct);
    }

    /// <summary>GET /catalogo/criterios-por-perfil: criterios por perfil para cada etiqueta del nivel objetivo.</summary>
    public Task<RespuestaApi<List<ConteoCriteriosObjetivoDto>>> ContarCriteriosPorPerfilAsync(CancellationToken ct = default) =>
        EnviarAsync<List<ConteoCriteriosObjetivoDto>>(() => _http.GetAsync("catalogo/criterios-por-perfil", ct), ct);

    // ---- Funciones ----

    public Task<RespuestaApi<FuncionDto>> AgregarFuncionAsync(Guid id, AgregarFuncionSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<FuncionDto>(() => _http.PostAsJsonAsync($"evaluaciones/{id}/funciones", s, Json, ct), ct);

    /// <summary>PATCH con cuerpo {"accion":"descartar"}.</summary>
    public Task<RespuestaApi<FuncionDto>> DescartarFuncionAsync(Guid id, string funcionId, CancellationToken ct = default) =>
        AccionFuncionAsync(id, funcionId, "descartar", ct);

    /// <summary>PATCH con cuerpo {"accion":"confirmar"}.</summary>
    public Task<RespuestaApi<FuncionDto>> ConfirmarFuncionAsync(Guid id, string funcionId, CancellationToken ct = default) =>
        AccionFuncionAsync(id, funcionId, "confirmar", ct);

    /// <summary>
    /// POST multipart (campo "archivo") a /funciones/extraer. Devuelve la propuesta del extractor sin crear funciones.
    /// </summary>
    public Task<RespuestaApi<ResultadoExtraccionDto>> ExtraerFuncionesAsync(
        Guid id, byte[] contenido, string nombreArchivo, string? tipoMime, CancellationToken ct = default) =>
        EnviarAsync<ResultadoExtraccionDto>(async () =>
        {
            using var formulario = new MultipartFormDataContent();
            var archivo = new ByteArrayContent(contenido);
            archivo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(
                string.IsNullOrWhiteSpace(tipoMime) ? "application/octet-stream" : tipoMime);
            formulario.Add(archivo, "archivo", nombreArchivo);
            return await _http.PostAsync($"evaluaciones/{id}/funciones/extraer", formulario, ct);
        }, ct);

    /// <summary>POST /funciones/importar con el contrato de la sección 7 (p. ej. la propuesta revisada).</summary>
    public Task<RespuestaApi<ResultadoImportacionDto>> ImportarFuncionesAsync(Guid id, ImportacionFuncionesDto s, CancellationToken ct = default) =>
        EnviarAsync<ResultadoImportacionDto>(() => _http.PostAsJsonAsync($"evaluaciones/{id}/funciones/importar", s, Json, ct), ct);

    /// <summary>PATCH accion = editar: cambia nombre y descripción; la API no toca el id, el estado ni las respuestas.</summary>
    public Task<RespuestaApi<FuncionDto>> EditarFuncionAsync(
        Guid id, string funcionId, string nombre, string descripcion, CancellationToken ct = default) =>
        EnviarAsync<FuncionDto>(() => _http.PatchAsJsonAsync(
            $"evaluaciones/{id}/funciones/{Uri.EscapeDataString(funcionId)}",
            new ActualizarFuncionSolicitud { Accion = "editar", Nombre = nombre, Descripcion = descripcion }, Json, ct), ct);

    private Task<RespuestaApi<FuncionDto>> AccionFuncionAsync(Guid id, string funcionId, string accion, CancellationToken ct) =>
        EnviarAsync<FuncionDto>(() => _http.PatchAsJsonAsync(
            $"evaluaciones/{id}/funciones/{Uri.EscapeDataString(funcionId)}",
            new ActualizarFuncionSolicitud { Accion = accion }, Json, ct), ct);

    // ---- Idiomas y respuestas ----

    public Task<RespuestaApi<List<IdiomaDto>>> ActualizarIdiomasAsync(Guid id, LoteIdiomasSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<List<IdiomaDto>>(() => _http.PutAsJsonAsync($"evaluaciones/{id}/idiomas", s, Json, ct), ct);

    public Task<RespuestaApi<ResultadoLoteRespuestasDto>> RegistrarRespuestasAsync(Guid id, LoteRespuestasSolicitud s, CancellationToken ct = default) =>
        EnviarAsync<ResultadoLoteRespuestasDto>(() => _http.PutAsJsonAsync($"evaluaciones/{id}/respuestas", s, Json, ct), ct);

    /// <summary>Tiempo estimado de la evaluación completa según la prueba piloto (lo usa el modal "Antes de comenzar").</summary>
    public Task<RespuestaApi<TiempoEstimadoDto>> ObtenerTiempoEstimadoAsync(Guid id, CancellationToken ct = default) =>
        EnviarAsync<TiempoEstimadoDto>(() => _http.GetAsync($"evaluaciones/{id}/tiempo-estimado", ct), ct);

    public Task<RespuestaApi<PendientesDto>> ObtenerPendientesAsync(Guid id, CancellationToken ct = default) =>
        EnviarAsync<PendientesDto>(() => _http.GetAsync($"evaluaciones/{id}/pendientes", ct), ct);

    // ---- Resultados y reporte ----

    /// <summary>422 llega en <see cref="RespuestaApi{T}.Problema"/> con la lista de pendientes (ver TienePendientes).</summary>
    public Task<RespuestaApi<ResultadoMetricasDto>> ObtenerResultadosAsync(Guid id, CancellationToken ct = default) =>
        EnviarAsync<ResultadoMetricasDto>(() => _http.GetAsync($"evaluaciones/{id}/resultados", ct), ct);

    public Task<RespuestaApi<ReporteDto>> ObtenerReporteAsync(Guid id, CancellationToken ct = default) =>
        EnviarAsync<ReporteDto>(() => _http.GetAsync($"evaluaciones/{id}/reporte?formato=json", ct), ct);

    /// <summary>Enlace de descarga directa del CSV (lo abre el navegador contra la API).</summary>
    public string? UrlReporteCsv(Guid id) =>
        _http.BaseAddress is null ? null : new Uri(_http.BaseAddress, $"evaluaciones/{id}/reporte?formato=csv").ToString();

    // ---- Infraestructura ----

    private async Task<RespuestaApi<T>> EnviarAsync<T>(Func<Task<HttpResponseMessage>> enviar, CancellationToken ct)
    {
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await enviar();
        }
        catch (HttpRequestException ex)
        {
            return Fallo<T>(0, "No se pudo conectar con la API.",
                $"Verifique que Accesibilidad.Api esté en ejecución en {_http.BaseAddress} ({ex.Message}).");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return Fallo<T>(0, "La API no respondió a tiempo.", $"Tiempo de espera agotado contra {_http.BaseAddress}.");
        }

        using (respuesta)
        {
            var codigo = (int)respuesta.StatusCode;
            try
            {
                if (respuesta.IsSuccessStatusCode)
                {
                    var valor = await respuesta.Content.ReadFromJsonAsync<T>(Json, ct);
                    return new RespuestaApi<T> { Valor = valor, CodigoEstado = codigo };
                }

                var tipo = respuesta.Content.Headers.ContentType?.MediaType ?? "";
                if (tipo.Contains("json", StringComparison.OrdinalIgnoreCase))
                {
                    var problema = await respuesta.Content.ReadFromJsonAsync<ProblemaApi>(Json, ct);
                    if (problema is not null)
                    {
                        problema.Status ??= codigo;
                        return new RespuestaApi<T> { Problema = problema, CodigoEstado = codigo };
                    }
                }

                var texto = await respuesta.Content.ReadAsStringAsync(ct);
                return Fallo<T>(codigo, $"La API respondió {codigo} {respuesta.ReasonPhrase}.", string.IsNullOrWhiteSpace(texto) ? null : texto);
            }
            catch (JsonException ex)
            {
                return Fallo<T>(codigo, "La respuesta de la API no tiene el formato esperado.", ex.Message);
            }
        }
    }

    private static RespuestaApi<T> Fallo<T>(int codigo, string titulo, string? detalle) => new()
    {
        CodigoEstado = codigo,
        Problema = new ProblemaApi { Title = titulo, Detail = detalle, Status = codigo == 0 ? null : codigo },
    };
}
