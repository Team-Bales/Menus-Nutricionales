using Menus.Api.Health;
using Menus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Xunit;

namespace Menus.Api.Tests.Health;

/// <summary>Pruebas unitarias de <see cref="PostgresHealthCheck"/> sin contenedor: los caminos de fallo.</summary>
public sealed class PostgresHealthCheckTests
{
    // Puerto cerrado en el propio equipo: la conexión falla sin salir de la máquina.
    private const string CadenaInalcanzable =
        "Host=127.0.0.1;Port=1;Database=menus;Username=menus;Password=no-usar;Timeout=1";

    [Fact]
    public async Task Sin_conexion_a_PostgreSQL_el_resultado_es_Unhealthy()
    {
        await using var contexto = new MenusDbContext(
            new DbContextOptionsBuilder<MenusDbContext>().UseNpgsql(CadenaInalcanzable).Options);
        var comprobacion = new PostgresHealthCheck(contexto);

        var resultado = await comprobacion.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Unhealthy, resultado.Status);
    }

    [Fact]
    public async Task Si_el_contexto_ya_no_esta_disponible_el_resultado_es_Unhealthy_sin_lanzar()
    {
        var contexto = new MenusDbContext(
            new DbContextOptionsBuilder<MenusDbContext>().UseNpgsql(CadenaInalcanzable).Options);
        contexto.Dispose();
        var comprobacion = new PostgresHealthCheck(contexto);

        var resultado = await comprobacion.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Unhealthy, resultado.Status);
    }
}
