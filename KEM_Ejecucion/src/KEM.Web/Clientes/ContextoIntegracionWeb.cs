using KEM.Aplicacion.Contratos.V1;

namespace KEM.Web.Clientes;

/// <summary>
/// Incremento 9 · Estado de la integración con la fase previa visto desde la Web (un circuito = un ámbito): modo de
/// trabajo y vínculo de cada ejecución. Lo comparten la navegación lateral y las páginas para no repetir llamadas.
/// </summary>
public sealed class ContextoIntegracionWeb(ClienteKemApi api)
{
    private ModoKemDto? modo;
    private readonly Dictionary<Guid, VinculoEjecucionDto?> vinculos = [];

    /// <summary>Modo de KEM. Si la API no responde se lanza <see cref="ErrorApiKem"/> (no se guarda un modo supuesto).</summary>
    public async Task<ModoKemDto> ObtenerModoAsync(CancellationToken ct = default) =>
        modo ??= await api.ObtenerModoAsync(ct);

    /// <summary>Vínculo con la fase previa de la ejecución; null si se creó en KEM o si no se pudo consultar.</summary>
    public async Task<VinculoEjecucionDto?> ObtenerVinculoAsync(Guid ejecucionId, CancellationToken ct = default)
    {
        if (vinculos.TryGetValue(ejecucionId, out var v)) return v;
        try
        {
            v = await api.ObtenerVinculoAsync(ejecucionId, ct);
            vinculos[ejecucionId] = v;
            return v;
        }
        catch (ErrorApiKem)
        {
            return null; // informativo: no se cachea el fallo
        }
    }
}
