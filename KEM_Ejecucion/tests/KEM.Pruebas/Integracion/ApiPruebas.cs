using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Seleccion;

namespace KEM.Pruebas.Integracion;

public sealed class ApiPruebas(FabricaApiKem fabrica) : IClassFixture<FabricaApiKem>
{
    private static readonly JsonSerializerOptions Json = OpcionesJsonKem.Crear();
    private readonly HttpClient cliente = fabrica.CreateClient();
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Catalogo_devuelve_cuatro_subcaracteristicas_y_disponibilidad_real()
    {
        var catalogo = await cliente.GetFromJsonAsync<CatalogoDto>("/api/v1/catalogo", Json, Ct);

        Assert.NotNull(catalogo);
        Assert.Equal("v1", catalogo.VersionContrato);
        Assert.Equal(4, catalogo.Subcaracteristicas.Count);
        // Solo las métricas con procedimiento .NET completo figuran como implementadas (las demás conservan su disponibilidad real).
        Assert.Equal(MetricasImplementadas.Ids, catalogo.Subcaracteristicas.SelectMany(s => s.Metricas)
            .Where(m => m.Disponibilidad == DisponibilidadMetrica.Implementada).Select(m => m.Id).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Detalle_de_metrica_incluye_introduccion_literal()
    {
        var d = await cliente.GetFromJsonAsync<MetricaDetalleDto>("/api/v1/catalogo/metricas/UOp-8-S", Json, Ct);

        Assert.NotNull(d?.Introduccion);
        Assert.Equal("Consistencia de la apariencia", d.Introduccion.Titulo);
        Assert.Equal("X = 1 − A/B", d.Introduccion.Formula?.Expresion);
    }

    [Fact]
    public async Task Metrica_inexistente_devuelve_problem_details_404()
    {
        var r = await cliente.GetAsync("/api/v1/catalogo/metricas/ZZ-9-X", Ct);

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Crear_guardar_y_reanudar_seleccion()
    {
        var creada = await CrearAsync("Producto sintético");
        Assert.Empty(creada.Metricas);
        Assert.False(creada.Resumen.PuedeIniciarEjecucion);

        var solicitud = new GuardarSeleccionSolicitud(
            [CodigoSubcaracteristica.Operability],
            ["UOp-1-G", "UOp-2-G", "UOp-3-S"]); // UOp-4-S…UOp-9-S desmarcadas
        var r = await cliente.PutAsJsonAsync($"/api/v1/ejecuciones/{creada.Id}/seleccion", solicitud, Json, Ct);
        r.EnsureSuccessStatusCode();

        var reanudada = await cliente.GetFromJsonAsync<EjecucionDto>($"/api/v1/ejecuciones/{creada.Id}", Json, Ct);
        Assert.NotNull(reanudada);
        Assert.Equal("Producto sintético", reanudada.Contexto.ProductoSoftware);
        Assert.Equal(["UOp-1-G", "UOp-2-G", "UOp-3-S"], reanudada.Metricas);
        var sub = reanudada.Resumen.PorSubcaracteristica.Single(s => s.Codigo == CodigoSubcaracteristica.Operability);
        Assert.Equal(EstadoSeleccionSubcaracteristica.Parcial, sub.Estado);
        Assert.False(reanudada.Resumen.ContienePendientes); // desde 2026.12-inc8 las 17 métricas están implementadas
        Assert.True(reanudada.Resumen.PuedeIniciarEjecucion); // UOp-1-G y UOp-2-G implementadas desde el incremento 7
    }

    [Fact]
    public async Task Seleccion_incoherente_devuelve_422()
    {
        var creada = await CrearAsync("Producto sintético");
        var solicitud = new GuardarSeleccionSolicitud([], ["UOp-5-S"]); // métrica sin su subcaracterística

        var r = await cliente.PutAsJsonAsync($"/api/v1/ejecuciones/{creada.Id}/seleccion", solicitud, Json, Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Crear_sin_producto_devuelve_422()
    {
        var r = await cliente.PostAsJsonAsync("/api/v1/ejecuciones", new CrearEjecucionSolicitud(" ", null, null), Json, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
    }

    [Fact]
    public async Task Ejecucion_inexistente_devuelve_404()
    {
        var r = await cliente.GetAsync($"/api/v1/ejecuciones/{Guid.NewGuid()}", Ct);
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Documento_openapi_y_salud_disponibles()
    {
        var openApi = await cliente.GetAsync("/openapi/v1.json", Ct);
        openApi.EnsureSuccessStatusCode();
        var texto = await openApi.Content.ReadAsStringAsync(Ct);
        Assert.Contains("/api/v1/ejecuciones/{id}/seleccion", texto);

        var salud = await cliente.GetAsync("/health", Ct);
        Assert.Equal(HttpStatusCode.OK, salud.StatusCode);
    }

    private async Task<EjecucionDto> CrearAsync(string producto)
    {
        var r = await cliente.PostAsJsonAsync("/api/v1/ejecuciones", new CrearEjecucionSolicitud(producto, null, "Evaluador de prueba"), Json, Ct);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<EjecucionDto>(Json, Ct))!;
    }
}
