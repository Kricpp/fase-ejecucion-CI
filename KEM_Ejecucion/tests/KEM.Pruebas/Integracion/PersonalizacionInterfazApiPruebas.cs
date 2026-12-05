using System.Net;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.PersonalizacionInterfaz;

namespace KEM.Pruebas.Integracion;

/// <summary>UOp-4-S (M4) por la API sobre PostgreSQL temporal: flujo, CSV, B = 0, capturas, aislamiento y recursos.</summary>
public sealed class PersonalizacionInterfazApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string M = "UOp-4-S";

    public PersonalizacionInterfazApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica) => EscribirAlcance("[Sintético] Sistema A");

    private void EscribirAlcance(string sistema)
    {
        Fabrica.EscribirImagen(M, "s1.png");
        Fabrica.EscribirJson(M, "alcance.json", new
        {
            metrica = M, etiqueta = "Fixture sintético UOp-4-S", ilustrativo = false, sintetico = true, sistema,
            pantallas = new object[]
            {
                new { id = "S-1", nombre = "[Sintético] Listado", modulo = "M", submodulo = "Sub", criticidad = "Alta", frecuencia = "Alta", captura = "s1.png" },
                new { id = "S-2", nombre = "=Fórmula", modulo = "M", submodulo = "", criticidad = "Media", frecuencia = "Baja", captura = "s1.png" },
            }
        });
    }

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync([CodigoSubcaracteristica.Operability], [M]);

    private Task<EvaluacionPersonalizacionInterfazDto> A(Guid id, AccionPersonalizacionInterfaz a) =>
        AccionAsync<EvaluacionPersonalizacionInterfazDto, AccionPersonalizacionInterfaz>(id, M, a);

    [Fact]
    public async Task Flujo_completo_resultado_csv_y_recuperacion()
    {
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionPersonalizacionInterfazDto>(id, M);
        Assert.Equal((1, 2, EstadoMetricaEjecucion.Pendiente), (e.Paso, e.Total, e.Encabezado.Estado));

        // CSV disponible antes de completar (X = «Pendiente»).
        var parcial = await FichaAsync(id, M);
        Assert.Equal(HttpStatusCode.OK, parcial.StatusCode);
        Assert.Contains("\"X\";\"Pendiente\"", await parcial.Content.ReadAsStringAsync(Ct));

        await A(id, new PiDatos(null, "Evaluador sintético"));
        await A(id, new PiResponder("S-1", SituacionPersonalizacion.Personalizable));
        e = await A(id, new PiObservar("S-1", "Permite ocultar columnas"));
        Assert.Null(e.Resultado);
        Assert.Equal(EstadoMetricaEjecucion.EnProgreso, await EstadoPanelAsync(id, M));
        e = await A(id, new PiResponder("S-2", SituacionPersonalizacion.DeberiaSerlo));
        Assert.Equal((1, 2, "50%", "X = 1 / 2"), (e.Resultado!.A, e.Resultado.B, e.Resultado.Valor, e.Resultado.Detalle));
        Assert.Equal(EstadoMetricaEjecucion.Evaluada, await EstadoPanelAsync(id, M));
        Assert.Equal(e.Resultado, (await ObtenerAsync<EvaluacionPersonalizacionInterfazDto>(id, M)).Resultado);

        var ficha = await FichaAsync(id, M);
        Assert.Equal("KEM_User_Interface_Customizability_Ficha.csv",
            ficha.Content.Headers.ContentDisposition?.FileNameStar ?? ficha.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var bytes = await ficha.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]); // BOM
        var csv = Encoding.UTF8.GetString(bytes);
        Assert.Contains("\"X\";\"0.5\"", csv);
        Assert.Contains("\"'=Fórmula\"", csv); // protección contra inyección de fórmulas
        Assert.Contains("\"S-1\";\"[Sintético] Listado\";\"M\";\"Sub\";\"Alta\";\"Alta\";\"Es personalizable\";\"1\";\"1\";\"Permite ocultar columnas\"", csv);
    }

    [Fact]
    public async Task B_cero_no_aplicable_y_reiniciar()
    {
        var id = await NuevaAsync();
        await A(id, new PiResponder("S-1", SituacionPersonalizacion.NoRequiere));
        var e = await A(id, new PiResponder("S-2", SituacionPersonalizacion.NoRequiere));
        Assert.Equal((false, "No aplica"), (e.Resultado!.Aplica, e.Resultado.Valor));
        Assert.Equal(EstadoMetricaEjecucion.NoAplicable, await EstadoPanelAsync(id, M));
        e = await A(id, new PiReiniciar());
        Assert.Equal(2, e.Pendientes);
        Assert.NotEqual(EstadoMetricaEjecucion.NoAplicable, await EstadoPanelAsync(id, M));
    }

    [Fact]
    public async Task Pantallas_con_captura_del_evaluador_gif_y_liberacion()
    {
        var id = await NuevaAsync();
        var gif = Encoding.ASCII.GetBytes("GIF89a").Concat(new byte[20]).ToArray();
        var e = await AccionConImagenAsync<EvaluacionPersonalizacionInterfazDto, AccionPersonalizacionInterfaz>(id, M,
            new PiAgregarPantalla("[Sintético] Nueva", "M", null, "Baja", "Media"), gif, "nueva.gif");
        var nueva = e.Pantallas[^1];
        Assert.Equal((3, "Baja", OrigenImagen.Evidencia), (e.Total, nueva.Criticidad, nueva.Captura!.Origen));
        var url = R(id, M, $"/imagenes/Evidencia/{nueva.Captura.Clave}");
        Assert.Equal("image/gif", (await Cliente.GetAsync(url, Ct)).Content.Headers.ContentType?.MediaType);

        // Sin captura: rechazado (la captura es obligatoria).
        var (estado, detalle) = await AccionFallidaAsync<AccionPersonalizacionInterfaz>(id, M, new PiAgregarPantalla("X", "M", null, null, null));
        Assert.Equal((HttpStatusCode.UnprocessableEntity, "Selecciona una captura."), (estado, detalle));
        var svg = await AccionConImagenCrudaAsync<AccionPersonalizacionInterfaz>(id, M, new PiAgregarPantalla("X", "M", null, null, null), Encoding.UTF8.GetBytes("<svg/>"), "x.svg");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, svg.StatusCode);

        e = await A(id, new PiEliminarPantalla(nueva.Id));
        Assert.Equal(2, e.Total);
        Assert.Equal(HttpStatusCode.NotFound, (await Cliente.GetAsync(url, Ct)).StatusCode); // captura liberada
    }

    [Fact]
    public async Task Aislamiento_y_reemplazo_del_recurso()
    {
        var id1 = await NuevaAsync();
        var id2 = await NuevaAsync();
        await A(id1, new PiIndicacionesVistas());
        await A(id1, new PiResponder("S-1", SituacionPersonalizacion.Personalizable));
        Assert.Equal(EstadoMetricaEjecucion.Pendiente, await EstadoPanelAsync(id2, M));
        try
        {
            EscribirAlcance("[Sintético] Sistema B");
            var e = await ObtenerAsync<EvaluacionPersonalizacionInterfazDto>(id1, M);
            Assert.True(e.Encabezado.Alcance!.ActualizacionDisponible);
            Assert.Equal("[Sintético] Sistema A", e.Sistema);
            e = await A(id1, new PiCargarAlcance());
            Assert.Equal(("[Sintético] Sistema B", 2, true), (e.Sistema, e.Pendientes, e.IndicacionesVistas));
        }
        finally { EscribirAlcance("[Sintético] Sistema A"); }
    }

}
