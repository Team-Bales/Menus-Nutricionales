using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Catalogo;
using Menus.Client.Reportes;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP del listado de menús de una dieta.</summary>
public sealed class MenusApi(HttpClient http) : IMenusApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public async Task<IReadOnlyList<MenuResumen>> ListarMenusAsync(Guid dietaId, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/menus?dietaId={dietaId}&page=1&size=100", ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        var pagina = await response.Content.ReadFromJsonAsync<Pagina<MenuResumen>>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");

        return pagina.Data;
    }
}
