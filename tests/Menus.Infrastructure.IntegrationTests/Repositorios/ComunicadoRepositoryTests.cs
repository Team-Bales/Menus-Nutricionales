using Menus.Domain;
using Menus.Domain.Entidades;
using Menus.Infrastructure.IntegrationTests.Fixtures;
using Menus.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Menus.Infrastructure.IntegrationTests.Repositorios;

/// <summary>Pruebas contra PostgreSQL real de los comunicados de la prensa interna (#513).</summary>
[Collection("PostgreSQL")]
public sealed class ComunicadoRepositoryTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;
    private readonly Guid _admin = Guid.NewGuid();

    public ComunicadoRepositoryTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ReiniciarAsync();
        await using var ctx = _fixture.CrearContexto();
        await new UsuarioRepository(ctx).AddAsync(
            Usuario.Crear(_admin, "admin@centro.test", "hash", RolesUsuario.Admin, null));
        await new UnitOfWork(ctx).CommitAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Comunicado> GuardarAsync(
        string titulo, DestinatarioDeComunicado destinatario, bool retirado = false, int haceDias = 0)
    {
        var comunicado = new Comunicado(
            Guid.NewGuid(), titulo, "Texto", destinatario, _admin, DateTime.UtcNow.AddDays(-haceDias));
        if (retirado)
        {
            comunicado.Retirar(DateTime.UtcNow.AddDays(-haceDias));
        }

        await using var ctx = _fixture.CrearContexto();
        await new ComunicadoRepository(ctx).AddAsync(comunicado);
        await new UnitOfWork(ctx).CommitAsync();
        return comunicado;
    }

    [Fact]
    public async Task ListarVigentesAsync_filtra_por_destinatario_y_deja_fuera_los_retirados()
    {
        await GuardarAsync("Todos", DestinatarioDeComunicado.Todos);
        await GuardarAsync("Personal", DestinatarioDeComunicado.Personal);
        await GuardarAsync("Pacientes", DestinatarioDeComunicado.Pacientes);
        await GuardarAsync("Retirado", DestinatarioDeComunicado.Todos, retirado: true);

        await using var ctx = _fixture.CrearContexto();
        var lista = await new ComunicadoRepository(ctx)
            .ListarVigentesAsync([DestinatarioDeComunicado.Todos, DestinatarioDeComunicado.Pacientes]);

        Assert.Equal(["Pacientes", "Todos"], lista.Select(c => c.Titulo).Order());
    }

    [Fact]
    public async Task ListarVigentesAsync_con_cantidad_devuelve_los_N_mas_recientes_sin_retirados_ni_otros_destinatarios()
    {
        await GuardarAsync("Viejo", DestinatarioDeComunicado.Todos, haceDias: 10);
        await GuardarAsync("Medio", DestinatarioDeComunicado.Todos, haceDias: 7);
        await GuardarAsync("Retirado", DestinatarioDeComunicado.Todos, retirado: true, haceDias: 1);
        await GuardarAsync("Solo pacientes", DestinatarioDeComunicado.Pacientes, haceDias: 5);
        await GuardarAsync("Reciente", DestinatarioDeComunicado.Todos, haceDias: 2);

        await using var ctx = _fixture.CrearContexto();
        var lista = await new ComunicadoRepository(ctx)
            .ListarVigentesAsync([DestinatarioDeComunicado.Todos], cantidad: 2);

        // 3 vigentes de Todos, pide 2: sobra el más antiguo (Viejo) y el orden es descendente por fecha_publicacion.
        // Sin el .Take(2) del repositorio devolvería los 3 vigentes, así que esta prueba fallaría sin él.
        Assert.Equal(["Reciente", "Medio"], lista.Select(c => c.Titulo));
        Assert.DoesNotContain("Viejo", lista.Select(c => c.Titulo));
    }

    [Fact]
    public async Task Un_comunicado_se_recupera_con_todos_sus_datos()
    {
        var guardado = await GuardarAsync("Aviso", DestinatarioDeComunicado.Personal, retirado: true);

        await using var ctx = _fixture.CrearContexto();
        var leido = await new ComunicadoRepository(ctx).GetByIdAsync(guardado.Id);

        Assert.NotNull(leido);
        Assert.Equal("Aviso", leido.Titulo);
        Assert.Equal("Texto", leido.Texto);
        Assert.Equal(DestinatarioDeComunicado.Personal, leido.Destinatario);
        Assert.Equal(_admin, leido.PublicadoPor);
        Assert.Equal(DateTimeKind.Utc, leido.FechaPublicacion.Kind);
        Assert.Equal(guardado.FechaPublicacion, leido.FechaPublicacion, TimeSpan.FromMilliseconds(1));
        Assert.NotNull(leido.FechaRetiro);
    }

    [Theory]
    [InlineData("'  '", "'Texto'", "'Todos'", "ck_comunicados_titulo_no_vacio")]
    [InlineData("'T'", "''", "'Todos'", "ck_comunicados_texto_no_vacio")]
    [InlineData("'T'", "'Texto'", "'Nadie'", "ck_comunicados_destinatario_valido")]
    public async Task La_base_rechaza_los_datos_invalidos(string titulo, string texto, string destinatario, string restriccion)
    {
        await using var conexion = await _fixture.AbrirAsync();
        await using var comando = conexion.CreateCommand();
        comando.CommandText =
            "INSERT INTO comunicados (id, titulo, texto, destinatario, publicado_por, fecha_publicacion) " +
            $"VALUES (gen_random_uuid(), {titulo}, {texto}, {destinatario}, '{_admin}', now())";

        var error = await Assert.ThrowsAsync<PostgresException>(() => comando.ExecuteNonQueryAsync());

        Assert.Equal(restriccion, error.ConstraintName);
    }

    [Fact]
    public async Task La_base_exige_que_quien_publica_exista()
    {
        var huerfano = new Comunicado(
            Guid.NewGuid(), "T", "X", DestinatarioDeComunicado.Todos, Guid.NewGuid(), DateTime.UtcNow);

        await using var ctx = _fixture.CrearContexto();
        await new ComunicadoRepository(ctx).AddAsync(huerfano);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => new UnitOfWork(ctx).CommitAsync());
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal("FK_comunicados_usuarios_publicado_por", postgres.ConstraintName);
    }
}
