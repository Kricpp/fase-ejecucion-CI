using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Aplicacion.Puertos;
using KEM.Dominio;
using KEM.Dominio.Metricas.Categorizacion;
using KEM.Dominio.Metricas.Comun;

namespace KEM.Aplicacion.Metricas.Categorizacion;

/// <summary>Casos de uso de UOp-7-S · Understandable categorization of information (prototipo M7).</summary>
public sealed class ProcedimientoCategorizacion(DependenciasProcedimiento d)
    : ProcedimientoMetrica<EvaluacionCategorizacion, EstadoCategorizacion, EvaluacionCategorizacionDto>(d),
      IProcedimientoConAcciones<EvaluacionCategorizacionDto, AccionCategorizacion>
{
    public const string Id = "UOp-7-S";
    public const string ArchivoAlcance = "alcance.json";
    public const string NombreFicha = "KEM_Categorizacion_Ficha.csv";

    /// <summary>B = total de estructuras y el resultado exige B ≥ 1: no hay «No aplica».</summary>
    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;
    protected override string MensajeFichaIncompleta => EvaluacionCategorizacion.MensajeIncompleto;

    private sealed record ArchivoAlcanceCa(string? Metrica, string? Etiqueta, bool Ilustrativo, bool Sintetico, string? Sistema,
        List<ArchivoPantalla?>? Pantallas, List<ArchivoEstructura?>? Estructuras);
    private sealed record ArchivoPantalla(string? Id, string? Nombre, string? Tarea, string? Frecuencia, string? Criticidad, string? Captura);
    private sealed record ArchivoEstructura(string? Id, string? Pantalla, string? Nombre, string? Tipo, string? PerteneceA, List<double>? Ubicacion);

    protected override async Task<EvaluacionCategorizacion> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct)
    {
        var r = await D.Recursos.ObtenerAsync<ArchivoAlcanceCa>(Id, ArchivoAlcance, ct);
        if (r is null) return EvaluacionCategorizacion.Vacia(ejecucionId, Id);
        var a = r.Datos;
        if (!string.Equals(a.Metrica, Id, StringComparison.Ordinal))
            throw new ErrorDominio($"El alcance '{r.Fuente}' no corresponde a la métrica {Id}.");
        var etiqueta = string.IsNullOrWhiteSpace(a.Etiqueta) ? "Alcance de demostración" : a.Etiqueta.Trim();
        return EvaluacionCategorizacion.Crear(ejecucionId, Id, a.Sistema, new OrigenAlcance(etiqueta, r.Fuente, r.Huella, a.Ilustrativo || a.Sintetico),
            a.Pantallas?.Select(p => p is null ? null : new PantallaCategorizacion(p.Id ?? "", p.Nombre!, p.Tarea!, p.Frecuencia!, p.Criticidad!,
                string.IsNullOrWhiteSpace(p.Captura) ? null : ImagenRef.DeDemostracion(p.Captura))).ToList(),
            a.Estructuras?.Select(x => x is null ? null : new DatosEstructura(x.Id, x.Pantalla, x.Nombre, x.Tipo, x.PerteneceA, x.Ubicacion)).ToList());
    }

    protected override async Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) =>
        (await D.Recursos.ObtenerAsync<ArchivoAlcanceCa>(Id, ArchivoAlcance, ct))?.Huella;

    protected override EvaluacionCategorizacion Rehidratar(EstadoCategorizacion estado) => EvaluacionCategorizacion.Rehidratar(estado);

    protected override void ConservarAlReemplazar(EvaluacionCategorizacion anterior, EvaluacionCategorizacion nueva)
    {
        if (anterior.Estado.IndicacionesVistas) nueva.MarcarIndicacionesVistas();
    }

    protected override EstadoCategorizacion Instantanea(EvaluacionCategorizacion e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionCategorizacion e) => e.Estado.Origen;
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionCategorizacion e) => e.Evidencias();

    public Task<EvaluacionCategorizacionDto> EjecutarAsync(Guid ejecucionId, AccionCategorizacion accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (imagen is not null && accion is not CaGuardarPantalla) throw new ErrorDominio("Esta acción no admite capturas.");
        if (accion is CaCargarAlcance) return ReemplazarPorAlcanceConfiguradoAsync(ejecucionId, ct);
        return ModificarAsync(ejecucionId, ct, async c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case CaIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case CaNavegar n: e.Navegar(n.Paso, n.Indice); break;
                case CaResponder x: e.Responder(x.EstructuraId, x.Pregunta, x.Valor); break;
                case CaObservar x: e.Observar(x.EstructuraId, x.Observacion); break;
                case CaGuardarEstructura x:
                    e.GuardarEstructura(x.EstructuraId, "E" + D.Ids.Nuevo().ToString("N")[^10..], x.PantallaId ?? "", x.Nombre, x.TipoEstructura, x.PerteneceA, x.Ubicacion);
                    break;
                case CaEliminarEstructura x: e.EliminarEstructura(x.EstructuraId); break;
                case CaGuardarPantalla x:
                {
                    e.ValidarPantalla(x.PantallaId, x.Nombre, x.Tarea, imagen is not null); // antes de guardar la imagen
                    ImagenRef? nueva = imagen is null ? null
                        : ImagenRef.DeEvidencia(await GuardarImagenAsync(c, imagen, RolDocumento.CapturaEvaluacion, ct));
                    var (reemplazada, cambio) = e.GuardarPantalla(x.PantallaId, "P" + D.Ids.Nuevo().ToString("N")[^10..], x.Nombre, x.Tarea, nueva);
                    if (cambio && x.PantallaId is not null) c.Mensaje = EvaluacionCategorizacion.MensajeCapturaActualizada;
                    return Liberar(reemplazada);
                }
                case CaVaciar: return e.Vaciar().SelectMany(p => Liberar(p.Captura)).ToList();
                case CaReiniciarRespuestas: e.ReiniciarRespuestas(); break;
                default: throw new ErrorDominio("Acción no válida.");
            }
            return [];
        });
    }

    private static IReadOnlyList<Guid> Liberar(ImagenRef? r) =>
        r?.Origen == OrigenImagen.Evidencia ? [Guid.Parse(r.Clave)] : [];

    protected override Task<EvaluacionCategorizacionDto> ADtoAsync(ContextoProcedimiento<EvaluacionCategorizacion> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var k = e.Conteos();
        return Task.FromResult(new EvaluacionCategorizacionDto(encabezado, s.Sistema, s.Pantallas, s.Estructuras, s.Paso, s.Indice,
            s.IndicacionesVistas, k.A, k.B, k.Respondidas, e.Resultado() is { } r ? AResultado(r) : null, c.Mensaje));
    }

    /// <summary><c>(100*a/b).toLocaleString('es-PE',{maximumFractionDigits:1})+' %'</c> y «a / b».</summary>
    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? FormatoMedida.Porcentaje(x, 1, " %") : "—", $"{r.A} / {r.B}");

    /// <summary>«Sí» / «No» / «Pendiente» (<c>yes(v)</c> del prototipo).</summary>
    public static string SiNo(bool? v) => v switch { true => "Sí", false => "No", _ => "Pendiente" };

    // ───────────── Ficha CSV (KEM_Categorizacion_Ficha.csv), mismo contenido que exportCSV() ─────────────

    protected override Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionCategorizacion> c, CancellationToken ct)
    {
        var s = c.Evaluacion.Estado;
        var (a, b, _) = c.Evaluacion.Conteos();
        PantallaCategorizacion? P(EstructuraCategorizacion x) => s.Pantallas.FirstOrDefault(p => p.Id == x.Pantalla);
        var filas = new List<IEnumerable<object?>>
        {
            new object?[] { "Métrica", "Understandable categorization of information" },
            new object?[] { "Sistema", s.Sistema },
            new object?[] { "A", a },
            new object?[] { "B", b },
            new object?[] { "X", (double)a / b },
            Array.Empty<object?>(),
            new object?[] { "Pantalla", "Tarea", "Estructura", "Tipo", "Pertenece a", "Familiar", "Conveniente", "A", "B", "Observación" },
        };
        filas.AddRange(s.Estructuras.Select(x => new object?[]
        {
            P(x)?.Nombre, P(x)?.Tarea, x.Nombre, x.Tipo, x.PerteneceA, SiNo(x.Familiar), SiNo(x.Conveniente),
            EvaluacionCategorizacion.CuentaEnA(x) ? 1 : 0, 1, x.Observacion
        }));
        return Task.FromResult(FichaHtml.Csv(NombreFicha, filas));
    }
}
