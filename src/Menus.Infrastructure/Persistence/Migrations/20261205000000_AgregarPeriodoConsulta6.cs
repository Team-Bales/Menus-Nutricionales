using Menus.Infrastructure.Persistence.Consultas;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Menus.Infrastructure.Persistence.Migrations;

/// <summary>Extiende las partes B y C de la consulta 6 con el filtro de período (#471).</summary>
public partial class AgregarPeriodoConsulta6 : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.AplicarConsulta("Consulta_6_nivel_calorico_y_resultado.sql");

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // La migración anterior conserva las firmas antiguas; revertir requiere volver a aplicar su script completo.
    }
}
