using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.Comun;
using KEM.Web.Clientes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace KEM.Web.Components.Metricas;

/// <summary>
/// Base de los flujos Blazor de los procedimientos de los incrementos 4–6. Conserva las garantías corregidas en I-01:
/// el estado local pertenece a UNA (ejecución, métrica) («generacion» descarta respuestas de otra métrica) y las
/// acciones se encolan (SemaphoreSlim) en lugar de perderse. Los cálculos llegan ya hechos desde la API (Dominio).
/// </summary>
public abstract class FlujoProcedimientoBase<TDto, TAccion> : ComponentBase, IDisposable
    where TDto : class
    where TAccion : class
{
    [Parameter, EditorRequired] public Guid EjecucionId { get; set; }
    [Parameter, EditorRequired] public string MetricaId { get; set; } = "";
    [Parameter, EditorRequired] public NavegacionMetricaDto Navegacion { get; set; } = default!;
    [Parameter] public EventCallback<EstadoMetricaEjecucion> OnEstadoCambiado { get; set; }

    [Inject] protected ClienteKemApi Api { get; set; } = default!;
    [Inject] protected IJSRuntime JS { get; set; } = default!;

    protected TDto? Dto { get; private set; }
    protected string? Error { get; set; }
    /// <summary>Aviso breve tras una acción (equivale al «toast» del prototipo).</summary>
    protected string? Aviso { get; set; }
    protected bool Ocupado => pendientes > 0;
    protected bool IndicacionesAbiertas { get; set; }

    private readonly SemaphoreSlim cola = new(1, 1);
    private int pendientes;
    private int generacion;
    private string? claveCargada;
    protected readonly string Prefijo = $"pm-{Guid.NewGuid():N}";

    protected string Id(string sufijo) => $"{Prefijo}-{sufijo}";
    protected string RutaPanel => $"/ejecuciones/{EjecucionId}/panel";
    protected string RutaFicha => $"/descargas/ejecuciones/{EjecucionId}/procedimientos/{Uri.EscapeDataString(MetricaId)}/ficha";

    protected string UrlImagen(ImagenRef? r) => r is null ? "" :
        $"/descargas/ejecuciones/{EjecucionId}/procedimientos/{Uri.EscapeDataString(MetricaId)}/imagenes/{r.Origen}/{Uri.EscapeDataString(r.Clave)}";

    protected abstract EncabezadoProcedimientoDto Encabezado(TDto dto);
    protected abstract bool IndicacionesVistas(TDto dto);
    protected abstract TAccion AccionIndicacionesVistas();
    /// <summary>Mensaje devuelto por la API para la última acción (toast).</summary>
    protected virtual string? MensajeDe(TDto dto) => null;
    /// <summary>Limpia el estado de interfaz propio del flujo (formularios, diálogos, selección).</summary>
    protected virtual void ReiniciarEstadoLocal() { }
    protected virtual void AlCargar() { }

    protected override async Task OnParametersSetAsync()
    {
        var clave = $"{EjecucionId:N}/{MetricaId}";
        if (clave == claveCargada) return;
        claveCargada = clave;
        var gen = ++generacion;
        Dto = null;
        Error = null;
        Aviso = null;
        IndicacionesAbiertas = false;
        ReiniciarEstadoLocal();
        try
        {
            var leido = await Api.ObtenerProcedimientoAsync<TDto>(EjecucionId, MetricaId);
            if (gen != generacion) return;
            Dto = leido;
            IndicacionesAbiertas = !IndicacionesVistas(leido);
            AlCargar();
        }
        catch (ErrorApiKem ex) { if (gen == generacion) Error = ex.Message; }
    }

    public void Dispose()
    {
        generacion++;
        GC.SuppressFinalize(this);
    }

    protected Task<bool> EjecutarAsync(TAccion accion, Action<string>? alFallar = null) =>
        EnviarAsync(() => Api.EjecutarAccionAsync<TDto, TAccion>(EjecucionId, MetricaId, accion), alFallar);

    protected Task<bool> EjecutarConImagenAsync(TAccion accion, byte[] contenido, string nombre, Action<string>? alFallar = null) =>
        EnviarAsync(() => Api.EjecutarAccionConImagenAsync<TDto, TAccion>(EjecucionId, MetricaId, accion, contenido, nombre), alFallar);

    /// <summary>Lee una imagen elegida (PNG/JPG/WEBP ≤ 12 MB; el contenido lo valida la API).</summary>
    protected async Task<(byte[] Contenido, string Nombre)?> LeerImagenAsync(IBrowserFile archivo)
    {
        const long maximo = 12 * 1024 * 1024;
        if (archivo.Size == 0 || archivo.Size > maximo)
        {
            Error = "Selecciona PNG, JPG o WEBP de hasta 12 MB.";
            return null;
        }
        using var ms = new MemoryStream((int)archivo.Size);
        await using var s = archivo.OpenReadStream(maximo);
        await s.CopyToAsync(ms);
        return (ms.ToArray(), archivo.Name);
    }

    private async Task<bool> EnviarAsync(Func<Task<TDto>> enviar, Action<string>? alFallar)
    {
        var gen = generacion;
        pendientes++;
        await cola.WaitAsync();
        try
        {
            if (gen != generacion) return false;
            Error = null;
            var anterior = Dto is null ? (EstadoMetricaEjecucion?)null : Encabezado(Dto).Estado;
            var nuevo = await enviar();
            if (gen != generacion) return false;
            Dto = nuevo;
            Aviso = MensajeDe(nuevo);
            var estado = Encabezado(nuevo).Estado;
            if (estado != anterior) await OnEstadoCambiado.InvokeAsync(estado);
            return true;
        }
        catch (ErrorApiKem ex)
        {
            if (gen != generacion) return false;
            if (alFallar is null) Error = ex.Message; else alFallar(ex.Message);
            return false;
        }
        finally
        {
            pendientes--;
            cola.Release();
        }
    }

    protected void AbrirIndicaciones() => IndicacionesAbiertas = true;

    protected async Task CerrarIndicacionesAsync()
    {
        IndicacionesAbiertas = false;
        if (Dto is not null && !IndicacionesVistas(Dto)) await EjecutarAsync(AccionIndicacionesVistas());
    }

    /// <summary>Enfoca un elemento por id (como navigate(step, focus) de los prototipos).</summary>
    /// <summary>«Imprimir» / «Imprimir / PDF» de los prototipos (<c>window.print</c>).</summary>
    protected async Task ImprimirAsync()
    {
        try { await JS.InvokeVoidAsync("print"); }
        catch (JSException) { }
    }

    protected async Task EnfocarAsync(string id)
    {
        try { await JS.InvokeVoidAsync("kemEnfocar", id); }
        catch (JSException) { }
        catch (JSDisconnectedException) { }
    }
}
