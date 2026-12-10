using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Menus.Infrastructure.Persistence;

namespace Menus.Api.Tests.Health;

/// <summary>
/// Define la colección que comparte un contenedor PostgreSQL efímero entre las pruebas de <see cref="HealthEndpointTests"/>.
/// </summary>
[CollectionDefinition("Postgres de salud")]
public sealed class PostgresSaludCollection : ICollectionFixture<PostgresSaludFixture> { }

/// <summary>
/// Contenedor PostgreSQL 16 efímero con las migraciones EF aplicadas en una base sana y una segunda base
/// vacía (sin migraciones) para verificar de verdad <see cref="EfMigrationsHealthCheck"/> con migración pendiente.
/// </summary>
public sealed class PostgresSaludFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder("postgres:16").Build();

    /// <summary>Cadena a la base <c>menus_salud</c>, con migraciones aplicadas.</summary>
    public string CadenaSana { get; private set; } = string.Empty;

    /// <summary>Cadena a la base <c>menus_sin_migrar</c>, sin migraciones aplicadas.</summary>
    public string CadenaSinMigrar { get; private set; } = string.Empty;

    /// <inheritdoc/>
    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();

        var admin = _contenedor.GetConnectionString();
        await using var adminConn = new NpgsqlConnection(admin);
        await adminConn.OpenAsync();

        await CrearBase(adminConn, "menus_salud");
        CadenaSana = new NpgsqlConnectionStringBuilder(admin) { Database = "menus_salud" }.ToString();
        await using var sana = new MenusDbContext(
            new DbContextOptionsBuilder<MenusDbContext>().UseNpgsql(CadenaSana).Options);
        await sana.Database.MigrateAsync();

        await CrearBase(adminConn, "menus_sin_migrar");
        CadenaSinMigrar = new NpgsqlConnectionStringBuilder(admin) { Database = "menus_sin_migrar" }.ToString();
    }

    private static async Task CrearBase(NpgsqlConnection conn, string nombre)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT 1 FROM pg_database WHERE datname = '{nombre}'";
        if (await cmd.ExecuteScalarAsync() == null)
        {
            cmd.CommandText = $"CREATE DATABASE \"{nombre}\"";
            await cmd.ExecuteNonQueryAsync();
        }
    }

    /// <inheritdoc/>
    public async Task DisposeAsync() => await _contenedor.DisposeAsync();
}
