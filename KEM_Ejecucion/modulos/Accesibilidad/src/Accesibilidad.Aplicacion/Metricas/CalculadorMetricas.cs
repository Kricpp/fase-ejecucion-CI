using Accesibilidad.Aplicacion.Configuracion;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Metricas;

/// <summary>
/// Fórmulas del modelo y clasificación por perfil. Es la única clase que calcula métricas.
///
/// Notación (sección 8 del encargo): L = NivelObjetivo; F = funciones con Estado ≠ Descartada;
/// d = perfil evaluado; C_L(f,d) = { c : d ∈ c.Perfiles, c.nivel ≤ L, valor(f,c) ∈ {Cumple, NoCumple} }.
///
/// Las secciones de la ficha se citan por su título porque la ficha no las numera
/// (ver README › "Dudas de la ficha").
/// </summary>
public sealed class CalculadorMetricas
{
    /// <summary>
    /// Divisor del índice general: Índice = (X21 + X22) / 2.
    /// Ficha › "Cálculo" › Índice general de accesibilidad.
    /// PENDIENTE: confirmar cláusula (P3). No hay cláusula de ISO/IEC 25023 identificada que respalde
    /// el promedio simple de X21 (UAc-1-G) y X22 (UAc-2-S).
    /// </summary>
    public const double DivisorIndiceGeneral = 2.0;

    private static readonly NivelWcag[] NivelesOrdenados = { NivelWcag.A, NivelWcag.AA, NivelWcag.AAA };

    private readonly ICatalogoCriterios _catalogo;
    private readonly ConfiguracionMetricas _config;

    public CalculadorMetricas(ICatalogoCriterios catalogo, ConfiguracionMetricas config)
    {
        _catalogo = catalogo;
        _config = config;
    }

    /// <summary>
    /// D8: pares (f,c) con f ∈ F, c.nivel ≤ L, c perteneciente a algún perfil evaluado y valor Pendiente.
    /// Los criterios de nivel superior a L se ignoran (D4).
    /// </summary>
    public IReadOnlyList<ParPendiente> ObtenerPendientes(Evaluacion evaluacion)
    {
        var valores = IndexarRespuestas(evaluacion);
        var perfiles = evaluacion.PerfilesEvaluados.Distinct().ToList();
        var criterios = _catalogo.Todos
            .Where(c => c.EstaDentroDe(evaluacion.NivelObjetivo) && c.PerteneceAAlguno(perfiles))
            .ToList();

        var pendientes = new List<ParPendiente>();
        foreach (var f in evaluacion.FuncionesEvaluables)
        {
            foreach (var c in criterios)
            {
                if (Valor(valores, f.Id, c.Id) != ValorRespuesta.Pendiente) continue;
                pendientes.Add(new ParPendiente(
                    f.Id, f.Nombre, c.Id, c.NombreEs, c.Nivel,
                    c.Perfiles.Where(perfiles.Contains).ToList()));
            }
        }
        return pendientes;
    }

    /// <summary>Calcula X21_d, X21, X22, el índice y el rango por perfil. Si hay pendientes (D8) no calcula.</summary>
    public ResultadoCalculo Calcular(Evaluacion evaluacion)
    {
        var pendientes = ObtenerPendientes(evaluacion);
        if (pendientes.Count > 0) return new ResultadoCalculo(null, pendientes);

        var valores = IndexarRespuestas(evaluacion);
        var funciones = evaluacion.FuncionesEvaluables.ToList();
        var nivelObjetivo = evaluacion.NivelObjetivo;
        var avisos = new List<string>();

        var perfiles = evaluacion.PerfilesEvaluados.Distinct()
            .Select(d => CalcularPerfil(d, nivelObjetivo, funciones, valores))
            .ToList();

        // X21(L) = promedio de X21_d(L) sobre los perfiles evaluados, ignorando nulos.
        // Ficha › "Cálculo" › X21 por perfil (UAc-1-G) › "X21 global: promedio de X21_d sobre los perfiles evaluados".
        var conDatos = perfiles.Where(p => p.X21.HasValue).ToList();
        var sinDatos = perfiles.Where(p => !p.X21.HasValue).Select(p => p.Perfil).ToList();
        double? x21 = conDatos.Count == 0 ? null : conDatos.Average(p => p.X21!.Value);
        if (sinDatos.Count > 0)
            avisos.Add($"Perfiles SinDatos (B = 0), sin rango y excluidos del promedio X21: {string.Join(", ", sinDatos)}.");
        if (x21 is null) avisos.Add("X21 es nulo: todos los perfiles evaluados son SinDatos.");

        var idiomas = CalcularIdiomas(evaluacion);
        if (idiomas.X22 is null) avisos.Add("X22 no se puede calcular: no hay idiomas requeridos registrados.");

        // Índice general = (X21 + X22) / 2, expresado como porcentaje.
        // Ficha › "Cálculo" › Índice general de accesibilidad. Divisor: ver DivisorIndiceGeneral (P3).
        double? indice = x21.HasValue && idiomas.X22.HasValue
            ? (x21.Value + idiomas.X22.Value) / DivisorIndiceGeneral
            : null;
        if (indice is null)
            avisos.Add(x21 is null
                ? "El índice general es nulo porque X21 es nulo (todos los perfiles son SinDatos)."
                : "El índice general es nulo porque X22 es nulo.");

        return new ResultadoCalculo(
            new ResultadoMetricas(
                evaluacion.Id, nivelObjetivo, perfiles, x21, sinDatos, idiomas,
                indice, indice * 100.0, avisos),
            Array.Empty<ParPendiente>());
    }

