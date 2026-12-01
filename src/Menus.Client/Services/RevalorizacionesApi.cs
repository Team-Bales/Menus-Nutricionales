using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Valoraciones;

namespace Menus.Client.Services;

/// <summary>Implementación de <see cref="IRevalorizacionesApi"/> sobre el cliente HTTP de la API.</summary>
/// <param name="http">Cliente HTTP con la dirección base y el token.</param>
public sealed class RevalorizacionesApi(HttpClient http) : IRevalorizacionesApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc/>
    public async Task<IReadOnlyList<RevalorizacionPendiente>> ListarPendientesAsync(Guid nutricionistaId, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/nutricionistas/{nutricionistaId}/revalorizaciones/pendientes", ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await Leer<List<RevalorizacionPendiente>>(response, ct);
    }

    /// <inheritdoc/>
    public async Task<Guid> RegistrarResultadoAsync(Guid revalorizacionId, Guid resultadoNutricionalId, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync(
            $"api/revalorizaciones/{revalorizacionId}/resultado", new { resultadoNutricionalId }, Json, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return (await Leer<ValoracionCreada>(response, ct)).Id;
    }

    private static async Task<T> Leer<T>(HttpResponseMessage response, CancellationToken ct)
        => await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");

    private sealed record ValoracionCreada(Guid Id);
}
