using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Puertos;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.PersonalizacionInterfaz;

namespace KEM.Aplicacion.Metricas.PersonalizacionInterfaz;

/// <summary>Casos de uso de UOp-4-S · User interface customizability (prototipo M4).</summary>
public sealed class ProcedimientoPersonalizacionInterfaz(DependenciasProcedimiento d)
    : ProcedimientoMetrica<EvaluacionPersonalizacionInterfaz, EstadoPersonalizacionInterfaz, EvaluacionPersonalizacionInterfazDto>(d),
      IProcedimientoConAcciones<EvaluacionPersonalizacionInterfazDto, AccionPersonalizacionInterfaz>
{
    public const string Id = "UOp-4-S";
    public const string ArchivoAlcance = "alcance.json";
    public const string NombreFicha = "KEM_User_Interface_Customizability_Ficha.csv";

    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1", PermiteNoAplicable: true,
        JustificacionNoAplica: "B = 0 · Sin pantallas que requieran personalización: el resultado no aplica (regla del prototipo M4).");

    public static readonly IReadOnlyDictionary<SituacionPersonalizacion, string> Etiquetas = new Dictionary<SituacionPersonalizacion, string>
    {
        [SituacionPersonalizacion.Personalizable] = "Es personalizable",
        [SituacionPersonalizacion.DeberiaSerlo] = "No es personalizable, pero debería serlo",
        [SituacionPersonalizacion.NoRequiere] = "No es personalizable y no requiere personalización",
    };

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;
    protected override bool AdmiteGif => true;
    protected override string MensajeImagenNoValida => "Selecciona una imagen PNG, JPG, WEBP o GIF de hasta 12 MB.";
    protected override string MensajeFichaIncompleta => "No hay pantallas en el inventario.";

    private sealed record ArchivoAlcancePi(string? Metrica, string? Etiqueta, bool Ilustrativo, bool Sintetico, string? Sistema,
        List<ArchivoPantalla>? Pantallas);
    private sealed record ArchivoPantalla(string? Id, string? Nombre, string? Modulo, string? Submodulo, string? Criticidad,
        string? Frecuencia, string? Captura);

    protected override async Task<EvaluacionPersonalizacionInterfaz> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<ArchivoAlcancePi>(Id, ArchivoAlcance, ct);
        if (r is null) return EvaluacionPersonalizacionInterfaz.Crear(ejecucionId, Id, "", null, []);
        var a = r.Datos;
        if (!string.Equals(a.Metrica, Id, StringComparison.Ordinal))
            throw new ErrorDominio($"El alcance '{r.Fuente}' no corresponde a la métrica {Id}.");
        var etiqueta = string.IsNullOrWhiteSpace(a.Etiqueta) ? "Inventario de demostración" : a.Etiqueta.Trim();
        return EvaluacionPersonalizacionInterfaz.Crear(ejecucionId, Id, a.Sistema ?? "",
            new OrigenAlcance(etiqueta, r.Fuente, r.Huella, a.Ilustrativo || a.Sintetico),
            (a.Pantallas ?? []).Select(p => (p.Id, new DatosPantalla(p.Nombre, p.Modulo, p.Submodulo, p.Criticidad, p.Frecuencia),
                string.IsNullOrWhiteSpace(p.Captura) ? null : ImagenRef.DeDemostracion(p.Captura))));
    }

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) =>
        (await D.Recursos.ObtenerAsync<ArchivoAlcancePi>(Id, ArchivoAlcance, ct))?.Huella;

    protected override EvaluacionPersonalizacionInterfaz Rehidratar(EstadoPersonalizacionInterfaz estado) =>
        EvaluacionPersonalizacionInterfaz.Rehidratar(estado);

    protected override void ConservarAlReemplazar(EvaluacionPersonalizacionInterfaz anterior, EvaluacionPersonalizacionInterfaz nueva)
    {
        if (anterior.Estado.IndicacionesVistas) nueva.MarcarIndicacionesVistas();
    }

    protected override EstadoPersonalizacionInterfaz Instantanea(EvaluacionPersonalizacionInterfaz e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionPersonalizacionInterfaz e) => e.Estado.Origen;
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionPersonalizacionInterfaz e) => e.Evidencias();

    /// <summary>El CSV se puede descargar con el inventario no vacío (X = «Pendiente» si faltan respuestas).</summary>
    protected override bool FichaDisponible(EvaluacionPersonalizacionInterfaz e) => e.Estado.Pantallas.Count > 0;

    // ───────────── Acciones ─────────────

    public Task<EvaluacionPersonalizacionInterfazDto> EjecutarAsync(Guid ejecucionId, AccionPersonalizacionInterfaz accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (imagen is not null && accion is not (PiAgregarPantalla or PiEditarPantalla))
            throw new ErrorDominio("Esta acción no admite capturas.");
        if (accion is PiCargarAlcance) return ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, async c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case PiIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case PiNavegar n: e.Navegar(n.Paso, n.Indice); break;
                case PiDatos x: e.DefinirDatos(x.Sistema, x.Evaluador); break;
                case PiResponder x: e.Responder(x.PantallaId, x.Situacion); break;
                case PiObservar x: e.Observar(x.PantallaId, x.Observacion); break;
                case PiLimpiarRespuesta x: e.LimpiarRespuesta(x.PantallaId); break;
                case PiAgregarPantalla x:
                {
                    var datos = new DatosPantalla(x.Nombre, x.Modulo, x.Submodulo, x.Criticidad, x.Frecuencia);
                    e.ValidarNuevaPantalla(datos); // antes de guardar la imagen
                    var id = await GuardarImagenAsync(c, imagen, RolDocumento.CapturaEvaluacion, ct);
                    e.AgregarPantalla("UI-" + D.Ids.Nuevo().ToString("N")[^8..].ToUpperInvariant(), datos, ImagenRef.DeEvidencia(id));
                    break;
                }
                case PiEditarPantalla x:
                {
                    var datos = new DatosPantalla(x.Nombre, x.Modulo, x.Submodulo, x.Criticidad, x.Frecuencia);
                    ImagenRef? nueva = imagen is null ? null : ImagenRef.DeEvidencia(await GuardarImagenAsync(c, imagen, RolDocumento.CapturaEvaluacion, ct));
                    var anterior = e.EditarPantalla(x.PantallaId, datos, nueva);
                    return Liberar(anterior);
                }
                case PiEliminarPantalla x: return Liberar(e.EliminarPantalla(x.PantallaId).Captura);
                case PiVaciar: return e.Vaciar().SelectMany(p => Liberar(p.Captura)).ToList();
                case PiReiniciar: e.Reiniciar(); break;
                default: throw new ErrorDominio("Acción no válida.");
            }
            return [];
        });
    }

    private static IReadOnlyList<Guid> Liberar(ImagenRef? r) =>
        r?.Origen == OrigenImagen.Evidencia ? [Guid.Parse(r.Clave)] : [];

    // ───────────── DTO ─────────────

    protected override Task<EvaluacionPersonalizacionInterfazDto> ADtoAsync(ContextoProcedimiento<EvaluacionPersonalizacionInterfaz> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var k = e.Conteos();
        return Task.FromResult(new EvaluacionPersonalizacionInterfazDto(encabezado, s.Sistema, s.Evaluador, s.Pantallas, s.Paso, s.Indice,
            s.IndicacionesVistas, k.A, k.B, k.Revisadas, k.Total, k.Deberian, k.NoRequieren, k.Pendientes,
            e.Resultado() is { } r ? AResultado(r) : null, c.Mensaje));
    }

    /// <summary><c>Intl.NumberFormat('es-PE',{maximumFractionDigits:1}).format(a/b*100)+'%'</c>; B = 0 → «No aplica».</summary>
    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? FormatoMedida.Porcentaje(x, 1, "%") : "No aplica",
        r.Aplica ? $"X = {r.A} / {r.B}" : "B = 0 · Sin pantallas que requieran personalización");

    // ───────────── Ficha CSV (KEM_User_Interface_Customizability_Ficha.csv) ─────────────

    protected override Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionPersonalizacionInterfaz> c, CancellationToken ct)
    {
        var s = c.Evaluacion.Estado;
        var k = c.Evaluacion.Conteos();
        object x = k.Pendientes > 0 || k.Total == 0 ? "Pendiente" : k.B > 0 ? (double)k.A / k.B : "No aplica";
        var filas = new List<IEnumerable<object?>>
        {
            new object?[] { "KEM", "Personalización de la interfaz de usuario (User interface customizability)" },
            new object?[] { "Sistema", s.Sistema },
            new object?[] { "Evaluador", s.Evaluador },
            new object?[] { "Unidad de evaluación", "Pantalla" },
            new object?[] { "A", k.A },
            new object?[] { "B", k.B },
            new object?[] { "X", x },
            Array.Empty<object?>(),
            new object?[] { "ID", "Pantalla", "Módulo", "Submódulo", "Criticidad", "Frecuencia", "Clasificación", "A", "B", "Observaciones" },
        };
        filas.AddRange(s.Pantallas.Select(p => new object?[]
        {
            p.Id, p.Nombre, p.Modulo, p.Submodulo, p.Criticidad, p.Frecuencia,
            p.Respuesta is { } r ? Etiquetas[r] : "Pendiente",
            p.Respuesta == SituacionPersonalizacion.Personalizable ? 1 : 0,
            p.Respuesta is SituacionPersonalizacion.Personalizable or SituacionPersonalizacion.DeberiaSerlo ? 1 : 0,
            p.Observacion
        }));
        return Task.FromResult(FichaHtml.Csv(NombreFicha, filas));
    }
}
