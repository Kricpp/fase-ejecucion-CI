using KEM.Dominio;
using KEM.Dominio.Metricas.RevisionFunciones;
using KEM.Infraestructura.Persistencia;

namespace KEM.Pruebas.Unitarias;

/// <summary>Corrección C1 (documentación de ULe-1-G por enlace web) y clave de aislamiento de I-01.</summary>
public sealed class DocumentacionEnlaceWebPruebas
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private const string Url = "https://soporteflota.tsolperu.com/repositorio/";

    private static EvaluacionRevisionFunciones Ule() => new(Guid.NewGuid(), "ULe-1-G", ReglasRevisionFunciones.CompletitudOrientacionUsuario, T0);
    private static EvaluacionRevisionFunciones Uap() => new(Guid.NewGuid(), "UAp-1-G", ReglasRevisionFunciones.CompletitudDescripcion, T0);

    [Theory]
    [InlineData("https://soporteflota.tsolperu.com/repositorio/")]
    [InlineData("http://localhost:8080/ayuda")]
    [InlineData("  https://ayuda.ejemplo.test/manual?x=1#y  ")]
    public void Enlace_valido_http_o_https(string url)
    {
        var e = EnlaceDocumentacion.Crear(" Ayuda ", url);
        Assert.Equal(("Ayuda", url.Trim()), (e.Nombre, e.Url));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hola")]
    [InlineData("ftp://servidor/manual")]
    [InlineData("file:///C:/manual.pdf")]
    [InlineData("/repositorio/")]
    [InlineData("https://")]
    [InlineData("https://usuario:clave@host/")]
    [InlineData("https://host/con espacio")]
    [InlineData("")]
    [InlineData(null)]
    public void Enlace_invalido_se_rechaza(string? url) =>
        Assert.Throws<ErrorDominio>(() => EnlaceDocumentacion.Crear("Ayuda", url));

    [Fact]
    public void Enlace_exige_nombre_y_limites()
    {
        Assert.Throws<ErrorDominio>(() => EnlaceDocumentacion.Crear(" ", Url));
        Assert.Throws<ErrorDominio>(() => EnlaceDocumentacion.Crear(new string('n', 201), Url));
        Assert.Throws<ErrorDominio>(() => EnlaceDocumentacion.Crear("Ayuda", "https://h/" + new string('a', 2000)));
    }

    [Fact]
    public void Enlace_configurado_se_propone_sin_contar_como_dato_ni_exigir_archivo()
    {
        var e = Ule();
        Assert.True(e.ProponerEnlaceConfigurado(EnlaceDocumentacion.Crear("Repositorio", Url)));
        Assert.Equal(ModalidadDocumentacion.EnlaceWeb, e.ModalidadVigente);
        Assert.False(e.TieneDatos);
        Assert.True(e.DocumentoListo);

        // Con modalidad ya elegida no se vuelve a proponer.
        e.UsarArchivoAdjunto(T0);
        Assert.False(e.ProponerEnlaceConfigurado(EnlaceDocumentacion.Crear("Otro", "https://otro.test/")));
        Assert.Equal(ModalidadDocumentacion.ArchivoAdjunto, e.ModalidadVigente);
        Assert.Equal(Url, e.Enlace!.Url);
    }

    [Fact]
    public void UAp_no_admite_enlace_web()
    {
        var e = Uap();
        Assert.Throws<ErrorDominio>(() => e.UsarEnlaceWeb(EnlaceDocumentacion.Crear("x", Url), T0));
        Assert.False(e.ProponerEnlaceConfigurado(EnlaceDocumentacion.Crear("x", Url)));
        Assert.Null(e.Modalidad);
        Assert.False(e.DocumentoListo); // sigue exigiendo el SRS confirmado
    }

    [Fact]
    public void Reinicio_conserva_modalidad_y_enlace_pero_borra_respuestas()
    {
        var e = Ule();
        e.UsarEnlaceWeb(EnlaceDocumentacion.Crear("Repositorio", Url), T0);
        e.ImportarLista("Función A", OrigenFuncion.Manual, Guid.NewGuid, T0);
        e.Reiniciar(T0);
        Assert.Empty(e.Funciones);
        Assert.Equal((ModalidadDocumentacion.EnlaceWeb, Url), (e.ModalidadVigente, e.Enlace!.Url));
    }

    [Fact]
    public void Rehidratar_ignora_enlace_web_en_reglas_sin_permiso_y_modalidad_web_sin_enlace()
    {
        var uap = EvaluacionRevisionFunciones.Rehidratar(Guid.NewGuid(), "UAp-1-G", ReglasRevisionFunciones.CompletitudDescripcion,
            [], null, false, null, null, 0, 0, true, T0, ModalidadDocumentacion.EnlaceWeb, EnlaceDocumentacion.Crear("x", Url));
        Assert.Null(uap.Enlace);
        Assert.Equal(ModalidadDocumentacion.ArchivoAdjunto, uap.ModalidadVigente);

        var ule = EvaluacionRevisionFunciones.Rehidratar(Guid.NewGuid(), "ULe-1-G", ReglasRevisionFunciones.CompletitudOrientacionUsuario,
            [], null, false, null, null, 0, 0, true, T0, ModalidadDocumentacion.EnlaceWeb, null);
        Assert.Null(ule.Modalidad);
    }

    [Fact]
    public void Clave_de_bloqueo_es_estable_y_distinta_por_metrica_y_ejecucion()
    {
        var id = Guid.Parse("01a242e4-c831-7b02-8edf-20b2e607285d");
        Assert.Equal(TransaccionesMetricaPostgreSql.Clave(id, "ULe-1-G"), TransaccionesMetricaPostgreSql.Clave(id, "ULe-1-G"));
        Assert.NotEqual(TransaccionesMetricaPostgreSql.Clave(id, "ULe-1-G"), TransaccionesMetricaPostgreSql.Clave(id, "UAp-1-G"));
        Assert.NotEqual(TransaccionesMetricaPostgreSql.Clave(id, "ULe-1-G"), TransaccionesMetricaPostgreSql.Clave(Guid.NewGuid(), "ULe-1-G"));
    }
}
