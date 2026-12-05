using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KEM.Infraestructura.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class RevisionFuncionesYEvidencias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EvaluacionesRevisionFunciones",
                columns: table => new
                {
                    EjecucionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetricaId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DocumentoId = table.Column<Guid>(type: "uuid", nullable: true),
                    DocumentoNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DocumentoConfirmado = table.Column<bool>(type: "boolean", nullable: false),
                    SrsExtraccionId = table.Column<Guid>(type: "uuid", nullable: true),
                    SrsExtraccionNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    EtiquetaDemostracion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Paso = table.Column<int>(type: "integer", nullable: false),
                    IndiceRevision = table.Column<int>(type: "integer", nullable: false),
                    IndicacionesVistas = table.Column<bool>(type: "boolean", nullable: false),
                    ActualizadaEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluacionesRevisionFunciones", x => new { x.EjecucionId, x.MetricaId });
                    table.ForeignKey(
                        name: "FK_EvaluacionesRevisionFunciones_Ejecuciones_EjecucionId",
                        column: x => x.EjecucionId,
                        principalTable: "Ejecuciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Evidencias",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EjecucionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetricaId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Rol = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Extension = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Tamano = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Contenido = table.Column<byte[]>(type: "bytea", nullable: false),
                    CargadaEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Evidencias", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Evidencias_Ejecuciones_EjecucionId",
                        column: x => x.EjecucionId,
                        principalTable: "Ejecuciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FuncionesInventario",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EjecucionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetricaId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Referencia = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Origen = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Implementada = table.Column<bool>(type: "boolean", nullable: true),
                    Revision = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Observacion = table.Column<string>(type: "character varying(3000)", maxLength: 3000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FuncionesInventario", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FuncionesInventario_EvaluacionesRevisionFunciones_Ejecucion~",
                        columns: x => new { x.EjecucionId, x.MetricaId },
                        principalTable: "EvaluacionesRevisionFunciones",
                        principalColumns: new[] { "EjecucionId", "MetricaId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Evidencias_EjecucionId_MetricaId",
                table: "Evidencias",
                columns: new[] { "EjecucionId", "MetricaId" });

            migrationBuilder.CreateIndex(
                name: "IX_FuncionesInventario_EjecucionId_MetricaId_Orden",
                table: "FuncionesInventario",
                columns: new[] { "EjecucionId", "MetricaId", "Orden" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Evidencias");

            migrationBuilder.DropTable(
                name: "FuncionesInventario");

            migrationBuilder.DropTable(
                name: "EvaluacionesRevisionFunciones");
        }
    }
}
