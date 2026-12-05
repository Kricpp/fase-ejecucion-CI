using Microsoft.EntityFrameworkCore;

namespace KEM.Infraestructura.Persistencia;

/// <summary>Modelo de persistencia (separado del dominio para mantener el núcleo libre de EF).</summary>
public sealed class EjecucionRegistro
{
    public Guid Id { get; set; }
    public string ProductoSoftware { get; set; } = "";
    public string? Descripcion { get; set; }
    public string? Evaluador { get; set; }
    public string Origen { get; set; } = "";
    public DateTimeOffset CreadaEn { get; set; }
    public DateTimeOffset ActualizadaEn { get; set; }
    public string VersionCatalogo { get; set; } = "";
    public List<SubcaracteristicaSeleccionadaRegistro> Subcaracteristicas { get; set; } = [];
    public List<MetricaSeleccionadaRegistro> Metricas { get; set; } = [];
    public List<ProgresoMetricaRegistro> Progreso { get; set; } = [];
}

public sealed class ProgresoMetricaRegistro
{
    public Guid EjecucionId { get; set; }
    public string MetricaId { get; set; } = "";
    public string Estado { get; set; } = "";
    public string VersionMetrica { get; set; } = "";
    public string? JustificacionNoAplica { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}

public sealed class SubcaracteristicaSeleccionadaRegistro
{
    public Guid EjecucionId { get; set; }
    public string Codigo { get; set; } = "";
}

public sealed class MetricaSeleccionadaRegistro
{
    public Guid EjecucionId { get; set; }
    public string MetricaId { get; set; } = "";
}

/// <summary>Estado persistido del procedimiento de revisión de funciones (ULe-1-G, UAp-1-G) de una ejecución.</summary>
public sealed class EvaluacionFuncionesRegistro
{
    public Guid EjecucionId { get; set; }
    public string MetricaId { get; set; } = "";
    public Guid? DocumentoId { get; set; }
    public string? DocumentoNombre { get; set; }
    public bool DocumentoConfirmado { get; set; }
    public Guid? SrsExtraccionId { get; set; }
    public string? SrsExtraccionNombre { get; set; }
    public string? EtiquetaDemostracion { get; set; }
    /// <summary>Modalidad de la documentación (ULe-1-G): nula = sin elegir (columnas añadidas sin alterar filas previas).</summary>
    public string? ModalidadDocumentacion { get; set; }
    public string? EnlaceDocumentacionNombre { get; set; }
    public string? EnlaceDocumentacionUrl { get; set; }
    public int Paso { get; set; }
    public int IndiceRevision { get; set; }
    public bool IndicacionesVistas { get; set; }
    public DateTimeOffset ActualizadaEn { get; set; }
    public List<FuncionInventarioRegistro> Funciones { get; set; } = [];
}

public sealed class FuncionInventarioRegistro
{
    public Guid Id { get; set; }
    public Guid EjecucionId { get; set; }
    public string MetricaId { get; set; } = "";
    public int Orden { get; set; }
    public string Nombre { get; set; } = "";
    public string Referencia { get; set; } = "";
    public string Origen { get; set; } = "";
    public bool? Implementada { get; set; }
    public string Revision { get; set; } = "";
    public string Observacion { get; set; } = "";
}

/// <summary>Evidencia documental cargada por un evaluador. El contenido se guarda en la base (bytea), nunca en wwwroot.</summary>
public sealed class EvidenciaRegistro
{
    public Guid Id { get; set; }
    public Guid EjecucionId { get; set; }
    public string MetricaId { get; set; } = "";
    public string Rol { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Extension { get; set; } = "";
    public long Tamano { get; set; }
    public string Sha256 { get; set; } = "";
    public byte[] Contenido { get; set; } = [];
    public DateTimeOffset CargadaEn { get; set; }
}

public sealed class KemDbContext(DbContextOptions<KemDbContext> options) : DbContext(options)
{
    public DbSet<EjecucionRegistro> Ejecuciones => Set<EjecucionRegistro>();
    public DbSet<EvaluacionFuncionesRegistro> EvaluacionesFunciones => Set<EvaluacionFuncionesRegistro>();
    public DbSet<EvidenciaRegistro> Evidencias => Set<EvidenciaRegistro>();
    public DbSet<EstadoMetricaRegistro> EstadosMetrica => Set<EstadoMetricaRegistro>();
    public DbSet<VinculoIntegracionRegistro> VinculosIntegracion => Set<VinculoIntegracionRegistro>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EjecucionRegistro>(e =>
        {
            e.ToTable("Ejecuciones");
            e.HasKey(x => x.Id);
            e.Property(x => x.ProductoSoftware).HasMaxLength(200).IsRequired();
            e.Property(x => x.Descripcion).HasMaxLength(1000);
            e.Property(x => x.Evaluador).HasMaxLength(200);
            e.Property(x => x.Origen).HasMaxLength(40).IsRequired();
            e.Property(x => x.VersionCatalogo).HasMaxLength(40).IsRequired();
            e.HasMany(x => x.Subcaracteristicas).WithOne().HasForeignKey(x => x.EjecucionId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Metricas).WithOne().HasForeignKey(x => x.EjecucionId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Progreso).WithOne().HasForeignKey(x => x.EjecucionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.ActualizadaEn);
        });

