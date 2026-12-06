using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Menus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregarRevalorizacionPendienteUnica : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ux_revalorizaciones_rs_20_pendiente_por_valoracion",
                table: "revalorizaciones",
                column: "valoracion_revisada_id",
                unique: true,
                filter: "valoracion_generada_id IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_revalorizaciones_rs_20_pendiente_por_valoracion",
                table: "revalorizaciones");
        }
    }
}