    private MetricaPerfil CalcularPerfil(
        PerfilDiscapacidad d,
        NivelWcag nivelObjetivo,
        IReadOnlyList<Funcion> funciones,
        IReadOnlyDictionary<(string, string), Respuesta> valores)
    {
        // Criterios de d dentro del rango acumulativo (D4).
        var criteriosDL = _catalogo.Todos.Where(c => c.PerteneceA(d) && c.EstaDentroDe(nivelObjetivo)).ToList();

        int a = 0, b = 0;
        var detalle = new List<FuncionEnPerfil>();
        var incumplimientos = new List<Incumplimiento>();

        foreach (var f in funciones)
        {
            // C_L(f,d): criterios de d con nivel ≤ L y valor Cumple o NoCumple. NoAplica no entra (D5).
            // Ficha › "Cálculo" › B(d): "funciones con al menos un criterio aplicable al perfil d".
            var cLfd = criteriosDL
                .Select(c => (c, v: Valor(valores, f.Id, c.Id)))
                .Where(x => x.v is ValorRespuesta.Cumple or ValorRespuesta.NoCumple)
                .ToList();

            if (cLfd.Count == 0)
            {
                // Ficha › "Cálculo": "Las funciones sin criterios aplicables no entran en B (duda 5)".
                detalle.Add(new FuncionEnPerfil(f.Id, f.Nombre, 0, null));
                continue;
            }

            // B_L(d): funciones f ∈ F con |C_L(f,d)| ≥ 1.
            b++;

            // usable_L(f,d) ⇔ ningún c ∈ C_L(f,d) tiene NoCumple.
            // Ficha › "Regla para decidir si una función es usable" › Regla A – Conjuntiva (D6).
            // PENDIENTE: pesos por nivel (sin fuente); no se usan
            var usable = cLfd.All(x => x.v != ValorRespuesta.NoCumple);

            // A_L(d): funciones con |C_L(f,d)| ≥ 1 y usable_L(f,d).
            if (usable) a++;

            detalle.Add(new FuncionEnPerfil(f.Id, f.Nombre, cLfd.Count, usable));
            foreach (var (c, _) in cLfd.Where(x => x.v == ValorRespuesta.NoCumple))
            {
                var r = valores[(f.Id, c.Id)];
                incumplimientos.Add(new Incumplimiento(
                    f.Id, f.Nombre, c.Id, c.NombreEs, c.Nivel, r.Observacion, r.RutaEvidencia));
            }
        }

        // X21_d(L) = A_L(d) / B_L(d); nulo ("sin datos") si B_L(d) = 0.
        // Ficha › "Cálculo" › X21 por perfil (UAc-1-G): X21_d = A(d) / B(d).
        double? x21d = b == 0 ? null : (double)a / b;

        // D7 (confirmada): con B_L(d) = 0 el rango es SinDatos; no se evalúan niveles (no cuenta como cumplido).
        // Con B_L(d) ≥ 1 se aplica la regla por niveles. Ficha › "Clasificación por nivel WCAG".
        var cumplidos = b == 0
            ? new Dictionary<NivelWcag, bool>()
            : NivelesOrdenados
                .Where(n => n <= nivelObjetivo)
                .ToDictionary(n => n, n => NivelCumplido(d, n, funciones, valores));
        var rango = b == 0 ? RangoAccesibilidad.SinDatos : Clasificar(cumplidos, nivelObjetivo);

        // Salida por nivel: un elemento por cada nivel ≤ L, en orden A, AA, AAA. Solo expone D7; el rango no depende de ella.
        var niveles = NivelesOrdenados
            .Where(n => n <= nivelObjetivo)
            .Select(n => EvaluarNivel(d, n, funciones, valores))
            .ToList();

        // P1: umbral de aprobación por perfil; si no está definido, no se juzga.
        double? umbral = _config.UmbralAprobadoPorPerfil is { } u && u.TryGetValue(d, out var valorUmbral)
            ? valorUmbral
            : null;
        bool? alcanza = umbral.HasValue && x21d.HasValue ? x21d.Value >= umbral.Value : null;

        return new MetricaPerfil(d, a, b, x21d, rango, EtiquetasRango.De(rango), niveles,
            b == 0, umbral, alcanza, incumplimientos, detalle);
    }

