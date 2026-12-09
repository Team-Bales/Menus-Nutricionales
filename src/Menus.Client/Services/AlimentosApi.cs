using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de los endpoints de alimentos (<c>api/alimentos</c>).</summary>
public sealed class AlimentosApi(HttpClient http) : ClienteDeCatalogo(http), IAlimentosApi
{
    /// <inheritdoc />
    public Task<Pagina<Alimento>> ListarAlimentosAsync(Guid? grupo, Guid? tipo, Guid? nivel, int page, int size, CancellationToken ct = default)
        => ObtenerAsync<Pagina<Alimento>>(RutaPaginada("api/alimentos", grupo, tipo, nivel, page, size), ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Alimento>> ListarTodosLosAlimentosAsync(CancellationToken ct = default)
    {
        const int size = 100;
        var firstPage = await ListarAlimentosAsync(null, null, null, 1, size, ct);
        var alimentos = firstPage.Data.ToList();
        var pages = (int)Math.Ceiling(firstPage.Total / (double)size);

        for (var page = 2; page <= pages; page++)
        {
            alimentos.AddRange((await ListarAlimentosAsync(null, null, null, page, size, ct)).Data);
        }

        return alimentos;
    }

    /// <inheritdoc />
    public Task<Alimento> ObtenerAlimentoAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<Alimento>($"api/alimentos/{id}", ct);

    /// <inheritdoc />
    public async Task<Guid> CrearAlimentoAsync(ClasificacionFormulario alimento, CancellationToken ct = default)
        => (await EnviarAsync<IdCreado>(HttpMethod.Post, "api/alimentos", alimento, ct)).Id;

    /// <inheritdoc />
    public Task ActualizarAlimentoAsync(Guid id, ClasificacionFormulario alimento, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Put, $"api/alimentos/{id}", Clasificacion(alimento), ct);

    /// <inheritdoc />
    public Task EliminarAlimentoAsync(Guid id, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/alimentos/{id}", null, ct);
}
