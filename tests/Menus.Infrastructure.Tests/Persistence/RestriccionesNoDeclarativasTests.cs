using Menus.Infrastructure.Persistence.Sql;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Menus.Infrastructure.Tests.Persistence;

/// <summary>Guarda de los scripts SQL que aplican las migraciones posteriores a la inicial.</summary>
public sealed class RestriccionesNoDeclarativasTests
{
    [Fact]
    public void Aplicar_un_script_que_no_es_de_una_migracion_posterior_falla_sin_anadir_operaciones()
    {
        var migracion = new MigrationBuilder("Npgsql.EntityFrameworkCore.PostgreSQL");

        var error = Assert.Throws<InvalidOperationException>(() => migracion.AplicarScript("no-registrado.sql"));

        Assert.Contains("no-registrado.sql", error.Message);
        Assert.Empty(migracion.Operations);
    }
}
