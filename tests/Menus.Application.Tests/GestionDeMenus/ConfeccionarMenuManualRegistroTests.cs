using Menus.Application;
using Menus.Application.Catalogo.Fichas;
using Menus.Application.Comun;
using Menus.Application.GestionDeMenus.ConfeccionarMenuManual;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Menus.Application.Tests.GestionDeMenus;

/// <summary>Pruebas de registro del caso de uso en el contenedor real de la aplicación (#393).</summary>
public sealed class ConfeccionarMenuManualRegistroTests
{
    /// <summary>
    /// Registra con <c>AddApplication()</c> (el registro público que usa la API) y solo los puertos de salida falsos:
    /// si el evaluador o el manejador dejaran de registrarse, la API no arrancaría en Development y daría 500 fuera de él.
    /// </summary>
    private static ServiceProvider ContenedorReal(BancoDeDietasFalso banco, BancoFalso items, Guid actor)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IDietaRepository>(banco.DietasRepo);
        services.AddSingleton<INutricionistaRepository>(banco.NutricionistasRepo);
        services.AddSingleton<IMenuRepository>(banco.MenusRepo);
        services.AddSingleton<IUnitOfWork>(banco.UnidadDeTrabajo);
        services.AddSingleton<IItemAlimentarioRepository>(items.ItemsRepo);
        services.AddSingleton<IPlatoRepository>(items.PlatosRepo);
        services.AddSingleton<IActorActual>(new ActorFalso(actor));
        services.AddSingleton<IAlmacenDeFichas>(new AlmacenDeFichasFalso());
        services.AddLogging();
        services.AddApplication();
        return services.BuildServiceProvider();
    }

    [Fact]
    public void AddApplication_registra_el_evaluador_y_resuelve_el_manejador_con_el_contenedor_real()
    {
        using var proveedor = ContenedorReal(new BancoDeDietasFalso(), new BancoFalso(), Guid.NewGuid());
        using var ambito = proveedor.CreateScope();

        Assert.IsType<EvaluadorDeCompatibilidadMenu>(ambito.ServiceProvider.GetRequiredService<ICompatibilidadEvaluador>());
        Assert.IsType<ConfeccionarMenuManualHandler>(
            ambito.ServiceProvider.GetRequiredService<IHandler<ConfeccionarMenuManualCommand, ConfeccionarMenuManualResultado>>());
    }

    [Fact]
    public async Task El_despachador_del_contenedor_real_confecciona_un_menu_de_punta_a_punta()
    {
        var banco = new BancoDeDietasFalso();
        var items = new BancoFalso();
        var dieta = banco.Agregar("Dieta renal");
        var nutricionista = banco.AgregarNutricionista(dieta.Id);
        var item = items.Agregar("Arroz");
        using var proveedor = ContenedorReal(banco, items, nutricionista.Id);
        using var ambito = proveedor.CreateScope();

        var creado = await ambito.ServiceProvider.GetRequiredService<IDespachador>().EnviarAsync(
            new ConfeccionarMenuManualCommand(dieta.Id, [item.Id], null), CancellationToken.None);

        Assert.Equal(creado.Id, Assert.Single(banco.Menus).Id);
        Assert.Contains("Sin ficha nutricional", Assert.Single(creado.Advertencias));
    }

    private sealed class AlmacenDeFichasFalso : IAlmacenDeFichas
    {
        public Task<FichaNutricionalDto?> ObtenerAsync(
            ClaseDeItem clase, Guid itemId, CancellationToken ct)
            => Task.FromResult<FichaNutricionalDto?>(null);

        public Task GuardarAsync(FichaNutricionalDto ficha, CancellationToken ct)
            => Task.CompletedTask;
    }
}
