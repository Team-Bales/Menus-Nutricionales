using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de los endpoints de platos (<c>api/platos</c>).</summary>
public sealed class PlatosApi(HttpClient http) : ClienteDeCatalogo(http), IPlatosApi
{
    /// <inheritdoc />
    public Task<Pagina<Plato>> ListarPlatosAsync(Guid? grupo, Guid? tipo, Guid? nivel, int page, int size, CancellationToken ct = default)
        => ObtenerAsync<Pagina<Plato>>(RutaPaginada("api/platos", grupo, tipo, nivel, page, size), ct);

    /// <inheritdoc />
    public Task<PlatoDetalle> ObtenerPlatoAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<PlatoDetalle>($"api/platos/{id}", ct);

    /// <inheritdoc />
    public async Task<Guid> CrearPlatoAsync(ClasificacionFormulario plato, IReadOnlyList<IngredienteFormulario> ingredientes, CancellationToken ct = default)
    {
        var request = new
        {
            plato.Nombre,
            plato.GrupoNutricionalId,
            plato.TipoPreparacionId,
            plato.NivelCaloricoId,
            Ingredientes = ingredientes.Select(i => new { i.AlimentoId, i.Cantidad })
        };

        return (await EnviarAsync<IdCreado>(HttpMethod.Post, "api/platos", request, ct)).Id;
    }

    /// <inheritdoc />
    public Task ActualizarPlatoAsync(Guid id, ClasificacionFormulario plato, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Put, $"api/platos/{id}", Clasificacion(plato), ct);

    /// <inheritdoc />
    public Task EliminarPlatoAsync(Guid id, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/platos/{id}", null, ct);

    /// <inheritdoc />
    public Task AgregarIngredienteAsync(Guid platoId, IngredienteFormulario ingrediente, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Post, $"api/platos/{platoId}/ingredientes", ingrediente, ct);

    /// <inheritdoc />
    public Task QuitarIngredienteAsync(Guid platoId, Guid alimentoId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/platos/{platoId}/ingredientes/{alimentoId}", null, ct);
}
