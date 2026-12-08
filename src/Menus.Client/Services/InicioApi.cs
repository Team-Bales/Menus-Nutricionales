using System.Net.Http.Json;
using Menus.Client.Inicio;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP del resumen del inicio.</summary>
public sealed class InicioApi(HttpClient http) : IInicioApi
{
    /// <inheritdoc/>
    public async Task<ResumenDeInicio> ResumenAsync(CancellationToken ct = default)
    {
        using var response = await http.GetAsync("api/inicio/resumen", ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        // Un cuerpo «null» se trata como un resumen sin métricas: no hay nada que mostrar, pero tampoco es un error.
        return await response.Content.ReadFromJsonAsync<ResumenDeInicio>(cancellationToken: ct) ?? new ResumenDeInicio([]);
    }
}
