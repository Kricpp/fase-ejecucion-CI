namespace KEM.Dominio.Calculo;

/// <summary>
/// Resultado determinista de una medida X = A/B (ISO/IEC 25023:2016). Con B = 0 el resultado «no aplica» (X = null),
/// tal como lo presentan los prototipos L_M1 y AR_M1 («No aplica»); nunca se convierte en cero.
/// </summary>
public sealed record ResultadoProporcion
{
    public int A { get; }
    public int B { get; }

    /// <summary>X = A/B en [0, 1]; null cuando B = 0.</summary>
    public decimal? X => B == 0 ? null : (decimal)A / B;

    public bool Aplica => B > 0;

    private ResultadoProporcion(int a, int b)
    {
        A = a;
        B = b;
    }

    /// <summary>Calcula X = A/B validando 0 ≤ A ≤ B.</summary>
    public static ResultadoProporcion Calcular(int a, int b)
    {
        if (a < 0 || b < 0) throw new ErrorDominio("A y B no pueden ser negativos.");
        if (a > b) throw new ErrorDominio("A no puede ser mayor que B.");
        return new ResultadoProporcion(a, b);
    }
}
