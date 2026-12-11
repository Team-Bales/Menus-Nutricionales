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

            // Primero reservan su nombre normalizado las primeras apariciones; después, cada repetición toma el primer
            // sufijo " (n)" que no ocupe ya ningún nombre (incluidos los que ya existían como «Nombre (2)»).
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    r record;
                    candidato text;
                    n integer;
                BEGIN
                    UPDATE items_alimentarios i
                    SET nombre = p.normalizado
                    FROM (
                        SELECT id,
                               btrim(regexp_replace(nombre, '\s+', ' ', 'g')) AS normalizado,
                               row_number() OVER (
                                   PARTITION BY lower(btrim(regexp_replace(nombre, '\s+', ' ', 'g')))
                                   ORDER BY id
                               ) AS orden
                        FROM items_alimentarios
                    ) p
                    WHERE i.id = p.id AND p.orden = 1;

                    FOR r IN
                        SELECT q.id, btrim(regexp_replace(q.nombre, '\s+', ' ', 'g')) AS normalizado
                        FROM (
                            SELECT id, nombre,
                                   row_number() OVER (
                                       PARTITION BY lower(btrim(regexp_replace(nombre, '\s+', ' ', 'g')))
                                       ORDER BY id
                                   ) AS orden
                            FROM items_alimentarios
                        ) q
                        WHERE q.orden > 1
                        ORDER BY q.id
                    LOOP
                        n := 2;
                        candidato := left(r.normalizado, 120) || ' (' || n || ')';
                        WHILE EXISTS (
                            SELECT 1 FROM items_alimentarios
                            WHERE lower(btrim(regexp_replace(nombre, '\s+', ' ', 'g'))) = lower(candidato)
                        ) LOOP
                            n := n + 1;
                            candidato := left(r.normalizado, 120) || ' (' || n || ')';
                        END LOOP;

                        UPDATE items_alimentarios SET nombre = candidato WHERE id = r.id;
                    END LOOP;
                END $$;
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
