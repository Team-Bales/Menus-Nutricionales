using Menus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Menus.Infrastructure.Tests.Persistence;

/// <summary>La fábrica de diseño de EF Core no lleva credenciales escritas en el código (#295).</summary>
public sealed class MenusDbContextFactoryTests
{
    [Fact]
    public void Usa_la_cadena_de_la_variable_de_entorno()
    {
        var cadena = MenusDbContextFactory.CadenaDeConexion(
            nombre => nombre == "ConnectionStrings__Postgres" ? "Host=otro;Database=menus" : null);

        Assert.Equal("Host=otro;Database=menus", cadena);
    }

    [Fact]
    public void El_contexto_de_diseno_se_crea_con_esa_cadena()
    {
        using var contexto = new MenusDbContextFactory().CreateDbContext([]);

        Assert.Equal(
            MenusDbContextFactory.CadenaDeConexion(Environment.GetEnvironmentVariable),
            contexto.Database.GetConnectionString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Sin_variable_de_entorno_la_cadena_por_defecto_no_lleva_contrasena(string? valor)
    {
        var cadena = MenusDbContextFactory.CadenaDeConexion(_ => valor);

        Assert.Contains("Host=localhost", cadena);
        Assert.DoesNotContain("Password", cadena, StringComparison.OrdinalIgnoreCase);
    }
}
