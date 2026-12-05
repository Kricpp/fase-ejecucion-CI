using System.Text;
using Accesibilidad.Aplicacion.Funciones;
using Accesibilidad.Infraestructura.Extraccion;

namespace Accesibilidad.Pruebas.Unitarias;

public class LectorDocumentoDocxPruebas
{
    private static readonly string Ruta = Path.Combine(AppContext.BaseDirectory, "fixtures", "manual_sintetico.docx");

    [Fact]
    public async Task Lee_parrafos_y_tablas_del_manual_sintetico_en_orden()
    {
        await using var archivo = File.OpenRead(Ruta);

        var texto = await new LectorDocumentoDocx().LeerTextoAsync(archivo, default);

        Assert.Contains("Manual de usuario sintético: Biblioteca Sintética", texto);
        Assert.Contains("Función | Descripción | Actor", texto);
        Assert.Contains("Iniciar sesión | Ingreso con usuario y contraseña. | Lector registrado", texto);
        Assert.Contains("Reservar ejemplar | Reserva de un ejemplar disponible. | Lector registrado", texto);
        Assert.Contains("La interfaz debe estar disponible en español e inglés.", texto);
        Assert.True(texto.IndexOf("1. Funciones del sistema", StringComparison.Ordinal)
                    < texto.IndexOf("Buscar libro |", StringComparison.Ordinal));
        Assert.True(texto.IndexOf("Buscar libro |", StringComparison.Ordinal)
                    < texto.IndexOf("2. Idiomas", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Archivo_danado_lanza_DocumentoIlegible()
    {
        using var falso = new MemoryStream(Encoding.ASCII.GetBytes("PK\u0003\u0004esto no es un docx"));
        await Assert.ThrowsAsync<DocumentoIlegibleException>(() => new LectorDocumentoDocx().LeerTextoAsync(falso, default));
    }

    [Fact]
    public void Declara_extension_mime_y_firma_zip()
    {
        var l = new LectorDocumentoDocx();
        Assert.Equal(".docx", l.Extension);
        Assert.Contains("application/vnd.openxmlformats-officedocument.wordprocessingml.document", l.TiposMime);
        Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, l.Firma);
    }
}

public class LectorDocumentoPdfPruebas
{
    private static readonly string Ruta = Path.Combine(AppContext.BaseDirectory, "fixtures", "srs_sintetico.pdf");

    [Fact]
    public async Task Lee_el_texto_por_pagina_del_srs_sintetico()
    {
        await using var archivo = File.OpenRead(Ruta);

        var texto = await new LectorDocumentoPdf().LeerTextoAsync(archivo, default);

        Assert.Contains("--- Página 1 ---", texto);
        Assert.Contains("--- Página 2 ---", texto);
        Assert.Contains("RF-01: El usuario puede solicitar un turno.", texto);
        Assert.Contains("RF-02: El usuario puede cancelar un turno.", texto);
        Assert.Contains("Idiomas: la interfaz debe estar en español.", texto);
        Assert.Contains("no puede tener más de dos turnos activos", texto);
        Assert.True(texto.IndexOf("RF-02", StringComparison.Ordinal) < texto.IndexOf("--- Página 2 ---", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Archivo_danado_lanza_DocumentoIlegible()
    {
        using var falso = new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.4 sin estructura"));
        await Assert.ThrowsAsync<DocumentoIlegibleException>(() => new LectorDocumentoPdf().LeerTextoAsync(falso, default));
    }
}
