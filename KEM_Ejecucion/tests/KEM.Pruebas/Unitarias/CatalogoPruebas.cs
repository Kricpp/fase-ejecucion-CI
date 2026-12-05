using KEM.Aplicacion.Metricas;
using KEM.Aplicacion.Servicios;
using KEM.Dominio.Catalogo;
using KEM.Infraestructura.Catalogo;

namespace KEM.Pruebas.Unitarias;

public sealed class CatalogoPruebas
{
    private readonly CatalogoMetricasEstatico catalogo = new();

    [Fact]
    public void Contiene_las_cuatro_subcaracteristicas_de_capacidad_de_interaccion()
    {
        Assert.Equal("Usabilidad", catalogo.Caracteristica.Nombre);
        Assert.Equal("ISO/IEC 25010:2011", catalogo.Caracteristica.ModeloCalidad);
        Assert.Equal("ISO/IEC 25023:2016", catalogo.Caracteristica.NormaMedidas);
        Assert.Equal("Estética de la interfaz de usuario",
            catalogo.Subcaracteristicas.Single(s => s.Codigo == CodigoSubcaracteristica.Aesthetics).Nombre);
        Assert.Equal(
            [CodigoSubcaracteristica.AppropriatenessRecognizability, CodigoSubcaracteristica.Learnability,
             CodigoSubcaracteristica.Operability, CodigoSubcaracteristica.Aesthetics],
            catalogo.Subcaracteristicas.OrderBy(s => s.Orden).Select(s => s.Codigo));
    }

    [Fact]
    public void Ids_son_unicos_y_siguen_el_formato_iso()
    {
        var ids = catalogo.Metricas.Select(m => m.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(ids, id => Assert.Matches(@"^U(Ap|Le|Op|In)-\d-[GS]$", id));
    }

    [Theory]
    [InlineData("UAp-1-G"), InlineData("ULe-1-G"), InlineData("ULe-2-S"), InlineData("ULe-4-S"), InlineData("UOp-4-S"),
     InlineData("UOp-5-S"), InlineData("UOp-6-S"), InlineData("UOp-7-S"), InlineData("UOp-8-S"), InlineData("UOp-9-S"),
     InlineData("UAp-2-S"), InlineData("UAp-3-S"), InlineData("ULe-3-S"), InlineData("UOp-1-G"), InlineData("UOp-2-G"), InlineData("UIn-1-S"), InlineData("UOp-3-S")]
    public void Metricas_con_prototipo_tienen_referencia_e_introduccion(string id)
    {
        var m = catalogo.Metricas.Single(x => x.Id == id);
        Assert.NotNull(m.ReferenciaPrototipo);
        Assert.NotNull(m.Introduccion);
        Assert.NotEmpty(m.Introduccion!.Secciones);
    }

    [Fact]
    public void Las_17_metricas_tienen_prototipo_formula_e_introduccion()
    {
        Assert.Equal(17, catalogo.Metricas.Count);
        Assert.All(catalogo.Metricas, m => Assert.True(m.ReferenciaPrototipo is not null && m.Formula is not null && m.Introduccion is not null, m.Id));
    }

    [Fact]
    public void Prototipos_referenciados_existen_en_el_espacio_de_trabajo()
    {
        var raiz = UbicarRaizWorkspace();
        Assert.SkipWhen(raiz is null, "No se encontró la carpeta Prototipo_KEM.");
        foreach (var m in catalogo.Metricas.Where(m => m.ReferenciaPrototipo is not null))
            Assert.True(File.Exists(Path.Combine(raiz!, "Prototipo_KEM", m.ReferenciaPrototipo!)), $"Falta {m.ReferenciaPrototipo}");
    }

    [Fact]
    public void UOp8S_permanece_en_operabilidad_con_formula_uno_menos_a_sobre_b()
    {
        var m = catalogo.Metricas.Single(x => x.Id == "UOp-8-S");
        Assert.Equal(CodigoSubcaracteristica.Operability, m.Subcaracteristica);
        Assert.Equal("X = 1 − A/B", m.Formula);
        Assert.DoesNotContain(catalogo.Metricas, x => x.Id == "UOp-8-S" && x.Subcaracteristica == CodigoSubcaracteristica.Aesthetics);
    }

    [Fact]
    public void Sin_estrategias_registradas_ninguna_metrica_figura_como_implementada()
    {
        var servicio = new ServicioCatalogo(catalogo, new RegistroEstrategiasMetrica([]));
        var dto = servicio.ObtenerCatalogo();
        var metricas = dto.Subcaracteristicas.SelectMany(s => s.Metricas).ToList();

        Assert.DoesNotContain(metricas, m => m.Disponibilidad == DisponibilidadMetrica.Implementada);
        Assert.Equal(17, metricas.Count(m => m.Disponibilidad == DisponibilidadMetrica.PrototipoDisponible));
        Assert.Equal(0, metricas.Count(m => m.Disponibilidad == DisponibilidadMetrica.SinPrototipo));
    }

    [Fact]
    public void Una_estrategia_registrada_marca_la_metrica_como_implementada()
    {
        var servicio = new ServicioCatalogo(catalogo, new RegistroEstrategiasMetrica([new EstrategiaFalsa("ULe-1-G")]));
        var m = servicio.ObtenerCatalogo().Subcaracteristicas.SelectMany(s => s.Metricas).Single(x => x.Id == "ULe-1-G");
        Assert.Equal(DisponibilidadMetrica.Implementada, m.Disponibilidad);
    }

    private sealed record EstrategiaFalsa(string MetricaId) : IEstrategiaMetrica
    {
        public string Version => "test";
    }

    private static string? UbicarRaizWorkspace()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "Prototipo_KEM"))) return dir.FullName;
        return null;
    }
}
