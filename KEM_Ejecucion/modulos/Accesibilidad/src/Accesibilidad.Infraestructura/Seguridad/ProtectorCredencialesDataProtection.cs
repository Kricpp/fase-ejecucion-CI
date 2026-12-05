using Accesibilidad.Aplicacion.Puertos;
using Microsoft.AspNetCore.DataProtection;

namespace Accesibilidad.Infraestructura.Seguridad;

/// <summary>
/// Cifra las credenciales del ambiente de prueba con ASP.NET Core Data Protection (purpose propio). Las claves de
/// Data Protection las gestiona el framework (en Windows, el perfil del usuario); si se pierden, las contraseñas
/// guardadas dejan de poder descifrarse y hay que volver a cargarlas.
/// </summary>
public sealed class ProtectorCredencialesDataProtection : IProtectorCredenciales
{
    public const string Proposito = "Accesibilidad.Credenciales";

    private readonly IDataProtector _protector;

    public ProtectorCredencialesDataProtection(IDataProtectionProvider proveedor) =>
        _protector = proveedor.CreateProtector(Proposito);

    public string Proteger(string textoEnClaro) => _protector.Protect(textoEnClaro);

    public string Desproteger(string textoCifrado) => _protector.Unprotect(textoCifrado);
}
