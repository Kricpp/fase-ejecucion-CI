extern alias web;
using System.Reflection;

namespace KEM.Pruebas.Arquitectura;

/// <summary>Verifica la regla de dependencias de la arquitectura hexagonal (Especificación §3).</summary>
public sealed class DependenciasHexagonalesPruebas
{
    private static readonly Assembly Dominio = typeof(KEM.Dominio.ErrorDominio).Assembly;
    private static readonly Assembly Aplicacion = typeof(KEM.Aplicacion.DependencyInjection).Assembly;
    private static readonly Assembly Infraestructura = typeof(KEM.Infraestructura.DependencyInjection).Assembly;
    private static readonly Assembly Api = typeof(KEM.Api.ManejadorErroresKem).Assembly;
    private static readonly Assembly Web = typeof(web::KEM.Web.Clientes.ClienteKemApi).Assembly;

    private static string[] Referencias(Assembly a) => a.GetReferencedAssemblies().Select(r => r.Name!).ToArray();

    [Fact]
    public void Dominio_no_depende_de_otros_proyectos_ni_de_frameworks_externos()
    {
        var refs = Referencias(Dominio);
        Assert.DoesNotContain(refs, r => r.StartsWith("KEM.", StringComparison.Ordinal));
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.DoesNotContain(refs, r => r.Contains("Http", StringComparison.Ordinal));
    }

    [Fact]
    public void Aplicacion_solo_depende_de_dominio()
    {
        var refs = Referencias(Aplicacion).Where(r => r.StartsWith("KEM.", StringComparison.Ordinal));
        Assert.Equal(["KEM.Dominio"], refs);
        Assert.DoesNotContain(Referencias(Aplicacion), r => r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Web_no_referencia_infraestructura_ni_ef()
    {
        var refs = Referencias(Web);
        Assert.DoesNotContain("KEM.Infraestructura", refs);
        Assert.DoesNotContain("KEM.Api", refs);
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Infraestructura_no_depende_de_api_ni_web()
    {
        var refs = Referencias(Infraestructura);
        Assert.DoesNotContain("KEM.Api", refs);
        Assert.DoesNotContain("KEM.Web", refs);
    }

    [Fact]
    public void Api_compone_aplicacion_e_infraestructura_sin_web()
    {
        var refs = Referencias(Api);
        Assert.Contains("KEM.Aplicacion", refs);
        Assert.Contains("KEM.Infraestructura", refs);
        Assert.DoesNotContain("KEM.Web", refs);
    }
}
