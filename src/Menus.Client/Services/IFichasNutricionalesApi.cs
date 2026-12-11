using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con las fichas nutricionales de alimentos y platos.</summary>
/// <remarks>
/// Cada método llama a un endpoint de la API con el token de la sesión. Si la API responde con un error, lanza
/// <see cref="ApiException"/> con el mensaje que se muestra en la página.
/// </remarks>
public interface IFichasNutricionalesApi
{
    /// <summary>La ficha nutricional de un alimento (<c>GET api/alimentos/{id}/ficha</c>).
    /// Devuelve <see langword="null"/> cuando el ítem no tiene ficha (404).</summary>
    /// <exception cref="ApiException">Cualquier error que no sea 404.</exception>
    Task<FichaNutricional?> ObtenerFichaAlimentoAsync(Guid id, CancellationToken ct = default);

    /// <summary>La ficha nutricional de un plato (<c>GET api/platos/{id}/ficha</c>).
    /// Devuelve <see langword="null"/> cuando el ítem no tiene ficha (404).</summary>
    /// <exception cref="ApiException">Cualquier error que no sea 404.</exception>
    Task<FichaNutricional?> ObtenerFichaPlatoAsync(Guid id, CancellationToken ct = default);

    /// <summary>Crea o reemplaza la ficha nutricional de un alimento (<c>PUT api/alimentos/{id}/ficha</c>).
    /// El cuerpo viaja en camelCase: porción, los tres bloques, alérgenos e ingredientes.</summary>
    /// <returns>La ficha guardada.</returns>
    /// <exception cref="ApiException">Cualquier error de la API, incluidos 422 con errores por campo.</exception>
    Task<FichaNutricional> GuardarFichaAlimentoAsync(Guid id, FichaNutricional ficha, CancellationToken ct = default);

    /// <summary>Crea o reemplaza la ficha nutricional de un plato (<c>PUT api/platos/{id}/ficha</c>).
    /// El cuerpo viaja en camelCase: porción, los tres bloques, alérgenos e ingredientes.</summary>
    /// <returns>La ficha guardada.</returns>
    /// <exception cref="ApiException">Cualquier error de la API, incluidos 422 con errores por campo.</exception>
    Task<FichaNutricional> GuardarFichaPlatoAsync(Guid id, FichaNutricional ficha, CancellationToken ct = default);
}
