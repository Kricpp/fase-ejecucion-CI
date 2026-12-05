using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Servicios;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using Microsoft.Extensions.DependencyInjection;

namespace KEM.Pruebas.Integracion;

public sealed class NucleoEjecucionPruebas(FabricaApiKemConEstrategias fabrica) : IClassFixture<FabricaApiKemConEstrategias>
{
    private static readonly JsonSerializerOptions Json = OpcionesJsonKem.Crear();
    private readonly HttpClient cliente = fabrica.CreateClient();
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Learnability = ["ULe-1-G", "ULe-2-S", "ULe-3-S", "ULe-4-S"];
    /// <summary>Desde UOp-3-S (2026.12-inc8) las 17 métricas están implementadas; «no implementada» se prueba en PanelEjecucionPruebas.</summary>
    private static readonly string[] Operabilidad = ["UOp-1-G", "UOp-2-G", "UOp-3-S", "UOp-4-S"];

    [Fact]
    public async Task Panel_refleja_estados_progreso_y_orden_de_navegacion()
    {
        var id = await CrearConSeleccionAsync(Operabilidad, CodigoSubcaracteristica.Operability);

        var panel = await cliente.GetFromJsonAsync<PanelEjecucionDto>($"/api/v1/ejecuciones/{id}/panel", Json, Ct);

        Assert.NotNull(panel);
        var sub = Assert.Single(panel.Subcaracteristicas);
        Assert.Equal(CodigoSubcaracteristica.Operability, sub.Codigo);
        Assert.Equal(["UOp-1-G", "UOp-2-G", "UOp-3-S", "UOp-4-S"], panel.OrdenNavegacion);
        Assert.Equal("UOp-1-G", panel.SugeridaParaReanudar);
        Assert.Equal(new ProgresoEjecucion(4, 4, 0, 0, 0, 5), panel.Total); // UOp-5-S…UOp-9-S desmarcadas
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, sub.Metricas.Single(m => m.Id == "UOp-3-S").Estado);
    }

    [Fact]
    public async Task Navegacion_de_metrica_da_anterior_siguiente_y_bloquea_las_no_seleccionadas()
    {
        var id = await CrearConSeleccionAsync(Operabilidad, CodigoSubcaracteristica.Operability);

        var primera = await NavegacionAsync(id, "UOp-1-G");
        Assert.True(primera.Ejecutable);
        Assert.Null(primera.Anterior);
        Assert.Equal("UOp-2-G", primera.Siguiente);
        Assert.Equal((1, 4), (primera.Posicion, primera.TotalNavegables));

        var uop3 = await NavegacionAsync(id, "UOp-3-S"); // implementada en 2026.12-inc8
        Assert.True(uop3.Ejecutable);
        Assert.Equal(("UOp-2-G", "UOp-4-S"), (uop3.Anterior, uop3.Siguiente));

        var fuera = await NavegacionAsync(id, "ULe-2-S");
        Assert.Null(fuera.Estado);
        Assert.False(fuera.Ejecutable);
    }

    [Fact]
    public async Task Excluir_metrica_con_avance_devuelve_409_y_confirmado_conserva_el_avance()
    {
        var id = await CrearConSeleccionAsync(Learnability);
        await using (var scope = fabrica.Services.CreateAsyncScope())
        {
            var servicio = scope.ServiceProvider.GetRequiredService<ServicioEjecuciones>();
            await servicio.RegistrarProgresoAsync(id, "ULe-1-G", EstadoProgreso.EnProgreso, null, Ct);
        }

        var sinUle1 = new GuardarSeleccionSolicitud([CodigoSubcaracteristica.Learnability], ["ULe-2-S", "ULe-3-S", "ULe-4-S"]);
        var conflicto = await cliente.PutAsJsonAsync($"/api/v1/ejecuciones/{id}/seleccion", sinUle1, Json, Ct);
        Assert.Equal(HttpStatusCode.Conflict, conflicto.StatusCode);
        var problema = await conflicto.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("ULe-1-G", problema.GetProperty("metricasAfectadas")[0].GetString());

        var confirmado = await cliente.PutAsJsonAsync($"/api/v1/ejecuciones/{id}/seleccion", sinUle1 with { ConfirmarCambiosConResultados = true }, Json, Ct);
        confirmado.EnsureSuccessStatusCode();

        var panel = await cliente.GetFromJsonAsync<PanelEjecucionDto>($"/api/v1/ejecuciones/{id}/panel", Json, Ct);
        var ule1 = panel!.Subcaracteristicas.Single().Metricas.Single(m => m.Id == "ULe-1-G");
        Assert.Equal(EstadoMetricaEjecucion.Excluida, ule1.Estado);
        Assert.True(ule1.TieneAvanceConservado);

        // Reselección: el avance persistido reaparece.
        (await cliente.PutAsJsonAsync($"/api/v1/ejecuciones/{id}/seleccion",
            new GuardarSeleccionSolicitud([CodigoSubcaracteristica.Learnability], Learnability), Json, Ct)).EnsureSuccessStatusCode();
        panel = await cliente.GetFromJsonAsync<PanelEjecucionDto>($"/api/v1/ejecuciones/{id}/panel", Json, Ct);
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, panel!.Subcaracteristicas.Single().Metricas.Single(m => m.Id == "ULe-1-G").Estado);
        Assert.Equal("ULe-1-G", panel.SugeridaParaReanudar);
    }

    [Fact]
    public async Task No_aplicable_se_rechaza_si_la_metrica_no_lo_permite()
    {
        var id = await CrearConSeleccionAsync(Learnability);
        await using var scope = fabrica.Services.CreateAsyncScope();
        var servicio = scope.ServiceProvider.GetRequiredService<ServicioEjecuciones>();

        await Assert.ThrowsAsync<KEM.Dominio.ErrorDominio>(() =>
            servicio.RegistrarProgresoAsync(id, "ULe-4-S", EstadoProgreso.NoAplicable, "motivo", Ct));
    }

    [Fact]
    public async Task Listado_de_recientes_permite_reanudar()
    {
        var id = await CrearConSeleccionAsync(Operabilidad, CodigoSubcaracteristica.Operability);

        var lista = await cliente.GetFromJsonAsync<List<EjecucionResumenDto>>("/api/v1/ejecuciones?limite=50", Json, Ct)
                    ?? throw new InvalidOperationException("Respuesta vacía.");

        var item = Assert.Single(lista, x => x.Id == id);
        Assert.Equal((4, 4, 0), (item.MetricasSeleccionadas, item.MetricasEjecutables, item.MetricasCompletadas));
        Assert.True(lista.Zip(lista.Skip(1)).All(p => p.First.ActualizadaEn >= p.Second.ActualizadaEn));
    }

    [Fact]
    public async Task Panel_de_ejecucion_inexistente_devuelve_404()
    {
        var r = await cliente.GetAsync($"/api/v1/ejecuciones/{Guid.NewGuid()}/panel", Ct);
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    private async Task<NavegacionMetricaDto> NavegacionAsync(Guid id, string metrica) =>
        (await cliente.GetFromJsonAsync<NavegacionMetricaDto>($"/api/v1/ejecuciones/{id}/metricas/{metrica}", Json, Ct))!;

    private async Task<Guid> CrearConSeleccionAsync(string[] metricas, CodigoSubcaracteristica sub = CodigoSubcaracteristica.Learnability)
    {
        var r = await cliente.PostAsJsonAsync("/api/v1/ejecuciones", new CrearEjecucionSolicitud("Producto sintético", null, null), Json, Ct);
        var e = (await r.Content.ReadFromJsonAsync<EjecucionDto>(Json, Ct))!;
        (await cliente.PutAsJsonAsync($"/api/v1/ejecuciones/{e.Id}/seleccion",
            new GuardarSeleccionSolicitud([sub], metricas), Json, Ct)).EnsureSuccessStatusCode();
        return e.Id;
    }
}
