using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Menus.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NormalizarNombresDeItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // #544: los nombres existentes pueden traer espacios en los extremos o repetidos dentro. Se normalizan
            // todos y, si dos quedan iguales, al segundo y siguientes se les agrega un sufijo numérico; el índice
            // único de RC-01 ya no admite el par. Down no recupera los nombres originales.
            // El índice se quita antes de actualizar y se vuelve a crear después: al no ser diferible, Postgres
            // comprobaría cada fila en el momento y chocaría con el nombre antiguo de la otra fila del par.
            migrationBuilder.Sql("DROP INDEX ux_items_alimentarios_r5_16_nombre;");

            migrationBuilder.Sql("""
                WITH normalizados AS (
                    SELECT id,
                           btrim(regexp_replace(nombre, '\s+', ' ', 'g')) AS normalizado,
                           row_number() OVER (
                               PARTITION BY lower(btrim(regexp_replace(nombre, '\s+', ' ', 'g')))
                               ORDER BY id
                           ) AS orden
                    FROM items_alimentarios
                )
                UPDATE items_alimentarios i
                SET nombre = CASE
                    WHEN n.orden = 1 THEN n.normalizado
                    ELSE left(n.normalizado, 120) || ' (' || n.orden || ')'
                END
                FROM normalizados n
                WHERE i.id = n.id
                  AND i.nombre IS DISTINCT FROM CASE
                      WHEN n.orden = 1 THEN n.normalizado
                      ELSE left(n.normalizado, 120) || ' (' || n.orden || ')'
                  END;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_items_alimentarios_r5_11_nombre",
                table: "items_alimentarios");

            migrationBuilder.AddCheckConstraint(
                name: "ck_items_alimentarios_r5_11_nombre",
                table: "items_alimentarios",
                sql: "btrim(nombre) <> '' AND nombre = regexp_replace(btrim(nombre), '\\s+', ' ', 'g')");

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ux_items_alimentarios_r5_16_nombre ON items_alimentarios (lower(btrim(nombre)));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_items_alimentarios_r5_11_nombre",
                table: "items_alimentarios");

            migrationBuilder.AddCheckConstraint(
                name: "ck_items_alimentarios_r5_11_nombre",
                table: "items_alimentarios",
                sql: "btrim(nombre) <> ''");
        }
    }
}
