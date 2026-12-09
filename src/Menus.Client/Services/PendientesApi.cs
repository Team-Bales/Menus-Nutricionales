using System.Net.Http.Json;
using Menus.Client.Inicio;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de la cola de pendientes.</summary>
public sealed class PendientesApi(HttpClient http) : IPendientesApi
{
    /// <inheritdoc/>
    public async Task<PendientesDeInicio> PendientesAsync(CancellationToken ct = default)
    {
        using var response = await http.GetAsync("api/inicio/pendientes", ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        // Un cuerpo «null» se trata como una cola vacía: no hay nada que mostrar, pero tampoco es un error.
        return await response.Content.ReadFromJsonAsync<PendientesDeInicio>(cancellationToken: ct) ?? new PendientesDeInicio(0, []);
    }
}
