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
            // Antes de RS-20 se podían pedir varias revalorizaciones pendientes de la misma valoración (#497), y con
            // ellas el índice no se puede crear. Se conserva la más antigua de cada valoración (a igual fecha, la de
            // menor id) y se borran las demás pendientes; las atendidas no se tocan. Down no las recupera.
            migrationBuilder.Sql("""
                DELETE FROM revalorizaciones r
                USING revalorizaciones anterior
                WHERE r.valoracion_generada_id IS NULL
                  AND anterior.valoracion_generada_id IS NULL
                  AND anterior.valoracion_revisada_id = r.valoracion_revisada_id
                  AND (anterior.fecha_solicitud, anterior.id) < (r.fecha_solicitud, r.id);
                """);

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
