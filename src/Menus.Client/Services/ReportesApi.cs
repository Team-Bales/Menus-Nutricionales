using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Reportes;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de los endpoints de reportes.</summary>
public sealed class ReportesApi(HttpClient http) : IReportesApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public async Task<IReadOnlyList<MenuAutomatico>> MenusAutomaticosAsync(Guid dietaId, OrdenDeReporte orden, CancellationToken ct = default)
        => await ObtenerAsync<List<MenuAutomatico>>(RutaConOrden("api/reportes/menus-automaticos", $"dietaId={dietaId}", orden), ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<AlimentoMasUsado>> AlimentosMasUsadosAsync(Guid dietaId, int top, OrdenDeReporte orden, CancellationToken ct = default)
        => await ObtenerAsync<List<AlimentoMasUsado>>(RutaConOrden("api/reportes/alimentos-mas-usados", $"dietaId={dietaId}&top={top}", orden), ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Dictamen>> DictamenesAsync(Guid revisorId, OrdenDeReporte orden, CancellationToken ct = default)
        => await ObtenerAsync<List<Dictamen>>(RutaConOrden("api/reportes/dictamenes", $"revisorId={revisorId}", orden), ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<DesempenoItem>> DesempenoMenuAsync(Guid menuId, OrdenDeReporte orden, CancellationToken ct = default)
        => await ObtenerAsync<List<DesempenoItem>>(RutaConOrden("api/reportes/desempeno-menu", $"menuId={menuId}", orden), ct);

    /// <inheritdoc />
    public Task<ComparacionDietas> ComparacionDietasAsync(
        IReadOnlyList<Guid> dietas,
        bool soloFinales,
        OrdenDeReporte porGrupo,
        OrdenDeReporte porNivel,
        OrdenDeReporte criterios,
        CancellationToken ct = default)
    {
        var query = dietas.Select(dieta => $"dietas={dieta}").ToList();
        query.Add($"soloFinales={(soloFinales ? "true" : "false")}");
        AgregarOrden(query, "Grupos", porGrupo);
        AgregarOrden(query, "Niveles", porNivel);
        AgregarOrden(query, "Equilibrio", criterios);

        return ObtenerAsync<ComparacionDietas>($"api/reportes/comparacion-dietas?{string.Join("&", query)}", ct);
    }

    /// <inheritdoc />
    public Task<CorrelacionNutricional> CorrelacionNutricionalAsync(
        DateTimeOffset? desde,
        DateTimeOffset? hasta,
        int minimoConsumos,
        OrdenDeReporte correlaciones,
        OrdenDeReporte rechazos,
        OrdenDeReporte revalorizaciones,
        CancellationToken ct = default)
    {
        var query = new List<string> { $"minimoConsumos={minimoConsumos}" };
        if (desde is not null)
        {
            query.Add($"desde={Uri.EscapeDataString(desde.Value.ToString("O", CultureInfo.InvariantCulture))}");
        }

        if (hasta is not null)
        {
            query.Add($"hasta={Uri.EscapeDataString(hasta.Value.ToString("O", CultureInfo.InvariantCulture))}");
        }

        AgregarOrden(query, "Correlacion", correlaciones);
        AgregarOrden(query, "Rechazos", rechazos);
        AgregarOrden(query, "Revalorizaciones", revalorizaciones);

        return ObtenerAsync<CorrelacionNutricional>($"api/reportes/correlacion-nutricional?{string.Join("&", query)}", ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MenuConConsumos>> MenusConConsumosPorDietaAsync(Guid dietaId, CancellationToken ct = default)
        => await ObtenerAsync<List<MenuConConsumos>>($"api/reportes/desempeno-menu/menus?dietaId={dietaId}", ct);

    private static string RutaConOrden(string ruta, string parametros, OrdenDeReporte orden)
    {
        var query = new List<string> { parametros };
        AgregarOrden(query, string.Empty, orden);
        return $"{ruta}?{string.Join("&", query)}";
    }

    private static void AgregarOrden(List<string> query, string sufijo, OrdenDeReporte orden)
    {
        if (!orden.TieneOrden)
        {
            return;
        }

        query.Add($"orden{sufijo}={Uri.EscapeDataString(orden.Columna!)}");
        query.Add($"direccion{sufijo}={Uri.EscapeDataString(orden.Direccion)}");
    }

    private async Task<T> ObtenerAsync<T>(string ruta, CancellationToken ct)
    {
        using var response = await http.GetAsync(ruta, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }
}
