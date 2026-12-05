using Accesibilidad.Aplicacion.Evaluaciones;
using Accesibilidad.Dominio;

namespace Accesibilidad.Pruebas.Unitarias;

/// <summary>Selector "Nivel objetivo": etiqueta de negocio → (nivel WCAG que se evalúa, objetivo declarado).</summary>
public class MapearObjetivoSeleccionadoPruebas
{
    [Theory]
    [InlineData("MuyAlto", NivelWcag.AAA, "MuyAlto")]
    [InlineData("Alto", NivelWcag.AA, "Alto")]
    [InlineData("Medio", NivelWcag.A, "Medio")]
    [InlineData("Basico", NivelWcag.A, "Basico")]
    public void Cada_etiqueta_da_su_nivel_y_su_objetivo(string objetivo, NivelWcag nivel, string declarado) =>
        Assert.Equal((nivel, declarado), ObjetivoEvaluacion.MapearObjetivoSeleccionado(objetivo));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Otro")]
    [InlineData("A")]
    [InlineData("AAA")]
    [InlineData("Bajo")]
    public void Valor_no_reconocido_lanza_ArgumentException(string? objetivo) =>
        Assert.Throws<ArgumentException>(() => ObjetivoEvaluacion.MapearObjetivoSeleccionado(objetivo));

    [Theory]
    [InlineData("Muy alto", "MuyAlto")]
    [InlineData("Básico", "Basico")]
    [InlineData("  medio ", "Medio")]
    public void Tolera_espacios_tildes_y_mayusculas_como_TextoDominio(string objetivo, string declarado) =>
        Assert.Equal(declarado, ObjetivoEvaluacion.MapearObjetivoSeleccionado(objetivo).ObjetivoDeclarado);

    [Theory]
    [InlineData("Basico", RangoAccesibilidad.Medio, ObjetivoEvaluacion.NotaSupero)]
    [InlineData("Medio", RangoAccesibilidad.Basico, ObjetivoEvaluacion.NotaNoAlcanzo)]
    [InlineData("MuyAlto", RangoAccesibilidad.Alto, ObjetivoEvaluacion.NotaNoAlcanzo)]
    [InlineData("Alto", RangoAccesibilidad.Alto, null)]
    [InlineData("Basico", RangoAccesibilidad.Basico, null)]
    [InlineData("Medio", RangoAccesibilidad.SinDatos, null)]
    public void Comparar_da_la_nota_segun_el_orden_Basico_Medio_Alto_MuyAlto(
        string declarado, RangoAccesibilidad rango, string? nota)
    {
        var c = ObjetivoEvaluacion.Comparar(declarado, NivelWcag.A, rango, "etiqueta");

        Assert.Equal(nota, c.Nota);
        Assert.Equal(rango, c.RangoResultado);
        Assert.Equal(declarado, c.ObjetivoDeclarado);
    }
}
