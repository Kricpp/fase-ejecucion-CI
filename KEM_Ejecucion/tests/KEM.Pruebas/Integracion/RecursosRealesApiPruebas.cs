using System.Net;
using KEM.Aplicacion.Contratos.V1;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Metricas.InterfazAutoexplicativa;
using KEM.Dominio.Metricas.ValoresPredeterminados;
using KEM.Pruebas.Unitarias;

namespace KEM.Pruebas.Integracion;

/// <summary>
/// Regresión de las correcciones de QA con los recursos REALES de <c>datos-demostracion</c> (copiados a una carpeta
/// temporal): ULe-2-S importa 2 pantallas y 28 campos; ULe-4-S ofrece 22 pasos con ayuda e imágenes propias.
/// </summary>
public sealed class RecursosRealesApiPruebas : ProcedimientosApiBase, IClassFixture<FabricaApiKemProcedimientos>
{
    private const string Ule2 = "ULe-2-S", Ule4 = "ULe-4-S";

    public RecursosRealesApiPruebas(FabricaApiKemProcedimientos fabrica) : base(fabrica)
    {
        var origen = Path.Combine(DocumentosYDemostracionPruebas.BuscarRaiz(), "datos-demostracion");
        foreach (var metrica in new[] { Ule2, Ule4 })
            foreach (var archivo in Directory.GetFiles(Path.Combine(origen, metrica), "*", SearchOption.AllDirectories))
            {
                var destino = Path.Combine(Fabrica.Carpeta, Path.GetRelativePath(origen, archivo));
                Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                File.Copy(archivo, destino, overwrite: true);
            }
    }

    private Task<Guid> NuevaAsync() => CrearEjecucionAsync([CodigoSubcaracteristica.Learnability], [Ule2, Ule4]);

    [Fact]
    public async Task ULe_2_S_importa_dos_pantallas_y_28_campos_sin_duplicados_y_permite_obtener_resultado()
    {
        Task<EvaluacionValoresPredeterminadosDto> A(Guid id, AccionValoresPredeterminados a) =>
            AccionAsync<EvaluacionValoresPredeterminadosDto, AccionValoresPredeterminados>(id, Ule2, a);
        var id = await NuevaAsync();
        var e = await A(id, new VpCargarAlcance());
        e = await A(id, new VpCargarAlcance()); // importar de nuevo no duplica
        Assert.Equal([12, 16], e.Pantallas.Select(p => p.Campos.Count));
        Assert.Equal(2, e.CapturasTotales);
        Assert.All(e.Pantallas.SelectMany(p => p.Campos), c => Assert.NotNull(c.Ubicacion));
        foreach (var p in e.Pantallas)
            foreach (var c in p.Capturas)
            {
                Assert.Equal(HttpStatusCode.OK, (await Cliente.GetAsync(R(id, Ule2, $"/imagenes/{c.Imagen!.Origen}/{c.Imagen.Clave}"), Ct)).StatusCode);
                e = await A(id, new VpDetectarEtiquetas(p.Id, c.Id)); // detección precalculada: sin duplicados
                e = await A(id, new VpConfirmarCaptura(p.Id, c.Id));
            }
        Assert.Equal((28, 2), (e.CamposTotales, e.PantallasConfirmadas));
        e = await A(id, new VpNavegar(2, null));
        var campos = e.Pantallas.SelectMany(p => p.Campos).Select(c => c.Id).ToList();
        for (var i = 0; i < campos.Count; i++)
            e = await A(id, new VpVerificar(campos[i],
                i == 0 ? RespuestaLlenado.Si : i == 1 ? RespuestaLlenado.No : RespuestaLlenado.NoAplica));
        Assert.Equal((28, 26), (e.CamposVerificados, e.CamposNoAplican));
        Assert.Equal((1, 2), (e.Resultado!.A, e.Resultado.B));
    }

    [Fact]
    public async Task ULe_4_S_22_pasos_con_ayuda_propia_e_imagenes_y_pedir_ayuda_no_completa_el_paso()
    {
        Task<EvaluacionInterfazAutoexplicativaDto> A(Guid id, AccionInterfazAutoexplicativa a) =>
            AccionAsync<EvaluacionInterfazAutoexplicativaDto, AccionInterfazAutoexplicativa>(id, Ule4, a);
        var id = await NuevaAsync();
        var e = await ObtenerAsync<EvaluacionInterfazAutoexplicativaDto>(id, Ule4);
        Assert.Equal([5, 5, 6, 6], e.Tareas.Select(t => t.Pasos.Count));
        Assert.Equal("https://plazafer-qa.sigesonline.com/", e.SistemaUrl);
        var ayudas = e.Tareas.SelectMany(t => t.AyudasPaso!).ToList();
        Assert.Equal(22, ayudas.Select(a => a.Id).Distinct().Count());
        Assert.All(ayudas, a => { Assert.NotEmpty(a.Texto); Assert.NotEmpty(a.Imagenes!); Assert.Empty(a.ImagenesFaltantes!); });
        foreach (var img in ayudas.SelectMany(a => a.Imagenes!).Distinct())
            Assert.Equal(HttpStatusCode.OK, (await Cliente.GetAsync(R(id, Ule4, $"/imagenes/{img.Origen}/{img.Clave}"), Ct)).StatusCode);

        await A(id, new IaNavegar(1, 0));
        await A(id, new IaMostrarAyuda("T01", 0));
        e = await A(id, new IaMostrarAyuda("T01", 0));
        Assert.Null(e.Registros[0].Resultados[0]);
        Assert.Equal(1, e.Registros[0].AyudaConsultada.Count(x => x));
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await AccionFallidaAsync<AccionInterfazAutoexplicativa>(id, Ule4, new IaResponder("T01", 0, ResultadoPaso.SinAyuda))).Estado);
        await A(id, new IaResponder("T01", 0, ResultadoPaso.NoCompletado));
        foreach (var t in e.Tareas)
            for (var i = t.Id == "T01" ? 1 : 0; i < t.Pasos.Count; i++)
                e = await A(id, new IaResponder(t.Id, i, ResultadoPaso.SinAyuda));
        e = await ObtenerAsync<EvaluacionInterfazAutoexplicativaDto>(id, Ule4);
        Assert.Equal((21, 22), (e.Resultado!.A, e.Resultado.B));
        Assert.True(e.Registros[0].AyudaConsultada[0]);
    }
}
