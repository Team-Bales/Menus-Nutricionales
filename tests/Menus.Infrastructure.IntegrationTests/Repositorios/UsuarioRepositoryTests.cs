using Menus.Domain;
using Menus.Domain.Entidades;
using Menus.Infrastructure.IntegrationTests.Fixtures;
using Menus.Infrastructure.Persistence.Repositories;
using Xunit;

namespace Menus.Infrastructure.IntegrationTests.Repositorios;

/// <summary>Pruebas contra PostgreSQL real de la resolución de usuarios en lote (#513, autores de los comunicados).</summary>
[Collection("PostgreSQL")]
public sealed class UsuarioRepositoryTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;
    private readonly Guid _admin = Guid.NewGuid();
    private readonly Guid _otro = Guid.NewGuid();

    public UsuarioRepositoryTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ReiniciarAsync();
        await using var ctx = _fixture.CrearContexto();
        var usuarios = new UsuarioRepository(ctx);
        await usuarios.AddAsync(Usuario.Crear(_admin, "admin@centro.test", "hash", RolesUsuario.Admin, null));
        await usuarios.AddAsync(Usuario.Crear(_otro, "otro@centro.test", "hash", RolesUsuario.Admin, null));
        await new UnitOfWork(ctx).CommitAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetByIdsAsync_trae_los_usuarios_existentes_sin_rastrear_e_ignora_los_desconocidos()
    {
        await using var ctx = _fixture.CrearContexto();

        var usuarios = await new UsuarioRepository(ctx).GetByIdsAsync([_admin, Guid.NewGuid()]);

        Assert.Equal([_admin], usuarios.Select(u => u.Id));
        Assert.Empty(ctx.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetByIdsAsync_sin_ids_devuelve_lista_vacia()
    {
        await using var ctx = _fixture.CrearContexto();

        var usuarios = await new UsuarioRepository(ctx).GetByIdsAsync([]);

        Assert.Empty(usuarios);
    }
}
