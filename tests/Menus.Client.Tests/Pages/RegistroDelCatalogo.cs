using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Registra un mismo falso del catálogo como implementación de todas sus interfaces de recurso (issue #529), para que
/// las pruebas bUnit de las pantallas lo reciban igual que antes recibían <c>ICatalogoApi</c>.
/// </summary>
internal static class RegistroDelCatalogo
{
    /// <summary>Registra <paramref name="api"/> para cada contrato de recurso del catálogo.</summary>
    public static void AgregarCatalogo<T>(this IServiceCollection services, T api)
        where T : class, INomencladoresApi, IDietasApi, IRestriccionesApi, IAlimentosApi, IPlatosApi, IFichasNutricionalesApi
    {
        services.AddSingleton<INomencladoresApi>(api);
        services.AddSingleton<IDietasApi>(api);
        services.AddSingleton<IRestriccionesApi>(api);
        services.AddSingleton<IAlimentosApi>(api);
        services.AddSingleton<IPlatosApi>(api);
        services.AddSingleton<IFichasNutricionalesApi>(api);
    }
}
