using System.Globalization;
using KEM.Aplicacion.Contratos.V1;
using KEM.Aplicacion.Metricas.Procedimientos;
using KEM.Aplicacion.Metricas.RevisionFunciones;
using KEM.Dominio;
using KEM.Dominio.Metricas.Comun;
using KEM.Dominio.Metricas.MonitoreoEstado;

namespace KEM.Aplicacion.Metricas.MonitoreoEstado;

/// <summary>Casos de uso de UOp-5-S · Monitoreo del estado de funciones (prototipo M5).</summary>
public sealed class ProcedimientoMonitoreoEstado(DependenciasProcedimiento d)
    : ProcedimientoMetrica<EvaluacionMonitoreoEstado, EstadoMonitoreoEstado, EvaluacionMonitoreoEstadoDto>(d),
      IProcedimientoConAcciones<EvaluacionMonitoreoEstadoDto, AccionMonitoreoEstado>
{
    public const string Id = "UOp-5-S";
    public const string NombreFicha = "KEM_M5_Ficha_de_observacion.pdf";

    /// <summary>B ≥ 1 siempre en resultados (se exige al menos una función): no hay «No aplica».</summary>
    public static readonly EstrategiaProcedimiento Estrategia = new(Id, "1");

    public override string MetricaId => Id;
    protected override int VersionEsquema => 1;
    protected override string MensajeFichaIncompleta => EvaluacionMonitoreoEstado.MensajeIncompleto;

    /// <summary>El prototipo M5 no trae datos precargados: el evaluador registra las funciones.</summary>
    protected override Task<EvaluacionMonitoreoEstado> CrearNuevaAsync(Guid ejecucionId, CancellationToken ct) =>
        Task.FromResult(EvaluacionMonitoreoEstado.Crear(ejecucionId, Id));

    protected override Task<string?> HuellaAlcanceConfiguradoAsync(CancellationToken ct) => Task.FromResult<string?>(null);
    protected override EvaluacionMonitoreoEstado Rehidratar(EstadoMonitoreoEstado estado) => EvaluacionMonitoreoEstado.Rehidratar(estado);
    protected override EstadoMonitoreoEstado Instantanea(EvaluacionMonitoreoEstado e) => e.Estado;
    protected override OrigenAlcance? Origen(EvaluacionMonitoreoEstado e) => null;
    protected override IEnumerable<Guid> EvidenciasDe(EvaluacionMonitoreoEstado e) => [];

    /// <summary>Archivo auxiliar con funciones candidatas (propuesta de alcance; no es un contrato ni una extracción).</summary>
    public const string ArchivoPropuestas = "monitoreo-propuesto.json";

    private sealed record ArchivoPropuestasMo(string? Metrica, string? Sistema, List<PropuestaMo>? Funciones);
    private sealed record PropuestaMo(string? Nombre, string? EstadoAComprobar);

    /// <summary>Lee las propuestas; un archivo ausente o mal formado no bloquea la evaluación (entrada manual).</summary>
    private async Task<ArchivoPropuestasMo?> PropuestasAsync(CancellationToken ct)
    {
        try
        {
            var r = await D.Recursos.ObtenerAsync<ArchivoPropuestasMo>(Id, ArchivoPropuestas, ct);
            return r is not null && string.Equals(r.Datos.Metrica, Id, StringComparison.Ordinal) ? r.Datos : null;
        }
        catch (ErrorDominio) { return null; }
    }

    public async Task<EvaluacionMonitoreoEstadoDto> EjecutarAsync(Guid ejecucionId, AccionMonitoreoEstado accion, ArchivoCargado? imagen, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (imagen is not null) throw new ErrorDominio("Esta métrica no admite capturas.");
        var propuestas = accion is MoCargarPropuestas
            ? await PropuestasAsync(ct) ?? throw new ErrorDominio("No hay funciones propuestas configuradas para esta métrica.")
            : null;
        return await ModificarAsync(ejecucionId, ct, c =>
        {
            var e = c.Evaluacion;
            switch (accion)
            {
                case MoIndicacionesVistas: e.MarcarIndicacionesVistas(); break;
                case MoNavegar n: e.Navegar(n.Paso); break;
                case MoDatos x: e.DefinirDatos(x.Sistema, x.Evaluador); break;
                case MoAgregarFuncion x: e.AgregarFuncion("f" + D.Ids.Nuevo().ToString("N")[^12..], x.Nombre, x.Estados, x.Motivo); break;
                case MoEditarFuncion x: c.Mensaje = e.EditarFuncion(x.FuncionId, x.Nombre, x.Estados, x.Motivo); break;
                case MoEliminarFuncion x: e.EliminarFuncion(x.FuncionId); break;
                case MoResponder x: e.Responder(x.FuncionId, x.Valor); break;
                case MoObservar x: e.Observar(x.FuncionId, x.Observacion); break;
                case MoReiniciarRespuestas: e.ReiniciarRespuestas(); break;
                case MoNuevaEvaluacion: e.NuevaEvaluacion(); break;
                case MoCargarPropuestas:
                    var agregadas = e.AgregarCandidatas((propuestas!.Funciones ?? [])
                        .Select(f => (f.Nombre, (IReadOnlyList<string>)(string.IsNullOrWhiteSpace(f.EstadoAComprobar) ? [] : [f.EstadoAComprobar]))),
                        () => "f" + D.Ids.Nuevo().ToString("N")[^12..]);
                    if (e.Estado.Sistema.Length == 0 && !string.IsNullOrWhiteSpace(propuestas.Sistema)) e.DefinirDatos(propuestas.Sistema, null);
                    c.Mensaje = agregadas == 0 ? "Las funciones propuestas ya estaban registradas." : $"Se agregaron {agregadas} funciones propuestas. Verifícalas en el sistema.";
                    break;
                default: throw new ErrorDominio("Acción no válida.");
            }
        });
    }

    protected override async Task<EvaluacionMonitoreoEstadoDto> ADtoAsync(ContextoProcedimiento<EvaluacionMonitoreoEstado> c,
        EncabezadoProcedimientoDto encabezado, CancellationToken ct)
    {
        var e = c.Evaluacion;
        var s = e.Estado;
        var k = e.Conteos();
        var p = await PropuestasAsync(ct);
        return new EvaluacionMonitoreoEstadoDto(encabezado, s.Sistema, s.Evaluador, s.Funciones, s.Paso, s.IndicacionesVistas,
            Enumerable.Range(0, 3).Select(e.Permitido).ToList(), k.A, k.B, k.Respondidas,
            e.Resultado() is { } r ? AResultado(r) : null, c.Mensaje, p?.Funciones?.Count(f => !string.IsNullOrWhiteSpace(f.Nombre)) ?? 0, p?.Sistema);
    }

    /// <summary><c>(x*100).toLocaleString('es-PE',{maximumFractionDigits:1})+' %'</c> y «a / b».</summary>
    public static ResultadoMedidaDto AResultado(ResultadoMedida r) => new(r.A, r.B, r.X, r.Aplica, r.Formula,
        r.X is { } x ? FormatoMedida.Porcentaje(x, 1, " %") : "—", $"{r.A} / {r.B}");

    // ───────────── Ficha PDF (KEM_M5_Ficha_de_observacion.pdf), generador propio sin bibliotecas ─────────────

    protected override Task<ArchivoDescargable> GenerarFichaAsync(ContextoProcedimiento<EvaluacionMonitoreoEstado> c, CancellationToken ct)
    {
        var s = c.Evaluacion.Estado;
        var (a, b, _) = c.Evaluacion.Conteos();
        var ratio = b > 0 ? (decimal)a / b : 0m;
        var peru = CultureInfo.GetCultureInfo("es-PE");
        string Max(decimal v, int n) => Math.Round(v, n, MidpointRounding.AwayFromZero).ToString("#,##0." + new string('#', n), peru);

        var p = new GeneradorPdfFicha("OPERABILIDAD  /  UOp-5-S", "KEM | UOp-5-S | Ficha de observación");
        p.Parrafo("Ficha de observación", 22, true, separacion: 6);
        p.Parrafo("Monitoreo de estados", 14, true, separacion: 16);
        p.Campo("SISTEMA", s.Sistema);
        p.Campo("EVALUADOR", s.Evaluador);
        p.Campo("FECHA DE EMISIÓN", FichaHtml.FechaLargaLima(D.Reloj.Ahora));
        p.Seccion("1. Datos del instrumento");
        p.Campo("OBJETIVO", "Verificar si las funciones que necesitan seguimiento permiten conocer su estado.");
        p.Campo("PERFIL DEL EVALUADOR", "Usuarios líderes, usuarios clave o usuarios con mayor conocimiento de las actividades y procesos del trabajo.");
        p.Campo("TÉCNICA Y UNIDAD DE OBSERVACIÓN", "Observación manual mediante checklist. Unidad de observación: una función o proceso que se beneficia del monitoreo.");
        p.Campo("PREGUNTA PARA IDENTIFICAR B", "Con base en las actividades que usted realiza, ¿qué información debería monitorearse para asegurar el correcto desarrollo de su trabajo?");
        p.Campo("PREGUNTA DE VERIFICACIÓN", "¿El sistema permite conocer el estado de esta función?");
        p.Campo("CRITERIO DE REGISTRO", "Sí: permite consultar los estados o el avance requeridos para la función. No: no permite consultar esa información. Cada función identificada cuenta una sola vez en B; las respuestas Sí suman a A.");
        p.Seccion("2. Resultado");
        p.Parrafo($"A = {a}    |    B = {b}    |    X = A/B = {Max(ratio, 4)} ({Max(ratio * 100, 1)} %)", 13, true, separacion: 12);
        p.Parrafo($"Funciones con monitoreo: {a}. Funciones sin monitoreo: {b - a}. Total verificado: {b}.", 10, separacion: 12);
        p.Asegurar(180);
        p.Seccion("3. Registro de observación");
        for (var i = 0; i < s.Funciones.Count; i++)
        {
            var f = s.Funciones[i];
            p.Asegurar(130);
            p.Separador(21);
            p.Parrafo($"F{i + 1:00} | {f.Nombre}", 12, true, separacion: 10);
            p.Campo("ESTADOS O AVANCE QUE NECESITA CONOCER", string.Join("\n", f.Estados.Select((t, k) => $"{k + 1}. {t}")));
            if (f.Motivo.Length > 0) p.Campo("MOTIVO", f.Motivo);
            p.Parrafo($"¿Permite conocer su estado?   {(f.Respuesta == true ? "[X] Sí   [ ] No" : "[ ] Sí   [X] No")}      |      A: {(f.Respuesta == true ? 1 : 0)}      B: 1", 10, true, separacion: 10);
            p.Campo("OBSERVACIÓN", f.Observacion.Length > 0 ? f.Observacion : "Sin observaciones.");
            p.Espacio(5);
        }
        return Task.FromResult(new ArchivoDescargable(NombreFicha, "application/pdf", p.Documento()));
    }
}
