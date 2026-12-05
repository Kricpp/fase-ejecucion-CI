using System.Net;
using System.Net.Http.Json;
using System.Text;
using Accesibilidad.Infraestructura.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Accesibilidad.Pruebas.Integracion;

/// <summary>POST /evaluaciones/{id}/funciones (alta manual): { id, nombre, descripcion? }, sin página fuente.</summary>
public class AgregarFuncionPruebas : IClassFixture<FabricaApi>
{
    private readonly FabricaApi _fabrica;
    private readonly HttpClient _c;

    public AgregarFuncionPruebas(FabricaApi fabrica)
    {
        _fabrica = fabrica;
        _c = fabrica.CreateClient();
    }

    private Accesibilidad.Dominio.Funcion Persistida(Guid id, string funcionId)
    {
        using var scope = _fabrica.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<AccesibilidadDbContext>().Evaluaciones.AsNoTracking()
            .Include(e => e.Funciones).Single(e => e.Id == id).Funciones.Single(f => f.Id == funcionId);
    }

    [Fact]
    public async Task Alta_con_id_nombre_y_descripcion_responde_201_y_persiste_PaginaFuente_null()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");

        var r = await _c.PostAsJsonAsync($"/evaluaciones/{id}/funciones",
            new { id = "F-01", nombre = "Función sintética", descripcion = "Descripción sintética." });

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var dto = await r.LeerObjetoAsync();
        Assert.Equal("Agregada", dto["estado"]!.GetValue<string>());
        Assert.Null(dto["paginaFuente"]);
        var f = Persistida(id, "F-01");
        Assert.Null(f.PaginaFuente);
        Assert.Equal("Descripción sintética.", f.Descripcion);
    }

    /// <summary>Compatible con clientes legacy: el campo se ignora (no es 400) y queda en null al persistir.</summary>
    [Fact]
    public async Task PaginaFuente_enviada_por_un_cliente_legacy_se_ignora_y_queda_null()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");

        var r = await _c.PostAsync($"/evaluaciones/{id}/funciones", new StringContent(
            """{ "id": "F-02", "nombre": "Función legacy", "paginaFuente": "pág. 3" }""", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Null(Persistida(id, "F-02").PaginaFuente);
    }

    [Fact]
    public async Task La_validacion_del_id_sigue_activa()
    {
        var id = await _c.CrearEvaluacionAsync("A", "Visual");

        var r = await _c.PostAsJsonAsync($"/evaluaciones/{id}/funciones", new { id = "F 99 inválido", nombre = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True((await r.LeerObjetoAsync())["errors"]!.AsObject().ContainsKey("id"));
    }

    [Fact]
    public async Task Importar_el_fixture_JSON_conserva_paginaFuente_por_compatibilidad()
    {
        var id = await _c.CrearEvaluacionAsync("AA", "Visual");
        var texto = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "funciones_ejemplo.json"))
            .Replace("00000000-0000-0000-0000-000000000000", id.ToString());

        var r = await _c.PostAsync($"/evaluaciones/{id}/funciones/importar", new StringContent(texto, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var paginas = (await r.LeerObjetoAsync())["funciones"]!.AsArray()
            .Select(f => f!["paginaFuente"]?.GetValue<string>()).ToList();
        Assert.Contains(paginas, p => !string.IsNullOrEmpty(p));
    }
}
