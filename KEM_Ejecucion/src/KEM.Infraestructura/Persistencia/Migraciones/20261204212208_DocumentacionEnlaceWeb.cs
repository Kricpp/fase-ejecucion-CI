using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace KEM.Infraestructura.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class DocumentacionEnlaceWeb : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EnlaceDocumentacionNombre",
                table: "EvaluacionesRevisionFunciones",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EnlaceDocumentacionUrl",
                table: "EvaluacionesRevisionFunciones",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModalidadDocumentacion",
                table: "EvaluacionesRevisionFunciones",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EnlaceDocumentacionNombre",
                table: "EvaluacionesRevisionFunciones");

            migrationBuilder.DropColumn(
                name: "EnlaceDocumentacionUrl",
                table: "EvaluacionesRevisionFunciones");

            migrationBuilder.DropColumn(
                name: "ModalidadDocumentacion",
                table: "EvaluacionesRevisionFunciones");
        }
    }
}
