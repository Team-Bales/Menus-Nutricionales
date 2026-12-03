using System;
using System.Linq;
using System.Threading.Tasks;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;
using Menus.Domain.ValueObjects;
using Menus.Infrastructure.IntegrationTests.Datos;
using Menus.Infrastructure.IntegrationTests.Fixtures;
using Menus.Infrastructure.Persistence;
using Menus.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Menus.Infrastructure.IntegrationTests.Repositorios;

/// <summary>
/// Prueba de integración de la confección manual de menús (#393) sobre PostgreSQL real: crea un menú manual con
/// sus parámetros derivados, lo vincula atómicamente a un menú rechazado y comprueba que un segundo reemplazo del
/// mismo rechazado choca con la unicidad de <c>validacion_origen_id</c> (RK-15).
/// </summary>
[Collection("PostgreSQL")]
public sealed class ConfeccionarMenuManualIntegrationTests : IAsyncLifetime
{
    private static readonly Guid GrupoCereales = Guid.Parse("11111111-0000-0000-0000-000000000001");

    private readonly PostgresFixture _fixture;
    private NpgsqlConnection _conexion = null!;
    private Sembrador _s = null!;

    public ConfeccionarMenuManualIntegrationTests(PostgresFixture fixture) => _fixture = fixture;

    public async Task InitializeAsync()
    {
        await _fixture.ReiniciarAsync();
        _conexion = await _fixture.AbrirAsync();
        _s = new Sembrador(_conexion);
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private async Task<Guid> ItemAsync(Guid tipoPreparacionId, Guid nutricionistaId)
    {
        await using var ctx = _fixture.CrearContexto();
        var item = new Alimento(
            Guid.NewGuid(), $"Item {Guid.NewGuid():N}", GrupoCereales, tipoPreparacionId, NivelCalorico.Medio.Id, nutricionistaId);
        await new ItemAlimentarioRepository(ctx).AddAsync(item);
        await new UnitOfWork(ctx).CommitAsync();
        return item.Id;
    }

    [Fact]
    public async Task Creacion_manual_crea_menu_pendiente_con_parametros_derivados_y_items()
    {
        var dieta = await _s.DietaAsync(); // cubre GrupoCereales como requerido (RK-09)
        var creador = await _s.NutricionistaAsync();
        await _s.AutorizarAsync(creador, dieta);

        var entrante = await ItemAsync(TipoPreparacion.Entrante.Id, creador);
        var platoFuerte = await ItemAsync(TipoPreparacion.PlatoFuerte.Id, creador);

        var cantidad = CantidadTotalAlimentos.Crear(2);
        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas(
            [(TipoPreparacion.Entrante.Id, 0.5m), (TipoPreparacion.PlatoFuerte.Id, 0.5m)]);
        var cobertura = CoberturaGruposNutricionales.Crear([GrupoCereales]);

        Guid menuId;
        await using var ctx = _fixture.CrearContexto();
        var menu = new Menu(
            Guid.NewGuid(), dieta, creador, DateTime.UtcNow, cantidad, esAutomatico: false, distribucion, cobertura);
        menu.AgregarItem(entrante);
        menu.AgregarItem(platoFuerte);
        await new MenuRepository(ctx).AddAsync(menu);
        await new UnitOfWork(ctx).CommitAsync();
        menuId = menu.Id;

        var creado = (await MenuPorIdAsync(menuId))!;
        Assert.False(creado.EsAutomatico);
        Assert.Equal(2, creado.CantidadTotalAlimentos);
        Assert.True(creado.EsPendiente);
        Assert.Null(creado.ValidacionOrigenId);
        Assert.Equal(2, creado.Items.Count);
    }

    private async Task<Menu?> MenuPorIdAsync(Guid id)
    {
        await using var ctx = _fixture.CrearContexto();
        return await new MenuRepository(ctx).GetByIdAsync(id);
    }

    [Fact]
    public async Task Reemplazo_vincula_al_rechazado_y_segundo_reemplazo_choca_RK15()
    {
        var dieta = await _s.DietaAsync();
        var creador = await _s.NutricionistaAsync();
        var jefe = await _s.NutricionistaAsync(esJefe: true);
        await _s.AutorizarAsync(creador, dieta);
        await _s.AutorizarAsync(jefe, dieta);

        var item = await ItemAsync(TipoPreparacion.PlatoFuerte.Id, creador);

        // Menú rechazado: lo crea el creador y lo rechaza el jefe (distinta persona).
        var rechazado = new Menu(
            Guid.NewGuid(), dieta, creador, DateTime.UtcNow.AddDays(-1), 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [GrupoCereales]);
        rechazado.Rechazar(jefe, DateTime.UtcNow, "No sirve");
        Guid rechazadoId;
        await using (var ctx = _fixture.CrearContexto())
        {
            await new MenuRepository(ctx).AddAsync(rechazado);
            await new UnitOfWork(ctx).CommitAsync();
            rechazadoId = rechazado.Id;
        }

        // Primer reemplazo: se vincula al rechazado en la misma unidad de trabajo.
        var reemplazo = new Menu(
            Guid.NewGuid(), dieta, creador, DateTime.UtcNow, 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [GrupoCereales]);
        reemplazo.AgregarItem(item);
        reemplazo.RegistrarComoReemplazo(rechazado);
        await using (var ctx = _fixture.CrearContexto())
        {
            await new MenuRepository(ctx).AddAsync(reemplazo);
            await new UnitOfWork(ctx).CommitAsync();
        }

        Menu? reemplazoGuardado;
        await using (var ctx = _fixture.CrearContexto())
        {
            reemplazoGuardado = await new MenuRepository(ctx).GetByIdAsync(reemplazo.Id);
        }
        Assert.NotNull(reemplazoGuardado);
        Assert.True(reemplazoGuardado!.EsPendiente);
        Assert.Equal(rechazadoId, reemplazoGuardado.ValidacionOrigenId);

        // Segundo reemplazo del mismo rechazado: la base impide la duplicidad (RK-15, UniqueViolation → 409).
        var segundoReemplazo = new Menu(
            Guid.NewGuid(), dieta, creador, DateTime.UtcNow, 1, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [GrupoCereales]);
        segundoReemplazo.AgregarItem(item);
        segundoReemplazo.RegistrarComoReemplazo(rechazado);

        await Assert.ThrowsAsync<DbUpdateException>(async () =>
        {
            await using var ctx = _fixture.CrearContexto();
            await new MenuRepository(ctx).AddAsync(segundoReemplazo);
            await new UnitOfWork(ctx).CommitAsync();
        });
    }
}
