using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Menus.Infrastructure.IntegrationTests.Datos;
using Menus.Infrastructure.IntegrationTests.Fixtures;
using Menus.Infrastructure.Persistence;
using Menus.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace Menus.Infrastructure.IntegrationTests.Migraciones;

/// <summary>
/// La migración de RS-20 (#497) se aplica sobre una base que ya tiene revalorizaciones pendientes repetidas, que es
/// lo que permitía el fallo: conserva la más antigua de cada valoración y después crea el índice (revisión del #502).
/// </summary>
[Collection("PostgreSQL")]
public sealed class RevalorizacionPendienteUnicaMigracionTests : IAsyncLifetime
{
    private const string MigracionAnterior = "20261202022007_AgregarConsentimientoIAAPaciente";

    private readonly PostgresFixture _fixture;
    private string _cadena = string.Empty;
    private MenusDbContext _ctx = null!;
    private NpgsqlConnection _conexion = null!;
    private Sembrador _s = null!;

    public RevalorizacionPendienteUnicaMigracionTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        _cadena = await _fixture.CrearBaseVaciaAsync();
        _ctx = new MenusDbContext(new DbContextOptionsBuilder<MenusDbContext>().UseNpgsql(_cadena).Options);
        await _ctx.GetService<IMigrator>().MigrateAsync(MigracionAnterior);
        _conexion = new NpgsqlConnection(_cadena);
        await _conexion.OpenAsync();
        _s = new Sembrador(_conexion);
    }

    public async Task DisposeAsync()
    {
        await _conexion.DisposeAsync();
        await _ctx.DisposeAsync();
        await using var admin = new NpgsqlConnection(_fixture.CadenaDeConexion.Replace("Database=menus", "Database=postgres"));
        await admin.OpenAsync();
        await using var orden = admin.CreateCommand();
        orden.CommandText = $@"DROP DATABASE IF EXISTS ""{new NpgsqlConnectionStringBuilder(_cadena).Database}"" WITH (FORCE)";
        await orden.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Con_pendientes_repetidas_conserva_la_mas_antigua_de_cada_valoracion_y_crea_el_indice()
    {
        var (revisor, otro, valoraciones) = await ValoracionesAsync(3);
        var ahora = DateTime.UtcNow;

        var masAntigua = await _s.RevalorizarAsync(valoraciones[0], otro, fechaSolicitud: ahora.AddHours(-3));
        var repetida1 = await _s.RevalorizarAsync(valoraciones[0], revisor, fechaSolicitud: ahora.AddHours(-1));
        var repetida2 = await _s.RevalorizarAsync(valoraciones[0], revisor, fechaSolicitud: ahora.AddHours(-2));
        var atendida = await _s.RevalorizarAsync(valoraciones[0], revisor, valoraciones[2], ahora.AddHours(-5));
        var unica = await _s.RevalorizarAsync(valoraciones[1], revisor, fechaSolicitud: ahora.AddHours(-1));

        await _ctx.Database.MigrateAsync();

        var quedan = await IdsAsync("SELECT id FROM revalorizaciones");
        Assert.Equal(new HashSet<Guid> { masAntigua, atendida, unica }, quedan);
        Assert.DoesNotContain(repetida1, quedan);
        Assert.DoesNotContain(repetida2, quedan);
        Assert.True(await ExisteElIndiceAsync());
    }

    [Fact]
    public async Task Con_la_misma_fecha_conserva_una_sola_pendiente()
    {
        var (revisor, otro, valoraciones) = await ValoracionesAsync(1);
        var fecha = DateTime.UtcNow.AddHours(-1);
        await _s.RevalorizarAsync(valoraciones[0], revisor, fechaSolicitud: fecha);
        await _s.RevalorizarAsync(valoraciones[0], otro, fechaSolicitud: fecha);

        await _ctx.Database.MigrateAsync();

        Assert.Single(await IdsAsync("SELECT id FROM revalorizaciones"));
        Assert.True(await ExisteElIndiceAsync());
    }

    [Fact]
    public async Task Sin_pendientes_repetidas_no_borra_nada_aunque_haya_atendidas_mas_recientes()
    {
        var (revisor, _, valoraciones) = await ValoracionesAsync(3);
        var ahora = DateTime.UtcNow;
        var pendiente = await _s.RevalorizarAsync(valoraciones[0], revisor, fechaSolicitud: ahora.AddHours(-2));
        var atendidaPosterior = await _s.RevalorizarAsync(valoraciones[0], revisor, valoraciones[2], ahora.AddHours(-1));
        var otraPendiente = await _s.RevalorizarAsync(valoraciones[1], revisor, fechaSolicitud: ahora.AddHours(-3));

        await _ctx.Database.MigrateAsync();

        Assert.Equal(
            new HashSet<Guid> { pendiente, atendidaPosterior, otraPendiente },
            await IdsAsync("SELECT id FROM revalorizaciones"));
    }

    [Fact]
    public async Task La_migracion_baja_y_vuelve_a_subir()
    {
        await _ctx.Database.MigrateAsync();
        Assert.True(await ExisteElIndiceAsync());

        await _ctx.GetService<IMigrator>().MigrateAsync(MigracionAnterior);
        Assert.False(await ExisteElIndiceAsync());

        await _ctx.Database.MigrateAsync();
        Assert.True(await ExisteElIndiceAsync());
    }

    /// <summary>
    /// Un paciente con un menú aprobado y asignado, y <paramref name="cantidad"/> valoraciones suyas. Devuelve dos
    /// nutricionistas autorizados en la dieta (el revisor es jefe) para las solicitudes.
    /// </summary>
    private async Task<(Guid Revisor, Guid Otro, List<Guid> Valoraciones)> ValoracionesAsync(int cantidad)
    {
        var dieta = await _s.DietaAsync();
        var creador = await _s.NutricionistaAsync();
        var revisor = await _s.NutricionistaAsync(esJefe: true);
        await _s.AutorizarParaDietaAsync(creador, dieta);
        await _s.AutorizarParaDietaAsync(revisor, dieta);
        var paciente = await _s.PacienteAsync();
        await _s.InscribirAsync(paciente, dieta);
        var menu = await _s.MenuAsync(dieta, creador);
        await _s.ValidarAsync(menu, revisor, aprobado: true);
        await _s.AsignarAsync(menu, paciente);

        var valoraciones = new List<Guid>();
        for (var i = 0; i < cantidad; i++)
        {
            valoraciones.Add(await _s.ValorarAsync(menu, paciente, revisor));
        }

        return (revisor, creador, valoraciones);
    }

    private async Task<HashSet<Guid>> IdsAsync(string sql)
    {
        await using var orden = _conexion.CreateCommand();
        orden.CommandText = sql;
        await using var lector = await orden.ExecuteReaderAsync();
        var ids = new HashSet<Guid>();
        while (await lector.ReadAsync())
        {
            ids.Add(lector.GetGuid(0));
        }

        return ids;
    }

    private async Task<bool> ExisteElIndiceAsync()
    {
        await using var orden = _conexion.CreateCommand();
        orden.CommandText = "SELECT 1 FROM pg_indexes WHERE indexname = @nombre";
        orden.Parameters.AddWithValue("nombre", RevalorizacionRepository.IndicePendienteUnica);
        return await orden.ExecuteScalarAsync() is not null;
    }
}
