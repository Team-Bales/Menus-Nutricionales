using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de los endpoints de fichas nutricionales de alimentos y platos (<c>api/alimentos/{id}/ficha</c>, <c>api/platos/{id}/ficha</c>).</summary>
public sealed class FichasNutricionalesApi(HttpClient http) : ClienteDeCatalogo(http), IFichasNutricionalesApi
{
    /// <inheritdoc />
    public async Task<FichaNutricional?> ObtenerFichaAlimentoAsync(Guid id, CancellationToken ct = default)
        => await ObtenerONullAsync($"api/alimentos/{id}/ficha", ct);

    /// <inheritdoc />
    public async Task<FichaNutricional?> ObtenerFichaPlatoAsync(Guid id, CancellationToken ct = default)
        => await ObtenerONullAsync($"api/platos/{id}/ficha", ct);

    /// <inheritdoc />
    public async Task<FichaNutricional> GuardarFichaAlimentoAsync(Guid id, FichaNutricional ficha, CancellationToken ct = default)
        => await EnviarFichaAsync(HttpMethod.Put, $"api/alimentos/{id}/ficha", ficha, ct);

    /// <inheritdoc />
    public async Task<FichaNutricional> GuardarFichaPlatoAsync(Guid id, FichaNutricional ficha, CancellationToken ct = default)
        => await EnviarFichaAsync(HttpMethod.Put, $"api/platos/{id}/ficha", ficha, ct);
}
