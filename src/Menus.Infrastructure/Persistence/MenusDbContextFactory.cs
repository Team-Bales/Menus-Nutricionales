using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Menus.Infrastructure.Persistence;

/// <summary>
/// Crea el contexto para las herramientas de diseño de EF Core (<c>dotnet ef migrations</c>), que no arrancan la
/// API. Solo la usan esas herramientas: en ejecución, el contexto se registra en <c>DependencyInjection</c> con
/// la cadena <c>ConnectionStrings:Postgres</c>. Aquí se toma de la variable de entorno
/// <c>ConnectionStrings__Postgres</c>; sin ella se usa una cadena local sin contraseña, suficiente para generar una
/// migración, que no necesita la base levantada.
/// </summary>
internal sealed class MenusDbContextFactory : IDesignTimeDbContextFactory<MenusDbContext>
{
    /// <inheritdoc />
    public MenusDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MenusDbContext>()
            .UseNpgsql(CadenaDeConexion(Environment.GetEnvironmentVariable))
            .Options;

        return new MenusDbContext(options);
    }

    /// <summary>Cadena de conexión de diseño; ninguna credencial se escribe en el código (#295).</summary>
    /// <param name="leerVariable">Lector de variables de entorno.</param>
    internal static string CadenaDeConexion(Func<string, string?> leerVariable)
    {
        var configurada = leerVariable("ConnectionStrings__Postgres");
        return string.IsNullOrWhiteSpace(configurada)
            ? "Host=localhost;Database=menus_dev;Username=postgres"
            : configurada;
    }
}
