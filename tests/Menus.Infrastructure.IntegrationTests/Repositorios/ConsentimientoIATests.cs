using System;
using System.Threading.Tasks;
using Menus.Domain;
using Menus.Domain.Entidades;
using Menus.Infrastructure.IntegrationTests.Datos;
using Menus.Infrastructure.IntegrationTests.Fixtures;
using Menus.Infrastructure.Persistence;
using Menus.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace Menus.Infrastructure.IntegrationTests.Repositorios;

/// <summary>
/// El consentimiento del paciente para la IA (#334) contra PostgreSQL real: se guarda y se lee, la base rechaza las
/// filas incoherentes (<c>ck_pacientes_consentimiento_ia_coherente</c>) y un registrador inexistente, y la migración
/// sube y baja.
/// </summary>
/// <remarks>
/// Requieren contenedor PostgreSQL (Testcontainers): no se ejecutan en este equipo sin Docker; la CI las corre.
/// </remarks>
[Collection("PostgreSQL")]
public sealed class ConsentimientoIATests : IAsyncLifetime
{
    private const string MigracionAnterior = "20261107175021_AddUsuariosTable";

    private readonly PostgresFixture _fixture;
    private NpgsqlConnection _conexion = null!;
    private Sembrador _s = null!;

    public ConsentimientoIATests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ReiniciarAsync();
        _conexion = await _fixture.AbrirAsync();
        _s = new Sembrador(_conexion);
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private async Task<Guid> UsuarioAsync()
    {
        var usuario = Usuario.Crear(Guid.NewGuid(), $"{Guid.NewGuid():N}@centro.test", "hash-de-prueba", RolesUsuario.Admin, null);
        await using var ctx = _fixture.CrearContexto();
        ctx.Add(usuario);
        await ctx.SaveChangesAsync();
        return usuario.Id;
    }

    private async Task<Paciente> LeerAsync(Guid id)
    {
        await using var ctx = _fixture.CrearContexto();
        return (await new PacienteRepository(ctx).GetByIdAsync(id))!;
    }

    [Fact]
    public async Task Registrar_y_revocar_se_guardan_y_se_leen()
    {
        var usuario = await UsuarioAsync();
        var id = await _s.PacienteAsync(await _s.SalaAsync());
        var sinRegistrar = await LeerAsync(id);
        Assert.False(sinRegistrar.ConsentimientoIA);
        Assert.Null(sinRegistrar.FechaConsentimientoIA);
        Assert.Null(sinRegistrar.RegistradoPorUsuarioId);

        var fecha = new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Utc);
        await using (var ctx = _fixture.CrearContexto())
        {
            (await new PacienteRepository(ctx).GetByIdAsync(id))!.RegistrarConsentimientoIA(fecha, usuario);
            await new UnitOfWork(ctx).CommitAsync();
        }

        var registrado = await LeerAsync(id);
        Assert.True(registrado.ConsentimientoIA);
        Assert.Equal(fecha, registrado.FechaConsentimientoIA);
        Assert.Equal(usuario, registrado.RegistradoPorUsuarioId);

        await using (var ctx = _fixture.CrearContexto())
        {
            (await new PacienteRepository(ctx).GetByIdAsync(id))!.RevocarConsentimientoIA(fecha.AddDays(1), usuario);
            await new UnitOfWork(ctx).CommitAsync();
        }

        var revocado = await LeerAsync(id);
        Assert.False(revocado.ConsentimientoIA);
        Assert.Equal(fecha.AddDays(1), revocado.FechaConsentimientoIA);
        Assert.Equal(usuario, revocado.RegistradoPorUsuarioId);
    }

    [Theory]
    [InlineData("consentimiento_ia = true")]
    [InlineData("fecha_consentimiento_ia = now()")]
    [InlineData("registrado_por_usuario_id = @usuario")]
    [InlineData("consentimiento_ia = true, fecha_consentimiento_ia = now()")]
    public async Task La_base_rechaza_un_consentimiento_incompleto(string cambio)
    {
        var usuario = await UsuarioAsync();
        var id = await _s.PacienteAsync(await _s.SalaAsync());
        await using var orden = _conexion.CreateCommand();
        orden.CommandText = $"UPDATE pacientes SET {cambio} WHERE id = @id";
        orden.Parameters.AddWithValue("id", id);
        orden.Parameters.AddWithValue("usuario", usuario);

        var error = await Assert.ThrowsAsync<PostgresException>(() => orden.ExecuteNonQueryAsync());

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
        Assert.Equal("ck_pacientes_consentimiento_ia_coherente", error.ConstraintName);
    }

    [Fact]
    public async Task La_base_rechaza_un_registrador_que_no_existe()
    {
        var id = await _s.PacienteAsync(await _s.SalaAsync());
        await using var orden = _conexion.CreateCommand();
        orden.CommandText = "UPDATE pacientes SET fecha_consentimiento_ia = now(), registrado_por_usuario_id = @usuario WHERE id = @id";
        orden.Parameters.AddWithValue("id", id);
        orden.Parameters.AddWithValue("usuario", Guid.NewGuid());

        var error = await Assert.ThrowsAsync<PostgresException>(() => orden.ExecuteNonQueryAsync());

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
    }

    [Fact]
    public async Task La_migracion_baja_y_vuelve_a_subir()
    {
        var cadena = await _fixture.CrearBaseVaciaAsync();
        await using var ctx = new MenusDbContext(new DbContextOptionsBuilder<MenusDbContext>().UseNpgsql(cadena).Options);
        var migrador = ctx.GetService<IMigrator>();

        await ctx.Database.MigrateAsync();
        Assert.Equal(3, await ColumnasDelConsentimientoAsync(cadena));

        await migrador.MigrateAsync(MigracionAnterior);
        Assert.Equal(0, await ColumnasDelConsentimientoAsync(cadena));

        await ctx.Database.MigrateAsync();
        Assert.Equal(3, await ColumnasDelConsentimientoAsync(cadena));
    }

    private static async Task<int> ColumnasDelConsentimientoAsync(string cadena)
    {
        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync();
        await using var orden = conexion.CreateCommand();
        orden.CommandText = """
            SELECT count(*) FROM information_schema.columns
            WHERE table_name = 'pacientes'
              AND column_name IN ('consentimiento_ia', 'fecha_consentimiento_ia', 'registrado_por_usuario_id')
            """;
        return Convert.ToInt32(await orden.ExecuteScalarAsync());
    }
}
