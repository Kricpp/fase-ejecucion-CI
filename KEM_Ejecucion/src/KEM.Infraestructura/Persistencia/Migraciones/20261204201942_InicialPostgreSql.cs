using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KEM.Infraestructura.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class InicialPostgreSql : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Ejecuciones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductoSoftware = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Evaluador = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Origen = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreadaEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ActualizadaEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    VersionCatalogo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ejecuciones", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProgresoMetricas",
                columns: table => new
                {
                    EjecucionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetricaId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    VersionMetrica = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    JustificacionNoAplica = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ActualizadoEn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgresoMetricas", x => new { x.EjecucionId, x.MetricaId });
                    table.ForeignKey(
                        name: "FK_ProgresoMetricas_Ejecuciones_EjecucionId",
                        column: x => x.EjecucionId,
                        principalTable: "Ejecuciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SeleccionMetricas",
                columns: table => new
                {
                    EjecucionId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetricaId = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeleccionMetricas", x => new { x.EjecucionId, x.MetricaId });
                    table.ForeignKey(
                        name: "FK_SeleccionMetricas_Ejecuciones_EjecucionId",
                        column: x => x.EjecucionId,
                        principalTable: "Ejecuciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SeleccionSubcaracteristicas",
                columns: table => new
                {
                    EjecucionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeleccionSubcaracteristicas", x => new { x.EjecucionId, x.Codigo });
                    table.ForeignKey(
                        name: "FK_SeleccionSubcaracteristicas_Ejecuciones_EjecucionId",
                        column: x => x.EjecucionId,
                        principalTable: "Ejecuciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ejecuciones_ActualizadaEn",
                table: "Ejecuciones",
                column: "ActualizadaEn");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgresoMetricas");

            migrationBuilder.DropTable(
                name: "SeleccionMetricas");

            migrationBuilder.DropTable(
                name: "SeleccionSubcaracteristicas");

            migrationBuilder.DropTable(
                name: "Ejecuciones");
        }
    }
}
