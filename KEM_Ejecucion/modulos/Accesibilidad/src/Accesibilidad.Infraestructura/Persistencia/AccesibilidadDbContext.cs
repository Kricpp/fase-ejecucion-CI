using Accesibilidad.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Accesibilidad.Infraestructura.Persistencia;

/// <summary>
/// Contexto EF Core independiente del proveedor (SQLite en desarrollo; otro por configuración).
/// Los enums se guardan como texto para que la base sea legible en la revisión de la tesis.
/// El catálogo de criterios no se persiste: vive en memoria y las respuestas lo referencian por Id.
/// </summary>
public sealed class AccesibilidadDbContext : DbContext
{
    public AccesibilidadDbContext(DbContextOptions<AccesibilidadDbContext> options) : base(options) { }

    public DbSet<Evaluacion> Evaluaciones => Set<Evaluacion>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Evaluacion>(e =>
        {
            e.ToTable("Evaluaciones");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Sistema).HasMaxLength(200).IsRequired();
            e.Property(x => x.UrlAmbiente).HasMaxLength(500);
            e.Property(x => x.Evaluador).HasMaxLength(200);
            e.Property(x => x.DocumentoOrigen).HasMaxLength(500);
            e.Property(x => x.NivelObjetivo).HasConversion<string>().HasMaxLength(3).IsRequired();
            e.Property(x => x.ObjetivoDeclarado).HasMaxLength(20).IsRequired().HasDefaultValue("Medio");
            e.Property(x => x.UsuarioAmbientePrueba).HasMaxLength(200);
            e.Property(x => x.ContrasenaAmbientePruebaCifrada).HasMaxLength(500);
            e.Property(x => x.PerfilesEvaluados)
                .HasConversion(
                    v => string.Join(',', v),
                    v => v.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<PerfilDiscapacidad>).ToList(),
                    new ValueComparer<List<PerfilDiscapacidad>>(
                        (a, c) => a!.SequenceEqual(c!),
                        v => v.Aggregate(0, (h, p) => HashCode.Combine(h, p)),
                        v => v.ToList()))
                .HasMaxLength(100)
                .IsRequired();
            e.Ignore(x => x.FuncionesEvaluables);

            e.HasMany(x => x.Funciones).WithOne().HasForeignKey(f => f.EvaluacionId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Idiomas).WithOne().HasForeignKey(i => i.EvaluacionId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Respuestas).WithOne().HasForeignKey(r => r.EvaluacionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Funcion>(f =>
        {
            f.ToTable("Funciones");
            f.HasKey(x => new { x.EvaluacionId, x.Id });
            f.Property(x => x.Id).HasMaxLength(50);
            f.Property(x => x.Nombre).HasMaxLength(200).IsRequired();
            f.Property(x => x.Descripcion).HasMaxLength(2000);
            f.Property(x => x.PaginaFuente).HasMaxLength(100);
            f.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            f.Property(x => x.Origen).HasMaxLength(30);
            f.Ignore(x => x.Confirmada);
        });

        b.Entity<Respuesta>(r =>
        {
            r.ToTable("Respuestas");
            // D2: una sola respuesta por (evaluación, función, criterio).
            r.HasKey(x => new { x.EvaluacionId, x.FuncionId, x.CriterioId });
            r.Property(x => x.FuncionId).HasMaxLength(50);
            r.Property(x => x.CriterioId).HasMaxLength(10);
            r.Property(x => x.Valor).HasConversion<string>().HasMaxLength(20);
            r.Property(x => x.Observacion).HasMaxLength(2000);
            r.Property(x => x.RutaEvidencia).HasMaxLength(500);
            // NoAction evita rutas de borrado en cascada múltiples en proveedores como SQL Server.
            r.HasOne<Funcion>().WithMany().HasForeignKey(x => new { x.EvaluacionId, x.FuncionId })
                .OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<IdiomaEvaluado>(i =>
        {
            i.ToTable("Idiomas");
            i.HasKey(x => new { x.EvaluacionId, x.Codigo });
            i.Property(x => x.Codigo).HasMaxLength(20);
            i.Property(x => x.Fuente).HasMaxLength(30);
        });

        // PostgreSQL (integración con KEM): «timestamp with time zone» solo admite DateTime con Kind = Utc. Las fechas
        // del modelo ya se generan en UTC; esto cubre las que lleguen sin Kind (p. ej. deserializadas). Con SQLite o
        // SQL Server no se aplica y el comportamiento queda igual que antes.
        if (Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            var aUtc = new ValueConverter<DateTime, DateTime>(
                v => v.Kind == DateTimeKind.Utc ? v : v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
                v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            var aUtcNulable = new ValueConverter<DateTime?, DateTime?>(
                v => v == null ? null : v.Value.Kind == DateTimeKind.Utc ? v : v.Value.Kind == DateTimeKind.Local ? v.Value.ToUniversalTime() : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc),
                v => v == null ? null : DateTime.SpecifyKind(v.Value, DateTimeKind.Utc));
            foreach (var propiedad in b.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
            {
                if (propiedad.ClrType == typeof(DateTime)) propiedad.SetValueConverter(aUtc);
                else if (propiedad.ClrType == typeof(DateTime?)) propiedad.SetValueConverter(aUtcNulable);
            }
        }
    }
}
