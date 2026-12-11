using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Menus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregarConsentimientoIAAPaciente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "consentimiento_ia",
                table: "pacientes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "fecha_consentimiento_ia",
                table: "pacientes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "registrado_por_usuario_id",
                table: "pacientes",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_pacientes_registrado_por_usuario_id",
                table: "pacientes",
                column: "registrado_por_usuario_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pacientes_consentimiento_ia_coherente",
                table: "pacientes",
                sql: "(fecha_consentimiento_ia IS NULL AND registrado_por_usuario_id IS NULL AND consentimiento_ia = false) OR (fecha_consentimiento_ia IS NOT NULL AND registrado_por_usuario_id IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_pacientes_usuarios_registrado_por_usuario_id",
                table: "pacientes",
                column: "registrado_por_usuario_id",
                principalTable: "usuarios",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_pacientes_usuarios_registrado_por_usuario_id",
                table: "pacientes");

            migrationBuilder.DropIndex(
                name: "IX_pacientes_registrado_por_usuario_id",
                table: "pacientes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pacientes_consentimiento_ia_coherente",
                table: "pacientes");

            migrationBuilder.DropColumn(
                name: "consentimiento_ia",
                table: "pacientes");

            migrationBuilder.DropColumn(
                name: "fecha_consentimiento_ia",
                table: "pacientes");

            migrationBuilder.DropColumn(
                name: "registrado_por_usuario_id",
                table: "pacientes");
        }
    }
}
