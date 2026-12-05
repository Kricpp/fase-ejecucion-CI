using ErrorProtectionEval.Models;

namespace ErrorProtectionEval.Services;

public record Medida(string Codigo, string Nombre, int A, int B, double? Valor)
{
    public bool Aplicable => B > 0;
}

public record ResultadoCalculo(
    Medida UEp1G,
    Medida UEp2S,
    Medida UEp3S,
    double? PromedioGeneral,
    string NivelProteccion,
    int TotalErrores,
    int SinProteccion,
    int CriticidadAlta,
    int CriticidadMedia,
    int CriticidadBaja);

public record CadenaReporte(string RaizId, List<string> ErrorIds, string Ruta, string? CriticidadMaxima, List<string> PuntosRecuperacion);

/// <summary>Cálculo de las medidas ISO/IEC 25023 §8.5.4 (Protección contra errores de usuario).</summary>
public class CalculoService
{
    public static readonly string[] Niveles = ["Baja", "Media", "Alta"];

    //   Prob\Sev  Baja   Media  Alta
    //   Baja      Baja   Baja   Media
    //   Media     Baja   Media  Alta
    //   Alta      Media  Alta   Alta
    private static readonly string[,] MatrizCriticidad =
    {
        { "Baja",  "Baja",  "Media" },
        { "Baja",  "Media", "Alta"  },
        { "Media", "Alta",  "Alta"  }
    };

    public static int IndiceNivel(string? nivel) => Array.IndexOf(Niveles, nivel);

    public static string? CalcularCriticidad(string? probabilidad, string? severidad)
    {
        int p = IndiceNivel(probabilidad), s = IndiceNivel(severidad);
        return p < 0 || s < 0 ? null : MatrizCriticidad[p, s];
    }

    /// <summary>Error sin protección = (Q1=Sí y Q2=No) o (Q5=Sí y Q6=No).</summary>
    public static bool EsSinProteccion(ErrorItem e)
        => (e.Q1 == true && e.Q2 == false) || (e.Q5 == true && e.Q6 == false);

    /// <summary>Normaliza dependencias (Q2/Q4/Q6 sólo aplican si Q1/Q3/Q5 = Sí) y recalcula la criticidad.</summary>
    public static void Normalizar(ErrorItem e)
    {
        if (e.Q1 != true) e.Q2 = null;
        if (e.Q3 != true) e.Q4 = null;
        if (e.Q5 != true) e.Q6 = null;

        if (EsSinProteccion(e))
        {
            e.Probabilidad = IndiceNivel(e.Probabilidad) >= 0 ? e.Probabilidad : null;
            e.Severidad = IndiceNivel(e.Severidad) >= 0 ? e.Severidad : null;
            e.Criticidad = CalcularCriticidad(e.Probabilidad, e.Severidad);
        }
        else
        {
            e.Probabilidad = e.Severidad = e.Criticidad = null;
        }
    }

    /// <summary>Un error está completo si Q1, Q3, Q5 tienen respuesta, las dependientes también, y si está sin protección tiene prob./sev.</summary>
    public static bool EstaRespondido(ErrorItem e)
    {
        if (e.Q1 is null || e.Q3 is null || e.Q5 is null) return false;
        if (e.Q1 == true && e.Q2 is null) return false;
        if (e.Q3 == true && e.Q4 is null) return false;
        if (e.Q5 == true && e.Q6 is null) return false;
        if (EsSinProteccion(e) && (e.Probabilidad is null || e.Severidad is null)) return false;
        return true;
    }

