extern alias web;
using System.IO.Compression;
using System.Text;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Puertos;
using KEM.Dominio;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Metricas.RevisionFunciones;
using KEM.Infraestructura.Demostracion;
using KEM.Infraestructura.Documentos;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using RegistroFlujos = web::KEM.Web.Components.Metricas.RegistroFlujosMetrica;

namespace KEM.Pruebas.Unitarias;

/// <summary>Lector documental, fuente de datos de demostración reemplazable, extractor simulado y ficha.</summary>
public sealed class DocumentosYDemostracionPruebas : IDisposable
{
    private readonly LectorDocumentos lector = new();
    private readonly string carpeta = Path.Combine(Path.GetTempPath(), $"kem-demo-unit-{Guid.NewGuid():N}");
    private CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        if (Directory.Exists(carpeta)) Directory.Delete(carpeta, recursive: true);
    }

    // ───── Lector de documentos ─────

    [Fact]
    public void Lee_txt_y_md_con_bom_y_divide_en_secciones()
    {
        var texto = "Manual sintético\n" + string.Join("\n\n", Enumerable.Range(1, 40).Select(i => $"Sección {i}: " + new string('a', 120)));
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(texto)).ToArray();

        var txt = lector.Leer(".txt", bytes);
        var md = lector.Leer(".md", bytes);

        Assert.True(txt.TieneTexto);
        Assert.True(txt.Paginas.Count > 1); // secciones de ~2500 caracteres, como textSections()
        Assert.StartsWith("Manual sintético", txt.Paginas[0]);
        Assert.Equal(txt.Paginas.Count, md.Paginas.Count);
    }

    [Fact]
    public void Lee_docx_generado_en_memoria()
    {
        var docx = CrearDocx("Registrar vehículo", "Consultar vencimientos");
        var d = lector.Leer(".docx", docx);
        var todo = string.Join("\n", d.Paginas);
        Assert.Contains("Registrar vehículo", todo);
        Assert.Contains("Consultar vencimientos", todo);
    }

    [Fact]
    public void Lee_pdf_generado_con_pdfpig()
    {
        var builder = new PdfDocumentBuilder();
        var fuente = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText("Funcion sintetica uno", 12, new UglyToad.PdfPig.Core.PdfPoint(40, 700), fuente);
        builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4).AddText("Pagina dos", 12, new UglyToad.PdfPig.Core.PdfPoint(40, 700), fuente);

        var d = lector.Leer(".pdf", builder.Build());

        Assert.Equal(2, d.Paginas.Count);
        Assert.Contains("sintetica", d.Paginas[0]);
    }

    [Theory]
    [InlineData(".pdf")]
    [InlineData(".docx")]
    [InlineData(".exe")]
    public void Archivo_invalido_o_no_admitido_es_ilegible(string extension) =>
        Assert.Throws<DocumentoIlegible>(() => lector.Leer(extension, Encoding.UTF8.GetBytes("no es un documento")));

    [Fact]
    public void Documento_sin_texto_no_tiene_texto() =>
        Assert.False(lector.Leer(".txt", Encoding.UTF8.GetBytes("   \n\t ")).TieneTexto);

    // ───── Datos de demostración reemplazables ─────

    [Fact]
    public async Task Sin_archivo_configurado_no_hay_inventario_y_el_extractor_simulado_lo_indica()
    {
        var fuente = new FuenteDatosDemostracionArchivos(new OpcionesDatosDemostracion { Ruta = carpeta });
        Assert.Null(await fuente.ObtenerInventarioAsync("ULe-1-G", Ct));

        var extractor = new ExtractorFuncionesSrsSimulado(fuente);
        Assert.True(extractor.EsSimulacion);
        await Assert.ThrowsAsync<ErrorDominio>(() => extractor.ExtraerAsync("ULe-1-G", new DocumentoLeido(["SRS"]), Ct));
    }

    [Fact]
    public async Task Reemplazar_el_archivo_cambia_el_inventario_sin_reiniciar()
    {
        var fuente = new FuenteDatosDemostracionArchivos(new OpcionesDatosDemostracion { Ruta = carpeta });
        EscribirInventario("UAp-1-G", "Versión 1", ["[Sintético] A", "[Sintético] B"]);
        var v1 = await fuente.ObtenerInventarioAsync("UAp-1-G", Ct);
        Assert.Equal(2, v1!.Funciones.Count);
        Assert.Equal("Versión 1", v1.Etiqueta);
        Assert.True(v1.Sintetico);

        EscribirInventario("UAp-1-G", "Versión 2", ["[Sintético] C"]);
        var v2 = await fuente.ObtenerInventarioAsync("UAp-1-G", Ct);
        Assert.Equal(["[Sintético] C"], v2!.Funciones.Select(f => f.Nombre));
        Assert.Equal("Versión 2", v2.Etiqueta);
    }

    [Fact]
    public async Task Extractor_simulado_devuelve_el_inventario_configurado()
    {
        EscribirInventario("ULe-1-G", "Extracción simulada", ["[Sintético] Registrar", "[Sintético] Consultar"]);
        var extractor = new ExtractorFuncionesSrsSimulado(new FuenteDatosDemostracionArchivos(new OpcionesDatosDemostracion { Ruta = carpeta }));

        var r = await extractor.ExtraerAsync("ULe-1-G", new DocumentoLeido(["texto del SRS (no se analiza)"]), Ct);

        Assert.Equal(2, r.Funciones.Count);
        Assert.Equal("Extracción simulada", r.Etiqueta);
    }

    [Theory]
    [InlineData("{ no es json")]
    [InlineData("""{ "metrica": "OTRA", "funciones": [ { "nombre": "x" } ] }""")]
    [InlineData("""{ "metrica": "ULe-1-G", "funciones": [] }""")]
    public async Task Archivo_mal_formado_se_rechaza_con_error_de_dominio(string contenido)
    {
        Directory.CreateDirectory(Path.Combine(carpeta, "inventarios"));
        await File.WriteAllTextAsync(Path.Combine(carpeta, "inventarios", "ULe-1-G.json"), contenido, Ct);
        var fuente = new FuenteDatosDemostracionArchivos(new OpcionesDatosDemostracion { Ruta = carpeta });
        await Assert.ThrowsAsync<ErrorDominio>(() => fuente.ObtenerInventarioAsync("ULe-1-G", Ct));
    }

    [Fact]
    public async Task Identificador_con_ruta_relativa_no_lee_fuera_de_la_carpeta()
    {
        var fuente = new FuenteDatosDemostracionArchivos(new OpcionesDatosDemostracion { Ruta = carpeta });
        Assert.Null(await fuente.ObtenerInventarioAsync("../secreto", Ct));
    }

    [Fact]
    public async Task Inventarios_preconfigurados_de_la_autora_son_validos_e_independientes()
    {
        // Recursos de la autora (SIGES – Gestión Comercial): 6 funciones candidatas por métrica, no sintéticas.
        var raiz = BuscarRaiz();
        var listas = new List<IReadOnlyList<string>>();
        foreach (var id in new[] { "ULe-1-G", "UAp-1-G" })
        {
            var r = await new FuenteDatosDemostracionArchivos(new OpcionesDatosDemostracion { Ruta = Path.Combine(raiz, "datos-demostracion") })
                .ObtenerInventarioAsync(id, Ct);
            Assert.NotNull(r);
            Assert.False(r.Sintetico);
            Assert.Equal(6, r.Funciones.Count);
            Assert.Equal(6, r.Funciones.Select(f => EvaluacionRevisionFunciones.ClaveNombre(f.Nombre)).Distinct().Count());
            listas.Add(r.Funciones.Select(f => f.Nombre).ToList());
        }
        Assert.Equal(listas[0], listas[1]); // mismas candidatas, archivos independientes
    }

    [Fact]
    public void Recursos_reales_sin_respuestas_precargadas_y_candidatos_ULe_2_S_sin_duplicados()
    {
        var dd = Path.Combine(BuscarRaiz(), "datos-demostracion");
        System.Text.Json.JsonDocument Leer(string rel) => System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dd, rel)));

        // ULe-2-S: 28 candidatos (12 venta, 16 compra), únicos por nombre + sección dentro de cada captura.
        using var det = Leer("ULe-2-S/deteccion-simulada.json");
        var capturas = det.RootElement.GetProperty("capturas").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.EnumerateArray().ToList());
        Assert.Equal([12, 16], new[] { "venta-principal", "compra-principal" }.Select(c => capturas[c].Count));
        foreach (var (_, campos) in capturas)
            Assert.Equal(campos.Count, campos.Select(c => EvaluacionRevisionFunciones.ClaveNombre(c.GetProperty("nombre").GetString()!) + "|" +
                EvaluacionRevisionFunciones.ClaveNombre(c.GetProperty("seccion").GetString() ?? "")).Distinct().Count());

        // Ningún alcance trae respuestas ni resultados.
        string[] prohibidas = ["respuesta", "respuestas", "resultado", "aplica", "adecuado", "familiar", "conveniente", "soportado", "grupo", "grupos"];
        foreach (var rel in new[] { "ULe-2-S/alcance.json", "ULe-4-S/alcance.json", "UOp-4-S/alcance.json", "UOp-7-S/alcance.json",
                                     "UOp-8-S/alcance.json", "UOp-9-S/alcance.json", "UOp-5-S/monitoreo-propuesto.json", "UOp-6-S/alcance.json" })
        {
            using var d = Leer(rel);
            Assert.DoesNotContain(Claves(d.RootElement), k => prohibidas.Contains(k, StringComparer.OrdinalIgnoreCase));
        }

        // ULe-4-S: 4 tareas (T01–T04) con enlace de ayuda http(s); el archivo propuesto se conserva aparte.
        using var ule4 = Leer("ULe-4-S/alcance.json");
        var tareas = ule4.RootElement.GetProperty("tareas").EnumerateArray().ToList();
        Assert.Equal(["T01", "T02", "T03", "T04"], tareas.Select(t => t.GetProperty("id").GetString()));
        Assert.True(File.Exists(Path.Combine(dd, "ULe-4-S", "alcance.propuesto.json")));

        // ULe-4-S: ayuda de texto para cada uno de los 22 pasos, asociada por tarea (contrato adicional).
        using var ayudas = Leer("ULe-4-S/ayudas-por-paso.json");
        var porTarea = ayudas.RootElement.GetProperty("tareas").EnumerateArray().ToDictionary(t => t.GetProperty("id").GetString()!);
        Assert.All(tareas, t => Assert.Equal(t.GetProperty("pasos").GetArrayLength(), porTarea[t.GetProperty("id").GetString()!].GetProperty("pasos").GetArrayLength()));
        Assert.Equal(22, porTarea.Values.Sum(t => t.GetProperty("pasos").GetArrayLength()));

        // UOp-6-S: ocho tareas sin maquetas; cada una con manual específico o texto de búsqueda en el repositorio.
        using var uop6 = Leer("UOp-6-S/alcance.json");
        var deshacer = uop6.RootElement.GetProperty("tareas").EnumerateArray().ToList();
        Assert.Equal(8, deshacer.Count);
        Assert.All(deshacer, t => Assert.False(t.TryGetProperty("captura", out _)));
        Assert.All(deshacer, t => Assert.False(string.IsNullOrWhiteSpace(t.GetProperty("consulta").GetString())));
        Assert.False(Directory.Exists(Path.Combine(dd, "UOp-6-S", "imagenes")));

        // SRS de referencia descargable para UAp-1-G y ULe-1-G.
        foreach (var m in new[] { "UAp-1-G", "ULe-1-G" })
        {
            using var srs = Leer($"srs/{m}.json");
            Assert.True(File.Exists(Path.Combine(dd, "srs", srs.RootElement.GetProperty("archivo").GetString()!)));
        }

        // Un solo producto por subcaracterística: el «sistema» de cada alcance coincide con el del catálogo.
        var catalogo = new KEM.Infraestructura.Catalogo.CatalogoMetricasEstatico();
        foreach (var dir in Directory.GetDirectories(dd).Where(d => File.Exists(Path.Combine(d, "alcance.json"))))
        {
            var id = Path.GetFileName(dir);
            using var d = Leer(Path.Combine(id, "alcance.json"));
            var sub = catalogo.Metricas.Single(m => m.Id == id).Subcaracteristica;
            Assert.Equal(catalogo.Subcaracteristicas.Single(x => x.Codigo == sub).ProductoEvaluado, d.RootElement.GetProperty("sistema").GetString());
        }
    }

    private static IEnumerable<string> Claves(System.Text.Json.JsonElement e) => e.ValueKind switch
    {
        System.Text.Json.JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Claves(p.Value).Prepend(p.Name)),
        System.Text.Json.JsonValueKind.Array => e.EnumerateArray().SelectMany(Claves),
        _ => []
    };

    // ───── Ficha ─────

    [Fact]
    public void Ficha_contiene_resultado_trazabilidad_y_escapa_html()
    {
        var ahora = DateTimeOffset.UtcNow;
        var ejecucion = new Ejecucion(Guid.NewGuid(), new ContextoEvaluacion("Producto <sintético>", null, null, OrigenContexto.IngresoProvisional), ahora, "v");
        var e = new EvaluacionRevisionFunciones(ejecucion.Id, "ULe-1-G", ReglasRevisionFunciones.CompletitudOrientacionUsuario, ahora);
        e.ImportarLista("<script>alert(1)</script>\nF2", OrigenFuncion.Manual, Guid.NewGuid, ahora);
        e.MarcarImplementacion(e.Funciones[0].Id, true, ahora);
        e.MarcarImplementacion(e.Funciones[1].Id, true, ahora);
        e.Revisar(e.Funciones[0].Id, RevisionFuncion.Documentada, null, ahora);
        e.Revisar(e.Funciones[1].Id, RevisionFuncion.NoDocumentada, "falta", ahora);

        var ficha = GeneradorFichaRevisionFunciones.Generar(EstrategiasRevisionFunciones.CompletitudOrientacionUsuario, e, ejecucion, ahora);

        Assert.Equal("KEM_Ficha_Completitud_Documentacion.html", ficha.NombreArchivo);
        Assert.DoesNotContain("<script>", ficha.Html);
        Assert.Contains("&lt;script&gt;", ficha.Html);
        var texto = System.Net.WebUtility.HtmlDecode(ficha.Html);
        Assert.Contains("A = 1 · B = 2 · X = A/B = 0.5", texto);
        Assert.Contains("Producto <sintético>", texto);
        Assert.Contains("Key Evaluation Model", texto);
        Assert.Contains("ISO/IEC 25023:2016", texto);
    }

    [Theory]
    [InlineData(0.5, "50 %")]
    [InlineData(0.66666, "66.67 %")] // es-PE usa punto decimal, igual que Intl.NumberFormat('es-PE') del prototipo
    [InlineData(1, "100 %")]
    public void Porcentaje_con_formato_es_PE(double x, string esperado) =>
        Assert.Equal(esperado, FormatoResultado.Porcentaje((decimal)x).Replace(' ', ' '));

    [Fact]
    public void Porcentaje_sin_valor_no_aplica() => Assert.Equal("No aplica", FormatoResultado.Porcentaje(null));

    // ───── Integración Web ─────

    [Fact]
    public void Las_metricas_implementadas_tienen_flujo_web_registrado() =>
        Assert.Equal(MetricasImplementadas.Ids, RegistroFlujos.Registradas.Order(StringComparer.Ordinal));

    [Fact]
    public void Estrategias_reales_declaran_reglas_distintas_sin_fusionar_metodologias()
    {
        var ule = EstrategiasRevisionFunciones.CompletitudOrientacionUsuario;
        var uap = EstrategiasRevisionFunciones.CompletitudDescripcion;
        Assert.Equal(("ULe-1-G", ModoInventarioDemostracion.ExtraccionSimuladaDesdeSrs, RolDocumento.DocumentacionUsuario), (ule.MetricaId, ule.ModoInventario, ule.RolDocumento));
        Assert.Equal(("UAp-1-G", ModoInventarioDemostracion.Precarga, RolDocumento.Srs), (uap.MetricaId, uap.ModoInventario, uap.RolDocumento));
        Assert.False(ule.Reglas.RequiereDocumentoConfirmado);
        Assert.True(uap.Reglas is { RequiereDocumentoConfirmado: true, ReiniciaRevisionAlCambiarDocumento: true, ExigeTextoLegible: true });
    }

    // ───── utilidades ─────

    private void EscribirInventario(string metrica, string etiqueta, string[] nombres)
    {
        Directory.CreateDirectory(Path.Combine(carpeta, "inventarios"));
        var json = System.Text.Json.JsonSerializer.Serialize(new
        {
            metrica,
            etiqueta,
            sintetico = true,
            funciones = nombres.Select(n => new { nombre = n })
        });
        File.WriteAllText(Path.Combine(carpeta, "inventarios", metrica + ".json"), json);
    }

    internal static byte[] CrearDocx(params string[] parrafos)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entrada = zip.CreateEntry("word/document.xml");
            using var w = new StreamWriter(entrada.Open(), new UTF8Encoding(false));
            w.Write("""<?xml version="1.0" encoding="UTF-8"?><w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>""");
            foreach (var p in parrafos) w.Write($"<w:p><w:r><w:t>{System.Security.SecurityElement.Escape(p)}</w:t></w:r></w:p>");
            w.Write("</w:body></w:document>");
        }
        return ms.ToArray();
    }

    internal static string BuscarRaiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "KEM.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("No se encontró KEM.sln.");
    }
}
