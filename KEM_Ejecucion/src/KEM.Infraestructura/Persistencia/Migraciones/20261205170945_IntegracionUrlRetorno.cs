using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KEM.Infraestructura.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class IntegracionUrlRetorno : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UrlRetorno",
                table: "VinculosIntegracion",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_VinculosIntegracion_ActualizadoEn",
                table: "VinculosIntegracion",
                column: "ActualizadoEn");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VinculosIntegracion_ActualizadoEn",
                table: "VinculosIntegracion");

            migrationBuilder.DropColumn(
                name: "UrlRetorno",
                table: "VinculosIntegracion");
        }
    }
}
