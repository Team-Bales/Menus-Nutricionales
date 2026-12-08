using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de los endpoints de restricciones alimentarias (<c>api/nomencladores/restricciones-alimentarias</c>).</summary>
public sealed class RestriccionesApi(HttpClient http) : ClienteDeCatalogo(http), IRestriccionesApi
{
    /// <inheritdoc />
    public Task<RestriccionAlimentariaDetalle> ObtenerRestriccionAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<RestriccionAlimentariaDetalle>($"api/nomencladores/restricciones-alimentarias/{id}", ct);

    /// <inheritdoc />
    public Task ExcluirGrupoAsync(Guid restriccionId, Guid grupoId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(
            HttpMethod.Post,
            $"api/nomencladores/restricciones-alimentarias/{restriccionId}/grupos-excluidos",
            new { GrupoNutricionalId = grupoId },
            ct);

    /// <inheritdoc />
    public Task QuitarExclusionAsync(Guid restriccionId, Guid grupoId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(
            HttpMethod.Delete, $"api/nomencladores/restricciones-alimentarias/{restriccionId}/grupos-excluidos/{grupoId}", null, ct);
}
