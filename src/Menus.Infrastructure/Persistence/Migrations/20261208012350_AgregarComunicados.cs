using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Menus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregarComunicados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "comunicados",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    destinatario = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    publicado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_publicacion = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    fecha_retiro = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_comunicados", x => x.id);
                    table.CheckConstraint("ck_comunicados_destinatario_valido", "destinatario IN ('Todos', 'Personal', 'Pacientes')");
                    table.CheckConstraint("ck_comunicados_texto_no_vacio", "btrim(texto) <> ''");
                    table.CheckConstraint("ck_comunicados_titulo_no_vacio", "btrim(titulo) <> ''");
                    table.ForeignKey(
                        name: "FK_comunicados_usuarios_publicado_por",
                        column: x => x.publicado_por,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_comunicados_publicado_por",
                table: "comunicados",
                column: "publicado_por");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "comunicados");
        }
    }
}
