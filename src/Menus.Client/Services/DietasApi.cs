using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de los endpoints de dietas (<c>api/dietas</c>).</summary>
public sealed class DietasApi(HttpClient http) : ClienteDeCatalogo(http), IDietasApi
{
    /// <inheritdoc />
    public Task<Pagina<Dieta>> ListarDietasAsync(Guid? programa, int page, int size, CancellationToken ct = default)
        => ObtenerAsync<Pagina<Dieta>>(RutaPaginada("api/dietas", "programa", programa, page, size), ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Dieta>> ListarTodasLasDietasAsync(CancellationToken ct = default)
    {
        const int size = 100;
        var firstPage = await ListarDietasAsync(null, 1, size, ct);
        var dietas = firstPage.Data.ToList();
        var pages = (int)Math.Ceiling(firstPage.Total / (double)size);

        for (var page = 2; page <= pages; page++)
        {
            dietas.AddRange((await ListarDietasAsync(null, page, size, ct)).Data);
        }

        return dietas;
    }

    /// <inheritdoc />
    public Task<DietaDetalle> ObtenerDietaAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<DietaDetalle>($"api/dietas/{id}", ct);

    /// <inheritdoc />
    public Task<DisponibilidadCalorica> ObtenerDisponibilidadCaloricaAsync(Guid dietaId, CancellationToken ct = default)
        => ObtenerAsync<DisponibilidadCalorica>($"api/dietas/{dietaId}/disponibilidad-calorica", ct);

    /// <inheritdoc />
    public Task AgregarGrupoDietaAsync(Guid dietaId, GrupoCubiertoFormulario grupo, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Post, $"api/dietas/{dietaId}/grupos", grupo, ct);

    /// <inheritdoc />
    public Task QuitarGrupoDietaAsync(Guid dietaId, Guid grupoId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/dietas/{dietaId}/grupos/{grupoId}", null, ct);

    /// <inheritdoc />
    public Task AgregarRestriccionDietaAsync(Guid dietaId, Guid restriccionId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Post, $"api/dietas/{dietaId}/restricciones", new { RestriccionAlimentariaId = restriccionId }, ct);

    /// <inheritdoc />
    public Task QuitarRestriccionDietaAsync(Guid dietaId, Guid restriccionId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/dietas/{dietaId}/restricciones/{restriccionId}", null, ct);

    /// <inheritdoc />
    public async Task<Guid> CrearDietaAsync(DietaFormulario dieta, CancellationToken ct = default)
    {
        var cuerpo = new
        {
            dieta.Nombre,
            dieta.ProgramaAtencionId,
            Grupos = dieta.Grupos.Select(g => new { g.GrupoNutricionalId, g.Tipo }),
            dieta.Restricciones,
        };
        return (await EnviarAsync<IdCreado>(HttpMethod.Post, "api/dietas", cuerpo, ct)).Id;
    }

    /// <inheritdoc />
    public Task ActualizarDietaAsync(Guid id, DatosDeDietaFormulario dieta, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Put, $"api/dietas/{id}", new { dieta.Nombre, dieta.ProgramaAtencionId }, ct);

    /// <inheritdoc />
    public Task EliminarDietaAsync(Guid id, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Delete, $"api/dietas/{id}", null, ct);
}
