using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KEM.Infraestructura.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class IntegracionFasePrevia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "VinculosIntegracion",
                columns: table => new
                {
                    SistemaOrigen = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    EvaluacionExternaId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EjecucionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetricasSolicitadas = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    EvaluacionAccesibilidadId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    EvaluacionProteccionErroresId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreadoEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ActualizadoEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VinculosIntegracion", x => new { x.SistemaOrigen, x.EvaluacionExternaId });
                    table.ForeignKey(
                        name: "FK_VinculosIntegracion_Ejecuciones_EjecucionId",
                        column: x => x.EjecucionId,
                        principalTable: "Ejecuciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VinculosIntegracion_EjecucionId",
                table: "VinculosIntegracion",
                column: "EjecucionId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VinculosIntegracion");
        }
    }
}
