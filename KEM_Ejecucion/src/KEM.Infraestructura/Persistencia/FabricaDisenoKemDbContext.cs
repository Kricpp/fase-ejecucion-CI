using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace KEM.Infraestructura.Persistencia;

/// <summary>
/// Fábrica de diseño para `dotnet ef`: genera migraciones de PostgreSQL sin arrancar la API ni conectarse
/// (la cadena es ficticia y sin credenciales; generar migraciones no abre conexión).
/// </summary>
public sealed class FabricaDisenoKemDbContext : IDesignTimeDbContextFactory<KemDbContext>
{
    public KemDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<KemDbContext>().UseNpgsql("Host=localhost;Database=kem_diseno").Options);
}
