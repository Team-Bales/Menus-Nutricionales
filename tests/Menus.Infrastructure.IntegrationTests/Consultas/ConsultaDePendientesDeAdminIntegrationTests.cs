using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Menus.Infrastructure.IntegrationTests.Datos;
using Menus.Infrastructure.IntegrationTests.Fixtures;
using Menus.Infrastructure.Persistence;
using Menus.Infrastructure.Persistence.Consultas;
using Npgsql;
using Xunit;

namespace Menus.Infrastructure.IntegrationTests.Consultas;

/// <summary>
/// <see cref="ConsultaDePendientesDeAdmin"/> contra PostgreSQL real (#510): que EF Core traduzca los filtros «sin
/// dieta», «sin dietas autorizadas» y «sin menús», y que un paciente inscrito no aparezca en la cola. Las
/// colecciones no se cargan con <c>ListAsync</c>, así que un filtro en memoria las vería vacías.
/// </summary>
[Collection("PostgreSQL")]
public sealed class ConsultaDePendientesDeAdminIntegrationTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture;
    private MenusDbContext _dbContext = null!;
    private NpgsqlConnection _conexion = null!;
    private Sembrador _s = null!;

    public ConsultaDePendientesDeAdminIntegrationTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ReiniciarAsync();
        _dbContext = _fixture.CrearContexto();
        _conexion = await _fixture.AbrirAsync();
        _s = new Sembrador(_conexion);
    }

    public async Task DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    [Fact]
    public async Task Un_paciente_inscrito_no_aparece_en_la_cola_y_uno_sin_dieta_si()
    {
        var dieta = await _s.DietaAsync();
        var inscrito = await _s.PacienteAsync();
        await _s.InscribirAsync(inscrito, dieta);
        var sinDieta = await _s.PacienteAsync();

        var resultado = await new ConsultaDePendientesDeAdmin(_dbContext).PacientesSinDietaAsync(CancellationToken.None);

        Assert.Equal(sinDieta, Assert.Single(resultado).Id);
        Assert.DoesNotContain(resultado, r => r.Id == inscrito);
    }

    [Fact]
    public async Task Un_nutricionista_autorizado_no_aparece_en_la_cola_y_uno_sin_dietas_si()
    {
        var dieta = await _s.DietaAsync();
        var autorizado = await _s.NutricionistaAsync();
        await _s.AutorizarAsync(autorizado, dieta);
        var sinDietas = await _s.NutricionistaAsync();

        var resultado = await new ConsultaDePendientesDeAdmin(_dbContext).NutricionistasSinDietasAsync(CancellationToken.None);

        Assert.Equal(sinDietas, Assert.Single(resultado).Id);
        Assert.DoesNotContain(resultado, r => r.Id == autorizado);
    }

    [Fact]
    public async Task Una_dieta_con_menus_no_aparece_en_la_cola_y_una_sin_menus_si()
    {
        var conMenus = await _s.DietaAsync();
        var sinMenus = await _s.DietaAsync();
        var creador = await _s.NutricionistaAsync();
        await _s.AutorizarAsync(creador, conMenus);
        await _s.MenuAsync(conMenus, creador);

        var resultado = await new ConsultaDePendientesDeAdmin(_dbContext).DietasSinMenusAsync(CancellationToken.None);

        Assert.Equal(sinMenus, Assert.Single(resultado).Id);
        Assert.DoesNotContain(resultado, r => r.Id == conMenus);
    }
}
