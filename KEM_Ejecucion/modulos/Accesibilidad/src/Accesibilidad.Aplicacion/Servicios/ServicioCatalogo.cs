using Accesibilidad.Aplicacion.Comun;
using Accesibilidad.Aplicacion.Evaluaciones;
using Accesibilidad.Aplicacion.Puertos;
using Accesibilidad.Dominio;

namespace Accesibilidad.Aplicacion.Servicios;

/// <summary>Criterios del catálogo que se aplicarán a un perfil con el nivel WCAG del objetivo (rango acumulativo, D4).</summary>
public sealed record ConteoCriteriosPerfilDto(PerfilDiscapacidad Perfil, int Criterios);

/// <summary>Conteo por perfil para una etiqueta del selector "Nivel objetivo".</summary>
public sealed record ConteoCriteriosObjetivoDto(string Objetivo, NivelWcag NivelWcag, IReadOnlyList<ConteoCriteriosPerfilDto> Perfiles);

public sealed class ServicioCatalogo
{
    private readonly ICatalogoCriterios _catalogo;

    public ServicioCatalogo(ICatalogoCriterios catalogo) => _catalogo = catalogo;

    /// <summary>Filtra el catálogo por nivel exacto (no acumulativo) y por perfil. Ambos filtros son opcionales.</summary>
    public Resultado<IReadOnlyList<CriterioDto>> Listar(string? nivel, string? perfil)
    {
        var errores = new Errores();
        NivelWcag? n = null;
        PerfilDiscapacidad? p = null;
        if (!string.IsNullOrWhiteSpace(nivel))
        {
            if (TextoDominio.TryNivel(nivel, out var v)) n = v;
            else errores.Agregar("nivel", "Use A, AA o AAA.");
        }
        if (!string.IsNullOrWhiteSpace(perfil))
        {
            if (TextoDominio.TryPerfil(perfil, out var v)) p = v;
            else errores.Agregar("perfil", $"Perfil desconocido. Valores: {TextoDominio.Valores<PerfilDiscapacidad>()}.");
        }
        if (errores.Hay) return Resultado<IReadOnlyList<CriterioDto>>.Invalido("Filtro no válido.", errores.ComoDiccionario());

        var lista = _catalogo.Todos
            .Where(c => n is null || c.Nivel == n)
            .Where(c => p is null || c.PerteneceA(p.Value))
            .Select(CriterioDto.Desde)
            .ToList();
        return Resultado<IReadOnlyList<CriterioDto>>.Ok(lista);
    }

    /// <summary>
    /// Para cada etiqueta del selector (MuyAlto, Alto, Medio, Basico) y cada perfil: cuántos criterios del catálogo
    /// pertenecen al perfil y tienen nivel ≤ el nivel WCAG del objetivo. Es lo que la matriz pedirá por función.
    /// </summary>
    public IReadOnlyList<ConteoCriteriosObjetivoDto> ContarPorPerfil() => ObjetivoEvaluacion.Valores
        .Select(o =>
        {
            var (nivel, objetivo) = ObjetivoEvaluacion.MapearObjetivoSeleccionado(o);
            var perfiles = Enum.GetValues<PerfilDiscapacidad>()
                .Select(p => new ConteoCriteriosPerfilDto(p, _catalogo.Todos.Count(c => c.EstaDentroDe(nivel) && c.PerteneceA(p))))
                .ToList();
            return new ConteoCriteriosObjetivoDto(objetivo, nivel, perfiles);
        })
        .ToList();
}
