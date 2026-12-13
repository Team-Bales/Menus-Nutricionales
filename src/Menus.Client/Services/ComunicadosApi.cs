using System.Net.Http.Json;
using Menus.Client.Prensa;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de la prensa interna.</summary>
public sealed class ComunicadosApi(HttpClient http) : IComunicadosApi
{
    private const string Ruta = "api/comunicados";

    /// <inheritdoc/>
    public Task<IReadOnlyList<Comunicado>> VigentesAsync(int? recientes = null, CancellationToken ct = default)
        => ListarAsync(Ruta, recientes, ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<Comunicado>> TodosAsync(CancellationToken ct = default) => ListarAsync($"{Ruta}/todos", null, ct);

    /// <inheritdoc/>
    public Task PublicarAsync(ComunicadoFormulario formulario, CancellationToken ct = default)
        => EnviarAsync(HttpMethod.Post, Ruta, formulario, ct);

    /// <inheritdoc/>
    public Task EditarAsync(Guid id, ComunicadoFormulario formulario, CancellationToken ct = default)
        => EnviarAsync(HttpMethod.Put, $"{Ruta}/{id}", formulario, ct);

    /// <inheritdoc/>
    public Task RetirarAsync(Guid id, CancellationToken ct = default)
        => EnviarAsync(HttpMethod.Delete, $"{Ruta}/{id}", null, ct);

    private async Task<IReadOnlyList<Comunicado>> ListarAsync(string ruta, int? recientes = null, CancellationToken ct = default)
    {
        var uri = recientes is { } n && n > 0 ? $"{ruta}?recientes={n}" : ruta;
        using var response = await http.GetAsync(uri, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<List<Comunicado>>(cancellationToken: ct) ?? [];
    }

    private async Task EnviarAsync(HttpMethod metodo, string ruta, ComunicadoFormulario? formulario, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(metodo, ruta)
        {
            Content = formulario is null ? null : JsonContent.Create(formulario),
        };
        using var response = await http.SendAsync(peticion, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
    }
}
