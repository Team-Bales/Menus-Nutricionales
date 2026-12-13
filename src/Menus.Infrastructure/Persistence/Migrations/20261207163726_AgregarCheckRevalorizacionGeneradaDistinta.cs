using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Menus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCheckRevalorizacionGeneradaDistinta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_revalorizaciones_generada_distinta_de_revisada",
                table: "revalorizaciones",
                sql: "valoracion_generada_id IS NULL OR valoracion_generada_id <> valoracion_revisada_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_revalorizaciones_generada_distinta_de_revisada",
                table: "revalorizaciones");
        }
    }
}
