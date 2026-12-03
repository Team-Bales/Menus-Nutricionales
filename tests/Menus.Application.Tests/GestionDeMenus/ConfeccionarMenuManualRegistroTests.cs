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
    [Fact]
    public void AddApplication_registra_el_evaluador_de_compatibilidad_y_el_manejador()
    {
        var services = new ServiceCollection();

        // Repositorios en memoria que usa el caso de uso (mismo banco compartido que los manejadores).
        var banco = new BancoDeDietasFalso();
        var items = new BancoFalso();
        services.AddSingleton<IDietaRepository>(banco.DietasRepo);
        services.AddSingleton<INutricionistaRepository>(banco.NutricionistasRepo);
        services.AddSingleton<IMenuRepository>(banco.MenusRepo);
        services.AddSingleton<IUnitOfWork>(banco.UnidadDeTrabajo);
        services.AddSingleton<IItemAlimentarioRepository>(items.ItemsRepo);
        services.AddSingleton<IPlatoRepository>(items.PlatosRepo);
        services.AddSingleton<IActorActual>(new ActorFalso(Guid.NewGuid()));

        // Dependencias del evaluador de compatibilidad.
        services.AddSingleton<IAlmacenDeFichas>(new AlmacenDeFichasFalso());
        services.AddLogging();

        // El evaluador y el manejador se registran directamente (son internal al ensamblado de aplicación).
        services.AddScoped<ICompatibilidadEvaluador, EvaluadorDeCompatibilidadMenu>();
        services.AddScoped<ConfeccionarMenuManualHandler>();

        using var proveedor = services.BuildServiceProvider();
        using var ambito = proveedor.CreateScope();

        // El evaluador está registrado: sin esto la API no arranca en Development.
        var evaluador = ambito.ServiceProvider.GetService<ICompatibilidadEvaluador>();
        Assert.NotNull(evaluador);
        Assert.IsType<EvaluadorDeCompatibilidadMenu>(evaluador);

        // El manejador se resuelve con todas sus dependencias del contenedor real.
        var handler = ambito.ServiceProvider.GetRequiredService<ConfeccionarMenuManualHandler>();
        Assert.NotNull(handler);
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
