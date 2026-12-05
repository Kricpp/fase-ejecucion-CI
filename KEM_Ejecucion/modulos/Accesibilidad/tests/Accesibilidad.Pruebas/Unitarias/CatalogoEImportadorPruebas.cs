using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Configuracion;
using Accesibilidad.Dominio;
using Accesibilidad.Infraestructura.Catalogo;
using Accesibilidad.Infraestructura.Importacion;

namespace Accesibilidad.Pruebas.Unitarias;

public class CatalogoPruebas
{
    // ---------- Prueba 11 ----------

    [Fact]
    public void P11_El_catalogo_carga_86_criterios_31_24_31()
    {
        var todos = Escenario.Catalogo.Todos;

        Assert.Equal(86, todos.Count);
        Assert.Equal(31, todos.Count(c => c.Nivel == NivelWcag.A));
        Assert.Equal(24, todos.Count(c => c.Nivel == NivelWcag.AA));
        Assert.Equal(31, todos.Count(c => c.Nivel == NivelWcag.AAA));
        Assert.All(todos, c => Assert.NotEmpty(c.Perfiles));
        Assert.Equal(todos.Count, todos.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Catalogo_rechaza_nivel_o_perfil_invalido()
    {
        const string json = """[{"id":"9.9.9","nombre_es":"x","nombre_en":"x","nivel":"B","perfiles":["Olfativa"],"pregunta":"¿x?","como_verificar":"","recomendacion":""}]""";
        var ex = Assert.Throws<InvalidDataException>(() => CatalogoCriteriosJson.CargarDesdeTexto(json));
        Assert.Contains("nivel 'B'", ex.Message);
        Assert.Contains("perfil 'Olfativa'", ex.Message);
    }
}

public class ImportadorFuncionesJsonPruebas
{
    private readonly ImportadorFuncionesJson _importador = new();

    [Fact]
    public void Lee_el_fixture_de_ejemplo()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "funciones_ejemplo.json"));
        var r = _importador.Leer(json);

        Assert.True(r.EsValido, string.Join("; ", r.Errores));
        Assert.Equal(10, r.Contrato!.Funciones.Count);
        Assert.Equal(new[] { "es", "en", "pt" }, r.Contrato.IdiomasRequeridos);
    }

    [Fact]
    public void Rechaza_con_errores_claros_y_con_ruta()
    {
        const string json = """
        {
          "evaluacionId": "no-es-guid",
          "funciones": [
            { "id": "F 01", "nombre": "", "estado": "Aprobada", "extra": 1 },
            { "id": "F-02", "nombre": "Ok" },
            { "id": "F-02", "nombre": "Repetida" }
          ],
          "idiomasRequeridos": ["es", "español"],
          "otro": true
        }
        """;
        var r = _importador.Leer(json);

        Assert.False(r.EsValido);
        Assert.Contains(r.Errores, e => e.StartsWith("$.evaluacionId"));
        Assert.Contains(r.Errores, e => e.StartsWith("$.otro"));
        Assert.Contains(r.Errores, e => e.StartsWith("$.funciones[0].id"));
        Assert.Contains(r.Errores, e => e.StartsWith("$.funciones[0].nombre"));
        Assert.Contains(r.Errores, e => e.StartsWith("$.funciones[0].estado"));
        Assert.Contains(r.Errores, e => e.StartsWith("$.funciones[0].extra"));
        Assert.Contains(r.Errores, e => e.StartsWith("$.funciones[2].id") && e.Contains("repetido"));
        Assert.Contains(r.Errores, e => e.StartsWith("$.idiomasRequeridos[1]"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    public void Rechaza_JSON_mal_formado_o_que_no_es_objeto(string json) =>
        Assert.False(_importador.Leer(json).EsValido);
}

public class ValidadorEvidenciaPruebas
{
    private readonly ValidadorEvidencia _v = new(new ConfiguracionEvidencia());

    [Theory]
    [InlineData("evidencias/F-01/1.1.1.png")]
    [InlineData("captura.jpg")]
    [InlineData("https://ejemplo.invalid/captura.png")]
    public void Acepta_rutas_relativas_y_urls(string ruta) => Assert.Null(_v.Validar(ruta));

    [Theory]
    [InlineData("../secreto.png")]
    [InlineData("C:\\Windows\\a.png")]
    [InlineData("/etc/passwd.png")]
    [InlineData("evidencia.exe")]
    [InlineData("file:///c:/a.png")]
    [InlineData("   ")]
    public void Rechaza_rutas_peligrosas_o_no_permitidas(string ruta) => Assert.NotNull(_v.Validar(ruta));
}
