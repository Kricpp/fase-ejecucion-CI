using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KEM.Infraestructura.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class EstadosMetricaProcedimientos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EstadosMetrica",
                columns: table => new
                {
                    EjecucionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetricaId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Tipo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    VersionEsquema = table.Column<int>(type: "integer", nullable: false),
                    Datos = table.Column<string>(type: "jsonb", nullable: false),
                    ActualizadoEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstadosMetrica", x => new { x.EjecucionId, x.MetricaId });
                    table.ForeignKey(
                        name: "FK_EstadosMetrica_Ejecuciones_EjecucionId",
                        column: x => x.EjecucionId,
                        principalTable: "Ejecuciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EstadosMetrica");
        }
    }
}