    /// <summary>
    /// Estado del nivel n para d sobre todas las funciones de F:
    /// NoCumple si algún par tiene NoCumple; SinDatos si ningún par tiene Cumple ni NoCumple; Cumple en otro caso
    /// (NoAplica cuenta como cumplido).
    /// </summary>
    private NivelPerfil EvaluarNivel(
        PerfilDiscapacidad d,
        NivelWcag nivel,
        IReadOnlyList<Funcion> funciones,
        IReadOnlyDictionary<(string, string), Respuesta> valores)
    {
        var hayVerificados = false;
        var noCumplidos = new HashSet<string>();
        foreach (var c in _catalogo.Todos.Where(c => c.Nivel == nivel && c.PerteneceA(d)))
        {
            foreach (var f in funciones)
            {
                var v = Valor(valores, f.Id, c.Id);
                if (v is ValorRespuesta.Cumple or ValorRespuesta.NoCumple) hayVerificados = true;
                if (v == ValorRespuesta.NoCumple) noCumplidos.Add(c.Id);
            }
        }

        var estado = noCumplidos.Count > 0 ? EstadoNivel.NoCumple
            : hayVerificados ? EstadoNivel.Cumple
            : EstadoNivel.SinDatos;
        return new NivelPerfil(nivel, estado, noCumplidos.Count);
    }

    /// <summary>
    /// D7: el nivel n "se cumple" para d si, en todas las funciones de F, ningún par (f,c) con c.nivel = n y
    /// d ∈ c.Perfiles tiene NoCumple. NoAplica cuenta como cumplido salvo que la configuración diga lo contrario.
    /// Ficha › "Clasificación por nivel WCAG".
    /// </summary>
    private bool NivelCumplido(
        PerfilDiscapacidad d,
        NivelWcag nivel,
        IReadOnlyList<Funcion> funciones,
        IReadOnlyDictionary<(string, string), Respuesta> valores)
    {
        foreach (var c in _catalogo.Todos.Where(c => c.Nivel == nivel && c.PerteneceA(d)))
        {
            foreach (var f in funciones)
            {
                var v = Valor(valores, f.Id, c.Id);
                if (v == ValorRespuesta.NoCumple) return false;
                if (v == ValorRespuesta.NoAplica && !_config.NoAplicaCuentaComoCumpleEnClasificacion) return false;
            }
        }
        return true;
    }

    /// <summary>
    /// D7, rango dentro del nivel objetivo, solo para perfiles con B_L(d) ≥ 1 (con B_L(d) = 0 el rango es SinDatos):
    /// Básico si no se cumple A; Medio si se cumple A y (L = A o no se cumple AA);
    /// Alto si se cumplen A y AA y (L = AA o no se cumple AAA); Muy alto si se cumplen A, AA y AAA.
    /// Ficha › "Clasificación por nivel WCAG" (tabla Rango/Condición).
    /// </summary>
    public static RangoAccesibilidad Clasificar(IReadOnlyDictionary<NivelWcag, bool> cumplidos, NivelWcag nivelObjetivo)
    {
        bool Cumple(NivelWcag n) => cumplidos.TryGetValue(n, out var v) && v;

        if (!Cumple(NivelWcag.A)) return RangoAccesibilidad.Basico;
        if (nivelObjetivo == NivelWcag.A || !Cumple(NivelWcag.AA)) return RangoAccesibilidad.Medio;
        if (nivelObjetivo == NivelWcag.AA || !Cumple(NivelWcag.AAA)) return RangoAccesibilidad.Alto;
        return RangoAccesibilidad.MuyAlto;
    }

    /// <summary>
    /// X22 = idiomas implementados / idiomas requeridos. Solo cuentan los idiomas requeridos; un idioma
    /// implementado que no es requerido no suma. Nulo si no hay idiomas requeridos.
    /// Ficha › "Cálculo" › X22 (UAc-2-S).
    /// </summary>
    private static MetricaIdiomas CalcularIdiomas(Evaluacion evaluacion)
    {
        var requeridos = evaluacion.Idiomas.Where(i => i.Requerido).OrderBy(i => i.Codigo).ToList();
        var cumplidos = requeridos.Where(i => i.Implementado).Select(i => i.Codigo).ToList();
        var faltantes = requeridos.Where(i => !i.Implementado).Select(i => i.Codigo).ToList();
        double? x22 = requeridos.Count == 0 ? null : (double)cumplidos.Count / requeridos.Count;
        return new MetricaIdiomas(requeridos.Count, cumplidos.Count, x22, cumplidos, faltantes);
    }

    private static Dictionary<(string, string), Respuesta> IndexarRespuestas(Evaluacion evaluacion) =>
        evaluacion.Respuestas
            .GroupBy(r => (r.FuncionId, r.CriterioId))
            .ToDictionary(g => g.Key, g => g.Last());

    private static ValorRespuesta Valor(
        IReadOnlyDictionary<(string, string), Respuesta> valores, string funcionId, string criterioId) =>
        valores.TryGetValue((funcionId, criterioId), out var r) ? r.Valor : ValorRespuesta.Pendiente;
}