    public ResultadoCalculo Calcular(IReadOnlyCollection<ErrorItem> errores)
    {
        // UEp-1-G: Evitación de errores de operación
        int b1 = errores.Count(e => e.Q1 == true);
        int a1 = errores.Count(e => e.Q1 == true && e.Q2 == true);
        double? uep1g = b1 > 0 ? (double)a1 / b1 : null;

        // UEp-2-S: Corrección de errores de entrada
        int b2 = errores.Count(e => e.Q3 == true);
        int a2 = errores.Count(e => e.Q3 == true && e.Q4 == true);
        double? uep2s = b2 > 0 ? (double)a2 / b2 : null;

        // UEp-3-S: Recuperabilidad (incluye errores derivados que pueden ocurrir en operación)
        int b3 = errores.Count(e => e.Q5 == true);
        int a3 = errores.Count(e => e.Q5 == true && e.Q6 == true);
        double? uep3s = b3 > 0 ? (double)a3 / b3 : null;

        // Promedio general (solo medidas aplicables)
        var medidas = new[] { uep1g, uep2s, uep3s }.Where(m => m.HasValue).Select(m => m!.Value).ToList();
        double? promedio = medidas.Count > 0 ? medidas.Average() : null;

        var sinProt = errores.Where(EsSinProteccion).ToList();
        var crit = sinProt.Select(e => e.Criticidad ?? CalcularCriticidad(e.Probabilidad, e.Severidad)).ToList();
        int alta = crit.Count(c => c == "Alta"), media = crit.Count(c => c == "Media"), baja = crit.Count(c => c == "Baja");

        // Nivel de protección
        string nivel = alta > 0 ? "Bajo"
                     : media > 0 ? "Medio"
                     : sinProt.Count > 0 ? "Alto"
                     : "Muy alto";

        return new ResultadoCalculo(
            new Medida("UEp-1-G", "Evitación de errores de operación", a1, b1, uep1g),
            new Medida("UEp-2-S", "Corrección de errores de entrada", a2, b2, uep2s),
            new Medida("UEp-3-S", "Recuperabilidad de errores de usuario", a3, b3, uep3s),
            promedio, nivel, errores.Count, sinProt.Count, alta, media, baja);
    }

    /// <summary>Construye las cadenas de error (origen → derivados) y su criticidad máxima.</summary>
    public List<CadenaReporte> ConstruirCadenas(IReadOnlyCollection<ErrorItem> errores)
    {
        var porId = errores.Where(e => !string.IsNullOrWhiteSpace(e.ErrorId))
                           .GroupBy(e => e.ErrorId).ToDictionary(g => g.Key, g => g.First());
        var hijos = new Dictionary<string, List<string>>();
        void Enlazar(string padre, string hijo)
        {
            if (!porId.ContainsKey(padre) || !porId.ContainsKey(hijo) || padre == hijo) return;
            if (!hijos.TryGetValue(padre, out var l)) hijos[padre] = l = [];
            if (!l.Contains(hijo)) l.Add(hijo);
        }

        foreach (var e in porId.Values)
        {
            foreach (var d in SplitIds(e.DerivadoIds)) Enlazar(e.ErrorId, d);
            if (!string.IsNullOrWhiteSpace(e.OrigenId)) Enlazar(e.OrigenId.Trim(), e.ErrorId);
        }

        var tienePadre = hijos.Values.SelectMany(x => x).ToHashSet();
        var enlazados = hijos.Keys.Concat(tienePadre).Distinct().ToList();
        var raices = enlazados.Where(id => !tienePadre.Contains(id)).ToList();
        var visitadosGlobal = new HashSet<string>();
        var resultado = new List<CadenaReporte>();

        // Primero las raíces reales; luego, nodos en ciclos sin raíz que aún no se cubrieron.
        foreach (var raiz in raices.Concat(enlazados.Where(id => !raices.Contains(id))))
        {
            if (!raices.Contains(raiz) && visitadosGlobal.Contains(raiz)) continue;

            var miembros = new List<string>();
            var visit = new HashSet<string>();
            void Dfs(string id)
            {
                if (!visit.Add(id)) return;
                miembros.Add(id);
                if (hijos.TryGetValue(id, out var hs)) foreach (var h in hs) Dfs(h);
            }
            Dfs(raiz);
            visitadosGlobal.UnionWith(miembros);
            if (miembros.Count < 2) continue;

            var crit = miembros.Select(id => porId[id].Criticidad)
                               .Where(c => c is not null)
                               .OrderByDescending(IndiceNivel).FirstOrDefault();
            var puntos = miembros.Select(id => porId[id].PuntoRecuperacion)
                                 .Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!).Distinct().ToList();
            resultado.Add(new CadenaReporte(raiz, miembros, string.Join(" → ", miembros), crit, puntos));
        }
        return resultado;
    }

    public static IEnumerable<string> SplitIds(string? ids)
        => (ids ?? "").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