        modelBuilder.Entity<ProgresoMetricaRegistro>(e =>
        {
            e.ToTable("ProgresoMetricas");
            e.HasKey(x => new { x.EjecucionId, x.MetricaId });
            e.Property(x => x.MetricaId).HasMaxLength(20);
            e.Property(x => x.Estado).HasMaxLength(20).IsRequired();
            e.Property(x => x.VersionMetrica).HasMaxLength(40).IsRequired();
            e.Property(x => x.JustificacionNoAplica).HasMaxLength(1000);
        });

        modelBuilder.Entity<SubcaracteristicaSeleccionadaRegistro>(e =>
        {
            e.ToTable("SeleccionSubcaracteristicas");
            e.HasKey(x => new { x.EjecucionId, x.Codigo });
            e.Property(x => x.Codigo).HasMaxLength(60);
        });

        modelBuilder.Entity<MetricaSeleccionadaRegistro>(e =>
        {
            e.ToTable("SeleccionMetricas");
            e.HasKey(x => new { x.EjecucionId, x.MetricaId });
            e.Property(x => x.MetricaId).HasMaxLength(20);
        });

        modelBuilder.Entity<EvaluacionFuncionesRegistro>(e =>
        {
            e.ToTable("EvaluacionesRevisionFunciones");
            e.HasKey(x => new { x.EjecucionId, x.MetricaId });
            e.Property(x => x.MetricaId).HasMaxLength(20);
            e.Property(x => x.DocumentoNombre).HasMaxLength(200);
            e.Property(x => x.SrsExtraccionNombre).HasMaxLength(200);
            e.Property(x => x.EtiquetaDemostracion).HasMaxLength(300);
            e.Property(x => x.ModalidadDocumentacion).HasMaxLength(20);
            e.Property(x => x.EnlaceDocumentacionNombre).HasMaxLength(200);
            e.Property(x => x.EnlaceDocumentacionUrl).HasMaxLength(2000);
            e.HasOne<EjecucionRegistro>().WithMany().HasForeignKey(x => x.EjecucionId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Funciones).WithOne().HasForeignKey(x => new { x.EjecucionId, x.MetricaId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FuncionInventarioRegistro>(e =>
        {
            e.ToTable("FuncionesInventario");
            e.HasKey(x => x.Id);
            // El Id lo asigna el dominio: sin esto EF trataría las funciones nuevas como existentes (UPDATE).
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.MetricaId).HasMaxLength(20);
            e.Property(x => x.Nombre).HasMaxLength(250).IsRequired();
            e.Property(x => x.Referencia).HasMaxLength(250).IsRequired();
            e.Property(x => x.Origen).HasMaxLength(30).IsRequired();
            e.Property(x => x.Revision).HasMaxLength(20).IsRequired();
            e.Property(x => x.Observacion).HasMaxLength(3000).IsRequired();
            e.HasIndex(x => new { x.EjecucionId, x.MetricaId, x.Orden });
        });

        modelBuilder.Entity<EvidenciaRegistro>(e =>
        {
            e.ToTable("Evidencias");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.MetricaId).HasMaxLength(20).IsRequired();
            e.Property(x => x.Rol).HasMaxLength(40).IsRequired();
            e.Property(x => x.Nombre).HasMaxLength(200).IsRequired();
            e.Property(x => x.Extension).HasMaxLength(10).IsRequired();
            e.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            e.HasOne<EjecucionRegistro>().WithMany().HasForeignKey(x => x.EjecucionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.EjecucionId, x.MetricaId });
        });

        // Incrementos 4–6 (D-31): una instantánea jsonb por (ejecución, métrica).
        modelBuilder.Entity<EstadoMetricaRegistro>(e =>
        {
            e.ToTable("EstadosMetrica");
            e.HasKey(x => new { x.EjecucionId, x.MetricaId });
            e.Property(x => x.MetricaId).HasMaxLength(20);
            e.Property(x => x.Tipo).HasMaxLength(80).IsRequired();
            e.Property(x => x.Datos).HasColumnType("jsonb").IsRequired();
            e.HasOne<EjecucionRegistro>().WithMany().HasForeignKey(x => x.EjecucionId).OnDelete(DeleteBehavior.Cascade);
        });

        // Incremento 9: vínculo con la fase previa (Framework). Un ID externo por sistema tiene una sola ejecución.
        modelBuilder.Entity<VinculoIntegracionRegistro>(e =>
        {
            e.ToTable("VinculosIntegracion");
            e.HasKey(x => new { x.SistemaOrigen, x.EvaluacionExternaId });
            e.Property(x => x.SistemaOrigen).HasMaxLength(60);
            e.Property(x => x.EvaluacionExternaId).HasMaxLength(100);
            e.Property(x => x.MetricasSolicitadas).HasMaxLength(1000).IsRequired();
            e.Property(x => x.EvaluacionAccesibilidadId).HasMaxLength(100);
            e.Property(x => x.EvaluacionProteccionErroresId).HasMaxLength(100);
            e.Property(x => x.UrlRetorno).HasMaxLength(KEM.Dominio.Integracion.VinculoIntegracion.LongitudMaximaUrlRetorno);
            e.HasIndex(x => x.ActualizadoEn);
            e.HasIndex(x => x.EjecucionId).IsUnique();
            e.HasOne<EjecucionRegistro>().WithMany().HasForeignKey(x => x.EjecucionId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
