using KEM.Dominio;
using KEM.Dominio.Ejecuciones;

namespace KEM.Pruebas.Unitarias;

public sealed class ContextoEvaluacionPruebas
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Producto_obligatorio(string producto) =>
        Assert.Throws<ErrorDominio>(() => new ContextoEvaluacion(producto, null, null, OrigenContexto.IngresoProvisional));

    [Fact]
    public void Producto_demasiado_largo_es_rechazado() =>
        Assert.Throws<ErrorDominio>(() => new ContextoEvaluacion(new string('x', 201), null, null, OrigenContexto.IngresoProvisional));

    [Fact]
    public void Normaliza_espacios_y_vacios()
    {
        var c = new ContextoEvaluacion("  Sistema X ", " ", "", OrigenContexto.IngresoProvisional);
        Assert.Equal("Sistema X", c.ProductoSoftware);
        Assert.Null(c.Descripcion);
        Assert.Null(c.Evaluador);
    }
}
