using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Errores;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Puertos;
using KEM.Aplicacion.Servicios;
using KEM.Dominio;
using KEM.Dominio.Catalogo;
using KEM.Dominio.Ejecuciones;
using KEM.Dominio.Integracion;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Seleccion;

namespace KEM.Aplicacion.Integracion;

/// <summary>
/// Incremento 9 · Integración con la fase previa (Framework). La fase previa define el proyecto, las subcaracterísticas
/// y las medidas; KEM solo ejecuta. Este servicio:
/// <list type="bullet">
/// <item>crea (o reabre) la ejecución KEM con el contexto recibido (<see cref="OrigenContexto.FasePrevia"/>) y la
/// selección de las medidas del núcleo;</item>
/// <item>crea las evaluaciones de los módulos Accesibilidad y Protección contra errores cuando se piden sus medidas;</item>
/// <item>devuelve los resultados por medida (A, B, X) y el promedio por subcaracterística para la fase previa.</item>
/// </list>
/// No pondera ni calcula resultados globales (fuera del alcance de la fase de ejecución).
/// </summary>
public sealed class ServicioIntegracion(
    IRepositorioVinculosIntegracion vinculos,
    IRepositorioEjecuciones ejecuciones,
    ServicioCatalogo catalogo,
    RegistroProcedimientos procedimientos,
    IRepositorioEvaluacionesFunciones evaluacionesFunciones,
    IModuloAccesibilidad accesibilidad,
    IModuloProteccionErrores proteccionErrores,
    OpcionesIntegracion opciones,
    IReloj reloj,
    IGeneradorIdentificadores ids)
{
    public const string ModuloAccesibilidad = "Accesibilidad";
    public const string ModuloProteccionErrores = "ProteccionErrores";
    private static readonly string[] NivelesAccesibilidad = ["MuyAlto", "Alto", "Medio", "Basico"];
    private static readonly string[] PerfilesValidos = ["Visual", "Fisica", "AuditivaHabla", "Cognitiva"];

    // ───────────── Iniciar (o reabrir) la evaluación recibida ─────────────

    public async Task<EvaluacionExternaDto> IniciarAsync(IniciarEvaluacionExternaSolicitud s, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(s);
        var sistema = VinculoIntegracion.NormalizarSistema(s.SistemaOrigen);
        var idExterno = VinculoIntegracion.NormalizarIdExterno(s.EvaluacionExternaId);
        var advertencias = new List<string>();

        var (metricasKem, metricasModulos, ignoradas) = Clasificar(s.Metricas);
        if (metricasKem.Count == 0 && metricasModulos.Count == 0)
            throw new ErrorDominio("La solicitud no contiene medidas de Capacidad de interacción que KEM pueda ejecutar.");
        if (ignoradas.Count > 0)
            advertencias.Add($"Se ignoraron IDs que no son medidas conocidas: {string.Join(", ", ignoradas)}.");
        var opcionesAcc = ValidarOpcionesAccesibilidad(s.Accesibilidad, metricasModulos, advertencias);
        var urlRetorno = VinculoIntegracion.NormalizarUrlRetorno(s.UrlRetorno);
        var solicitadas = metricasKem.Concat(metricasModulos).ToList();

        var vinculo = await vinculos.ObtenerAsync(sistema, idExterno, ct);
        var creada = false;
        Ejecucion ejecucion;
        if (vinculo is null)
        {
            var descripcion = s.Descripcion?.Trim();
            if (descripcion?.Length > ContextoEvaluacion.LongitudMaximaTexto)
            {
                descripcion = descripcion[..ContextoEvaluacion.LongitudMaximaTexto];
                advertencias.Add($"La descripción se recortó a {ContextoEvaluacion.LongitudMaximaTexto} caracteres.");
            }
            var contexto = new ContextoEvaluacion(s.ProductoSoftware, descripcion, s.Evaluador, OrigenContexto.FasePrevia);
            ejecucion = new Ejecucion(ids.Nuevo(), contexto, reloj.Ahora, catalogo.VersionCatalogo);
            AplicarSeleccion(ejecucion, metricasKem, advertencias);
            await ejecuciones.AgregarAsync(ejecucion, ct);

            vinculo = new VinculoIntegracion(sistema, idExterno, ejecucion.Id, solicitadas, reloj.Ahora, urlRetorno: urlRetorno);
            if (await vinculos.AgregarAsync(vinculo, ct))
                creada = true;
            else
            {
                // Otro pedido simultáneo registró el mismo vínculo: se usa ese (la ejecución recién creada queda sin uso).
                vinculo = await vinculos.ObtenerAsync(sistema, idExterno, ct)
                          ?? throw new InvalidOperationException("No se pudo registrar el vínculo de integración.");
                ejecucion = await ObtenerEjecucionAsync(vinculo.EjecucionId, ct);
            }
        }
        else
        {
            ejecucion = await ObtenerEjecucionAsync(vinculo.EjecucionId, ct);
            var antes = ejecucion.Metricas.Order(StringComparer.Ordinal).ToList();
            AplicarSeleccion(ejecucion, metricasKem, advertencias);
            if (!antes.SequenceEqual(ejecucion.Metricas.Order(StringComparer.Ordinal)))
                await ejecuciones.ActualizarAsync(ejecucion, ct);
            vinculo.ActualizarMetricas(solicitadas, reloj.Ahora);
            vinculo.RegistrarUrlRetorno(urlRetorno, reloj.Ahora);
        }

        await VincularModulosAsync(vinculo, ejecucion, s.Evaluador, opcionesAcc, advertencias, ct);
        await vinculos.ActualizarAsync(vinculo, ct);

        return new EvaluacionExternaDto(
            VersionContratos.Actual, vinculo.SistemaOrigen, vinculo.EvaluacionExternaId, ejecucion.Id, creada,
            UrlEvaluacion(ejecucion.Id),
            ejecucion.Metricas.Order(StringComparer.Ordinal).ToList(),
            Modulos(vinculo), ignoradas, advertencias);
    }

    /// <summary>Datos del vínculo de una evaluación externa (para que la fase previa recupere la URL).</summary>
    public async Task<EvaluacionExternaDto> ObtenerAsync(string sistemaOrigen, string evaluacionExternaId, CancellationToken ct)
    {
        var vinculo = await ObtenerVinculoAsync(sistemaOrigen, evaluacionExternaId, ct);
        var ejecucion = await ObtenerEjecucionAsync(vinculo.EjecucionId, ct);
        return new EvaluacionExternaDto(VersionContratos.Actual, vinculo.SistemaOrigen, vinculo.EvaluacionExternaId,
            ejecucion.Id, false, UrlEvaluacion(ejecucion.Id), ejecucion.Metricas.Order(StringComparer.Ordinal).ToList(),
            Modulos(vinculo), [], []);
    }

    /// <summary>Vínculo de una ejecución, para mostrarlo en el panel de KEM.Web. Null si la ejecución no vino de la fase previa.</summary>
    public async Task<VinculoEjecucionDto?> ObtenerVinculoDeEjecucionAsync(Guid ejecucionId, CancellationToken ct)
    {
        var v = await vinculos.ObtenerPorEjecucionAsync(ejecucionId, ct);
        return v is null ? null : new VinculoEjecucionDto(v.SistemaOrigen, v.EvaluacionExternaId, Modulos(v), UrlRetorno(v));
    }

    /// <summary>Modo de trabajo para KEM.Web (creación manual habilitada o solo evaluaciones recibidas).</summary>
    public ModoKemDto ObtenerModo() =>
        new(opciones.CreacionManual, opciones.NombreFasePrevia, VinculoIntegracion.NormalizarUrlRetornoSegura(opciones.UrlRetornoPredeterminada));

    /// <summary>Evaluaciones recibidas de la fase previa, de la más reciente a la más antigua (límite 1–50).</summary>
    public async Task<IReadOnlyList<EvaluacionRecibidaDto>> ListarRecibidasAsync(int limite, CancellationToken ct)
    {
        var lista = await vinculos.ListarRecientesAsync(Math.Clamp(limite, 1, ServicioEjecuciones.LimiteListadoMaximo), ct);
        var cat = catalogo.CatalogoSeleccionable();
        var resultado = new List<EvaluacionRecibidaDto>(lista.Count);
        foreach (var v in lista)
        {
            var e = await ejecuciones.ObtenerAsync(v.EjecucionId, ct);
            if (e is null) continue;
            var total = PanelEjecucion.Calcular(cat, e).Total;
            resultado.Add(new EvaluacionRecibidaDto(e.Id, v.SistemaOrigen, v.EvaluacionExternaId, e.Contexto.ProductoSoftware,
                e.Contexto.Evaluador, v.CreadoEn, e.ActualizadaEn > v.ActualizadoEn ? e.ActualizadaEn : v.ActualizadoEn,
                total.Seleccionadas, total.Ejecutables, total.Completadas,
                (v.SolicitaAccesibilidad ? 1 : 0) + (v.SolicitaProteccionErrores ? 1 : 0), UrlRetorno(v)));
        }
        return resultado.OrderByDescending(r => r.ActualizadaEn).ToList();
    }

    private string? UrlRetorno(VinculoIntegracion v) =>
        v.UrlRetorno ?? VinculoIntegracion.NormalizarUrlRetornoSegura(opciones.UrlRetornoPredeterminada);

    // ───────────── Resultados para la fase previa ─────────────

    public async Task<ResultadosEvaluacionExternaDto> ObtenerResultadosAsync(string sistemaOrigen, string evaluacionExternaId, CancellationToken ct)
    {
        var vinculo = await ObtenerVinculoAsync(sistemaOrigen, evaluacionExternaId, ct);
        var ejecucion = await ObtenerEjecucionAsync(vinculo.EjecucionId, ct);
        var advertencias = new List<string>();
        var resultados = new List<ResultadoMedidaExternaDto>();

        var panel = PanelEjecucion.Calcular(catalogo.CatalogoSeleccionable(), ejecucion);
        foreach (var m in ejecucion.Metricas.OrderBy(OrdenCatalogo))
            resultados.Add(await ResultadoKemAsync(ejecucion, panel, m, ct));

        if (vinculo.SolicitaAccesibilidad)
            resultados.AddRange(await ResultadosAccesibilidadAsync(vinculo, advertencias, ct));
        if (vinculo.SolicitaProteccionErrores)
            resultados.AddRange(await ResultadosProteccionAsync(vinculo, advertencias, ct));
        // Orden estable por subcaracterística (UAp, ULe, UOp, UEp, UIn, UAc); dentro de cada una, el orden del catálogo/módulo.
        resultados = resultados.OrderBy(r => OrdenSubcaracteristica(r.Subcaracteristica)).ToList();

        var consolidado = resultados
            .GroupBy(r => r.Subcaracteristica)
            .OrderBy(g => OrdenSubcaracteristica(g.Key))
            .Select(g =>
            {
                var evaluadas = g.Where(r => r.Estado == nameof(EstadoMetricaEjecucion.Evaluada) && r.X is not null).ToList();
                return new ConsolidadoSubcaracteristicaDto(g.Key, ClasificadorMedidas.NombreSubcaracteristica(g.Key), g.Count(),
                    evaluadas.Count, evaluadas.Count == 0 ? null : Math.Round(evaluadas.Average(r => r.X!.Value), 4));
            }).ToList();

        var completa = resultados.Count > 0 && resultados.All(r =>
            r.Estado is nameof(EstadoMetricaEjecucion.Evaluada) or nameof(EstadoMetricaEjecucion.NoAplicable));
        return new ResultadosEvaluacionExternaDto(VersionContratos.Actual, vinculo.SistemaOrigen, vinculo.EvaluacionExternaId,
            ejecucion.Id, reloj.Ahora, completa, resultados, consolidado, advertencias);
    }

    // ───────────── Auxiliares ─────────────

    private (List<string> Kem, List<string> Modulos, List<string> Ignoradas) Clasificar(IReadOnlyList<string>? metricas)
    {
        var kem = new List<string>();
        var modulos = new List<string>();
        var ignoradas = new List<string>();
        foreach (var bruto in (metricas ?? []).Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m.Trim()).Distinct(StringComparer.Ordinal))
        {
            switch (ClasificadorMedidas.Destino(bruto, catalogo.Definicion(bruto) is not null))
            {
                case DestinoMedida.Kem: kem.Add(bruto); break;
                case DestinoMedida.ModuloAccesibilidad:
                case DestinoMedida.ModuloProteccionErrores: modulos.Add(bruto); break;
                default: ignoradas.Add(bruto); break;
            }
        }
        return (kem, modulos, ignoradas);
    }

    /// <summary>
    /// Aplica la selección del núcleo. Las subcaracterísticas se derivan de las medidas pedidas (la fase previa ya
    /// eligió). Si el cambio excluiría medidas con avance, se conserva la selección actual y se avisa: un pedido de la
    /// fase previa nunca descarta trabajo del evaluador.
    /// </summary>
    private void AplicarSeleccion(Ejecucion ejecucion, IReadOnlyList<string> metricasKem, List<string> advertencias)
    {
        var subcaracteristicas = metricasKem
            .Select(m => catalogo.Definicion(m)!.Subcaracteristica)
            .Distinct()
            .ToList();
        var seleccion = SeleccionEjecucion.Restaurar(catalogo.CatalogoSeleccionable(), subcaracteristicas, metricasKem);
        var afectadas = ejecucion.MetricasAfectadasPor(seleccion);
        if (afectadas.Count > 0)
        {
            // Se añaden las nuevas sin quitar las que tienen avance.
            var union = ejecucion.Metricas.Union(metricasKem, StringComparer.Ordinal).ToList();
            var subsUnion = union.Select(m => catalogo.Definicion(m)!.Subcaracteristica).Distinct().ToList();
            seleccion = SeleccionEjecucion.Restaurar(catalogo.CatalogoSeleccionable(), subsUnion, union);
            advertencias.Add($"Se conservaron medidas con avance registrado que el pedido ya no incluye: {string.Join(", ", afectadas)}.");
        }
        ejecucion.ActualizarSeleccion(seleccion, catalogo.VersionCatalogo, reloj.Ahora);
    }

    private sealed record ParametrosAccesibilidad(string NivelObjetivo, IReadOnlyList<string> Perfiles);

    private ParametrosAccesibilidad ValidarOpcionesAccesibilidad(OpcionesAccesibilidadSolicitud? o, IReadOnlyList<string> modulos, List<string> advertencias)
    {
        var nivel = o?.NivelObjetivo?.Trim();
        var perfiles = o?.Perfiles?.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).Distinct().ToList();
        if (nivel is not null && !NivelesAccesibilidad.Contains(nivel, StringComparer.Ordinal))
            throw new ErrorDominio($"Nivel objetivo de Accesibilidad no válido: «{nivel}». Use {string.Join(", ", NivelesAccesibilidad)}.");
        if (perfiles?.FirstOrDefault(p => !PerfilesValidos.Contains(p, StringComparer.Ordinal)) is { } invalido)
            throw new ErrorDominio($"Perfil de Accesibilidad no válido: «{invalido}». Use {string.Join(", ", PerfilesValidos)}.");

        var pideAccesibilidad = modulos.Any(m => ClasificadorMedidas.MetricasAccesibilidad.Contains(m, StringComparer.Ordinal));
        if (pideAccesibilidad && nivel is null)
            advertencias.Add($"Accesibilidad: no se recibió el nivel objetivo; se usa el configurado en KEM («{opciones.NivelObjetivoAccesibilidad}»).");
        if (pideAccesibilidad && (perfiles is null || perfiles.Count == 0))
            advertencias.Add($"Accesibilidad: no se recibieron perfiles; se usan los configurados en KEM ({string.Join(", ", opciones.PerfilesAccesibilidad)}).");
        return new ParametrosAccesibilidad(nivel ?? opciones.NivelObjetivoAccesibilidad,
            perfiles is { Count: > 0 } ? perfiles : opciones.PerfilesAccesibilidad);
    }

    private async Task VincularModulosAsync(VinculoIntegracion vinculo, Ejecucion ejecucion, string? evaluador,
        ParametrosAccesibilidad acc, List<string> advertencias, CancellationToken ct)
    {
        var producto = ejecucion.Contexto.ProductoSoftware;
        if (vinculo.SolicitaAccesibilidad && vinculo.EvaluacionAccesibilidadId is null)
        {
            if (!accesibilidad.Configurado)
                advertencias.Add("Accesibilidad: el módulo no está configurado en KEM (Modulos:Accesibilidad:UrlApi); queda pendiente.");
            else
            {
                try
                {
                    var id = await accesibilidad.CrearEvaluacionAsync(producto, acc.NivelObjetivo, acc.Perfiles, ct);
                    vinculo.RegistrarEvaluacionAccesibilidad(id, reloj.Ahora);
                }
                catch (ModuloNoDisponible)
                {
                    advertencias.Add("Accesibilidad: no se pudo crear la evaluación en el módulo; se reintentará en el próximo pedido.");
                }
            }
        }
        if (vinculo.SolicitaProteccionErrores && vinculo.EvaluacionProteccionErroresId is null)
        {
            if (!proteccionErrores.Configurado)
                advertencias.Add("Protección contra errores: el módulo no está configurado en KEM (Modulos:ProteccionErrores:Url); queda pendiente.");
            else
            {
                try
                {
                    var id = await proteccionErrores.CrearEvaluacionAsync(producto, evaluador, ct);
                    vinculo.RegistrarEvaluacionProteccionErrores(id, reloj.Ahora);
                }
                catch (ModuloNoDisponible)
                {
                    advertencias.Add("Protección contra errores: no se pudo crear la evaluación en el módulo; se reintentará en el próximo pedido.");
                }
            }
        }
    }

    private List<ModuloVinculadoDto> Modulos(VinculoIntegracion v)
    {
        var lista = new List<ModuloVinculadoDto>();
        if (v.SolicitaAccesibilidad)
            lista.Add(new ModuloVinculadoDto(ModuloAccesibilidad,
                v.MetricasSolicitadas.Where(m => ClasificadorMedidas.MetricasAccesibilidad.Contains(m, StringComparer.Ordinal)).ToList(),
                v.EvaluacionAccesibilidadId is null ? "Pendiente" : "Vinculado", v.EvaluacionAccesibilidadId,
                v.EvaluacionAccesibilidadId is null ? null : accesibilidad.UrlEvaluacion(v.EvaluacionAccesibilidadId)));
        if (v.SolicitaProteccionErrores)
            lista.Add(new ModuloVinculadoDto(ModuloProteccionErrores,
                v.MetricasSolicitadas.Where(m => ClasificadorMedidas.MetricasProteccionErrores.Contains(m, StringComparer.Ordinal)).ToList(),
                v.EvaluacionProteccionErroresId is null ? "Pendiente" : "Vinculado", v.EvaluacionProteccionErroresId,
                v.EvaluacionProteccionErroresId is null ? null : proteccionErrores.UrlEvaluacion(v.EvaluacionProteccionErroresId)));
        return lista;
    }

    private async Task<ResultadoMedidaExternaDto> ResultadoKemAsync(Ejecucion e, PanelEjecucion panel, string metricaId, CancellationToken ct)
    {
        var prefijo = ClasificadorMedidas.Prefijo(metricaId) ?? "";
        var estado = panel.Estado(metricaId)?.Estado ?? EstadoMetricaEjecucion.Pendiente;
        if (estado == EstadoMetricaEjecucion.NoAplicable)
            return new(metricaId, prefijo, "Kem", estado.ToString(), null, 0, null, null, e.ProgresoDe(metricaId)?.JustificacionNoAplica);
        if (estado != EstadoMetricaEjecucion.Evaluada)
            return new(metricaId, prefijo, "Kem", estado.ToString(), null, null, null, null, null);

        var resultado = await ResultadoMedidaKemAsync(e.Id, metricaId, ct);
        if (resultado is null)
            return new(metricaId, prefijo, "Kem", nameof(EstadoMetricaEjecucion.EnProgreso), null, null, null, null,
                "El panel la marca evaluada pero no se encontró un resultado completo.");
        return new(metricaId, prefijo, "Kem", estado.ToString(), resultado.A, resultado.B,
            resultado.X is { } x ? Math.Round(x, 4) : null,
            resultado.Formula == TipoFormula.ComplementoProporcion ? "X = 1 − A/B" : "X = A/B", null);
    }

    private async Task<ResultadoMedida?> ResultadoMedidaKemAsync(Guid ejecucionId, string metricaId, CancellationToken ct)
    {
        var revision = EstrategiasRevisionFunciones.Todas.FirstOrDefault(r => r.MetricaId == metricaId);
        if (revision is not null)
        {
            var ev = await evaluacionesFunciones.ObtenerAsync(ejecucionId, metricaId, revision.Reglas, ct);
            if (ev is null || !ev.Completa) return null;
            var r = ev.Resultado();
            return ResultadoMedida.Proporcion(r.A, r.B);
        }
        return await procedimientos.Obtener(metricaId).ObtenerResultadoAsync(ejecucionId, ct);
    }

    private async Task<List<ResultadoMedidaExternaDto>> ResultadosAccesibilidadAsync(VinculoIntegracion v, List<string> advertencias, CancellationToken ct)
    {
        var pedidas = v.MetricasSolicitadas.Where(m => ClasificadorMedidas.MetricasAccesibilidad.Contains(m, StringComparer.Ordinal)).ToList();
        ResultadoModuloAccesibilidad? r = null;
        var estadoSinResultado = nameof(EstadoMetricaEjecucion.Pendiente);
        if (v.EvaluacionAccesibilidadId is null) advertencias.Add("Accesibilidad: la evaluación del módulo aún no se creó.");
        else
        {
            try { r = await accesibilidad.ObtenerResultadoAsync(v.EvaluacionAccesibilidadId, ct); }
            catch (ModuloNoDisponible)
            {
                advertencias.Add("Accesibilidad: el módulo no respondió; sus medidas figuran como NoDisponible.");
                estadoSinResultado = "NoDisponible";
            }
        }
        return pedidas.Select(m => m switch
        {
            "UAc-1-G" when r?.X21 is { } x21 => new ResultadoMedidaExternaDto(m, "UAc", ModuloAccesibilidad,
                nameof(EstadoMetricaEjecucion.Evaluada), null, null, Math.Round((decimal)x21, 4),
                "X = promedio de A/B por perfil evaluado", r.DetalleX21),
            // B = 0 solo es «no aplicable» si la evaluación ya tiene datos; recién creada (sin X21 ni idiomas) sigue pendiente.
            "UAc-2-S" when r?.X21 is not null && r.IdiomasRequeridos == 0 => new ResultadoMedidaExternaDto(m, "UAc", ModuloAccesibilidad,
                nameof(EstadoMetricaEjecucion.NoAplicable), null, 0, null, null, "Sin idiomas requeridos (B = 0)."),
            "UAc-2-S" when r?.X22 is { } x22 => new ResultadoMedidaExternaDto(m, "UAc", ModuloAccesibilidad,
                nameof(EstadoMetricaEjecucion.Evaluada), r.IdiomasImplementados, r.IdiomasRequeridos, Math.Round((decimal)x22, 4), "X = A/B", null),
            _ => new ResultadoMedidaExternaDto(m, "UAc", ModuloAccesibilidad, estadoSinResultado, null, null, null, null, null)
        }).ToList();
    }

    private async Task<List<ResultadoMedidaExternaDto>> ResultadosProteccionAsync(VinculoIntegracion v, List<string> advertencias, CancellationToken ct)
    {
        var pedidas = v.MetricasSolicitadas.Where(m => ClasificadorMedidas.MetricasProteccionErrores.Contains(m, StringComparer.Ordinal)).ToList();
        ResultadoModuloProteccion? r = null;
        var estadoSinResultado = nameof(EstadoMetricaEjecucion.Pendiente);
        if (v.EvaluacionProteccionErroresId is null) advertencias.Add("Protección contra errores: la evaluación del módulo aún no se creó.");
        else
        {
            try { r = await proteccionErrores.ObtenerResultadoAsync(v.EvaluacionProteccionErroresId, ct); }
            catch (ModuloNoDisponible)
            {
                advertencias.Add("Protección contra errores: el módulo no respondió; sus medidas figuran como NoDisponible.");
                estadoSinResultado = "NoDisponible";
            }
        }
        return pedidas.Select(m =>
        {
            var medida = r?.Medidas.FirstOrDefault(x => x.Codigo == m);
            if (medida is null)
                return new ResultadoMedidaExternaDto(m, "UEp", ModuloProteccionErrores, estadoSinResultado, null, null, null, null, null);
            if (medida.B == 0)
                return new ResultadoMedidaExternaDto(m, "UEp", ModuloProteccionErrores, nameof(EstadoMetricaEjecucion.NoAplicable),
                    medida.A, 0, null, null, "B = 0: no aplicable.");
            return new ResultadoMedidaExternaDto(m, "UEp", ModuloProteccionErrores, nameof(EstadoMetricaEjecucion.Evaluada),
                medida.A, medida.B, medida.Valor is { } val ? Math.Round((decimal)val, 4) : null, "X = A/B",
                r!.NivelProteccion is { } nivel ? $"Nivel de protección: {nivel}" : null);
        }).ToList();
    }

    private int OrdenCatalogo(string metricaId) =>
        catalogo.CatalogoSeleccionable().Select((m, i) => (m.Id, i)).FirstOrDefault(t => t.Id == metricaId).i;

    private static int OrdenSubcaracteristica(string prefijo) =>
        Array.IndexOf(["UAp", "ULe", "UOp", "UEp", "UIn", "UAc"], prefijo) is var i and >= 0 ? i : 99;

    private string UrlEvaluacion(Guid ejecucionId) => $"{opciones.UrlWeb.TrimEnd('/')}/ejecuciones/{ejecucionId}/panel";

    private async Task<VinculoIntegracion> ObtenerVinculoAsync(string sistemaOrigen, string evaluacionExternaId, CancellationToken ct) =>
        await vinculos.ObtenerAsync(VinculoIntegracion.NormalizarSistema(sistemaOrigen), VinculoIntegracion.NormalizarIdExterno(evaluacionExternaId), ct)
        ?? throw new RecursoNoEncontrado($"No hay una evaluación de «{sistemaOrigen}» con id «{evaluacionExternaId}» en KEM.");

    private async Task<Ejecucion> ObtenerEjecucionAsync(Guid id, CancellationToken ct) =>
        await ejecuciones.ObtenerAsync(id, ct) ?? throw new RecursoNoEncontrado($"La ejecución '{id}' no existe.");
}
