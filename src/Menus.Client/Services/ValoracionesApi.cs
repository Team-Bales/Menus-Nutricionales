using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Valoraciones;

namespace Menus.Client.Services;

/// <summary>Implementación de <see cref="IValoracionesApi"/> sobre el cliente HTTP de la API.</summary>
/// <param name="http">Cliente HTTP con la dirección base y el token.</param>
public sealed class ValoracionesApi(HttpClient http) : IValoracionesApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc/>
    public Task<IReadOnlyList<ResultadoNutricional>> ListarResultadosAsync(CancellationToken ct = default)
        => ObtenerAsync<IReadOnlyList<ResultadoNutricional>>("api/nomencladores/resultados-nutricionales", ct);

    /// <inheritdoc/>
    public async Task<Guid> RegistrarAsync(
        Guid menuId, Guid pacienteId, Guid resultadoNutricionalId, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync(
            "api/valoraciones", new { menuId, pacienteId, resultadoNutricionalId }, Json, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        var creada = await response.Content.ReadFromJsonAsync<ValoracionCreada>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
        return creada.Id;
    }

    /// <inheritdoc/>
    public Task<Valoracion> ObtenerAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<Valoracion>($"api/valoraciones/{id}", ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<Valoracion>> ListarDePacienteAsync(Guid pacienteId, CancellationToken ct = default)
        => ObtenerAsync<IReadOnlyList<Valoracion>>($"api/pacientes/{pacienteId}/valoraciones", ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<Valoracion>> ListarDeDietaAsync(Guid dietaId, CancellationToken ct = default)
        => ObtenerAsync<IReadOnlyList<Valoracion>>($"api/dietas/{dietaId}/valoraciones", ct);

    private async Task<T> ObtenerAsync<T>(string ruta, CancellationToken ct)
    {
        using var response = await http.GetAsync(ruta, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    private sealed record ValoracionCreada(Guid Id);
}
