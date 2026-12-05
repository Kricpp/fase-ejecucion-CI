using ErrorProtectionEval.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ErrorProtectionEval.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Evaluacion> Evaluaciones => Set<Evaluacion>();
    public DbSet<Paso> Pasos => Set<Paso>();
    public DbSet<ErrorItem> Errores => Set<ErrorItem>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Evaluacion>(e =>
        {
            e.ToTable("Evaluaciones");
            e.Property(x => x.Nombre).IsRequired();
            e.HasMany(x => x.Pasos).WithOne().HasForeignKey(p => p.EvaluacionId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Errores).WithOne().HasForeignKey(p => p.EvaluacionId).OnDelete(DeleteBehavior.Cascade);
        });

        mb.Entity<Paso>(e =>
        {
            e.ToTable("Pasos");
            e.HasIndex(x => new { x.EvaluacionId, x.PasoId });
        });

        mb.Entity<ErrorItem>(e =>
        {
            e.ToTable("Errores");
            e.HasIndex(x => new { x.EvaluacionId, x.ErrorId });
        });

        // PostgreSQL (integración con KEM): «timestamp with time zone» solo admite DateTime en UTC, pero la app usa
        // DateTime.Now. Se guarda en UTC y se devuelve en hora local, así la API muestra las mismas fechas que con
        // SQLite. Con SQLite no se aplica.
        if (Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            var horaLocal = new ValueConverter<DateTime, DateTime>(
                v => v.Kind == DateTimeKind.Utc ? v : DateTime.SpecifyKind(v, DateTimeKind.Local).ToUniversalTime(),
                v => DateTime.SpecifyKind(v, DateTimeKind.Utc).ToLocalTime());
            foreach (var propiedad in mb.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
                if (propiedad.ClrType == typeof(DateTime)) propiedad.SetValueConverter(horaLocal);
        }
    }
}
