using System.Net;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.Categorizacion;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Pruebas.Integracion;

/// <summary>UOp-7-S (M7) por la API sobre PostgreSQL temporal: flujo, CSV, capturas del evaluador, aislamiento y alcance.</summary>
public sealed class CategorizacionApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string M = "UOp-7-S";

    public CategorizacionApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica) => EscribirAlcance("[Sintético] Sistema A");

    private void EscribirAlcance(string sistema)
    {
        Fabrica.EscribirImagen(M, "p1.png");
        Fabrica.EscribirJson(M, "alcance.json", new
        {
            metrica = M, etiqueta = "Fixture sintético UOp-7-S", ilustrativo = false, sintetico = true, sistema,
            pantallas = new object[] { new { id = "P1", nombre = "[Sintético] Pantalla", tarea = "=Tarea", frecuencia = "Alta", criticidad = "Media", captura = "p1.png" } },
            estructuras = new object[]
            {
                new { id = "E1", pantalla = "P1", nombre = "[Sintético] Datos", tipo = "Sección", perteneceA = "[Sintético] Pantalla", ubicacion = new[] { 1.0, 2, 50, 20 } },
                new { id = "E2", pantalla = "P1", nombre = "[Sintético] Pago", tipo = "Pestaña", perteneceA = "[Sintético] Datos", ubicacion = new[] { 10.0, 40, 30, 20 } },
            }
        });
    }

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync([CodigoSubcaracteristica.Operability], [M]);

    private Task<EvaluacionCategorizacionDto> A(Guid id, AccionCategorizacion a) =>
        AccionAsync<EvaluacionCategorizacionDto, AccionCategorizacion>(id, M, a);

    [Fact]
    public async Task Flujo_completo_resultado_csv_y_recuperacion()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionCategorizacionDto>(id, M);
        Assert.Equal((0, 2, EstadoMetricaEjecucion.Pendiente), (e.Paso, e.B, e.Encabezado.Estado));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await FichaAsync(id, M)).StatusCode);
        var (estado, detalle) = await AccionFallidaAsync<AccionCategorizacion>(id, M, new CaNavegar(2, null));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, EvaluacionCategorizacion.MensajeIncompleto), (estado, detalle));

        e = await A(id, new CaNavegar(1, 1));
        Assert.Equal((1, 1), (e.Paso, e.Indice));
        await A(id, new CaResponder("E1", PreguntaCategorizacion.Familiar, true));
        await A(id, new CaResponder("E1", PreguntaCategorizacion.Conveniente, true));
        await A(id, new CaObservar("E1", "Clara"));
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, await EstadoPanelAsync(id, M));
        await A(id, new CaResponder("E2", PreguntaCategorizacion.Familiar, false));
        e = await A(id, new CaResponder("E2", PreguntaCategorizacion.Conveniente, true));
        Assert.Equal((1, 2, "50 %", "1 / 2"), (e.Resultado!.A, e.Resultado.B, e.Resultado.Valor, e.Resultado.Detalle));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, M));
        Assert.Equal(2, (await A(id, new CaNavegar(2, null))).Paso);

        var ficha = await FichaAsync(id, M);
        Assert.Equal("KEM_Categorizacion_Ficha.csv",
            ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var csv = Encoding.UTF8.GetString(await ficha.Content.ReadAsByteArrayAsync(Ct));
        Assert.Contains("\"Métrica\";\"Understandable categorization of information\"", csv);
        Assert.Contains("\"X\";\"0.5\"", csv);
        Assert.Contains("\"[Sintético] Pantalla\";\"'=Tarea\";\"[Sintético] Datos\";\"Sección\";\"[Sintético] Pantalla\";\"Sí\";\"Sí\";\"1\";\"1\";\"Clara\"", csv);
        Assert.Contains("\"[Sintético] Pago\";\"Pestaña\";\"[Sintético] Datos\";\"No\";\"Sí\";\"0\";\"1\";\"\"", csv);
    }

    [Fact]
    public async Task Captura_del_evaluador_reinicia_zonas_y_se_libera()
    {
        var id = await NuevaAsync();
        await A(id, new CaResponder("E1", PreguntaCategorizacion.Familiar, true));
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.Concat(new byte[24]).ToArray();
        var e = await AccionConImagenAsync<EvaluacionCategorizacionDto, AccionCategorizacion>(id, M,
            new CaGuardarPantalla("P1", "[Sintético] Pantalla", "=Tarea"), png, "nueva.png");
        Assert.Equal(EvaluacionCategorizacion.MensajeCapturaActualizada, e.Mensaje);
        Assert.Equal(OrigenImagen.Evidencia, e.Pantallas[0].Captura!.Origen);
        Assert.All(e.Estructuras, x => Assert.Equal((Ubicacion.Completa, (bool?)null), (x.Ubicacion, x.Familiar)));
        var url = R(id, M, $"/imagenes/Evidencia/{e.Pantallas[0].Captura!.Clave}");
        Assert.Equal(HttpStatusCode.OK, (await Cliente.GetAsync(url, Ct)).StatusCode);

        var gif = await AccionConImagenCrudaAsync<AccionCategorizacion>(id, M, new CaGuardarPantalla(null, "N", "T"),
            Encoding.ASCII.GetBytes("GIF89a").Concat(new byte[20]).ToArray(), "x.gif");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, gif.StatusCode); // M7 solo admite PNG/JPG/WEBP

        e = await A(id, new CaVaciar());
        Assert.Equal((0, 0), (e.Pantallas.Count, e.B));
        Assert.Equal(HttpStatusCode.NotFound, (await Cliente.GetAsync(url, Ct)).StatusCode);
    }

    [Fact]
    public async Task Aislamiento_y_reemplazo_del_alcance()
    {
        var id1 = await NuevaAsync();
        var id2 = await NuevaAsync();
        await A(id1, new CaIndicacionesVistas());
        await A(id1, new CaResponder("E1", PreguntaCategorizacion.Familiar, true));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id2, M));
        Assert.Null((await ObtenerAsync<EvaluacionCategorizacionDto>(id2, M)).Estructuras[0].Familiar);
        try
        {
            EscribirAlcance("[Sintético] Sistema B");
            var e = await ObtenerAsync<EvaluacionCategorizacionDto>(id1, M);
            Assert.True(e.Encabezado.Alcance!.ActualizacionDisponible);
            e = await A(id1, new CaCargarAlcance());
            Assert.Equal(("[Sintético] Sistema B", 0, true), (e.Sistema, e.Respondidas, e.IndicacionesVistas));
        }
        finally { EscribirAlcance("[Sintético] Sistema A"); }
    }
}
