using System.Net.Http.Json;
using Menus.Client.GestionDeMenus;
using Menus.Client.PanelPaciente;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP del panel del propio paciente: sus consultas, el registro de su consumo y la solicitud de revalorización.</summary>
public sealed class PanelPacienteApi(HttpClient http) : IPanelPacienteApi
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<NutricionistaElegible>> ListarNutricionistasElegiblesAsync(CancellationToken ct = default)
        => ObtenerListaAsync<NutricionistaElegible>("api/revalorizaciones/nutricionistas", ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<MenuDetalle>> ListarMenusAsync(Guid pacienteId, CancellationToken ct = default)
        => ObtenerListaAsync<MenuDetalle>($"api/pacientes/{pacienteId}/menus", ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<ServicioDePaciente>> ListarConsumosAsync(Guid pacienteId, CancellationToken ct = default)
        => ObtenerListaAsync<ServicioDePaciente>($"api/pacientes/{pacienteId}/consumos", ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<ValoracionDePaciente>> ListarValoracionesAsync(Guid pacienteId, CancellationToken ct = default)
        => ObtenerListaAsync<ValoracionDePaciente>($"api/pacientes/{pacienteId}/valoraciones", ct);

    /// <inheritdoc/>
    public Task RegistrarConsumoAsync(Guid menuId, Guid pacienteId, ConsumoDelPacienteFormulario consumo, CancellationToken ct = default)
        => EnviarAsync(
            $"api/menus/{menuId}/asignaciones/{pacienteId}/servicios",
            new { consumo.Fecha, Consumos = consumo.Items.Select(i => new { i.ItemId, i.Aceptacion }) },
            ct);

    /// <inheritdoc/>
    public Task SolicitarRevalorizacionAsync(Guid valoracionId, Guid nutricionistaId, CancellationToken ct = default)
        => EnviarAsync("api/revalorizaciones", new { valoracionRevisadaId = valoracionId, nutricionistaId }, ct);

    private async Task<IReadOnlyList<T>> ObtenerListaAsync<T>(string ruta, CancellationToken ct)
    {
        using var response = await http.GetAsync(ruta, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        // Un cuerpo «null» se trata como una lista vacía: no hay nada que mostrar, pero tampoco es un error.
        return await response.Content.ReadFromJsonAsync<List<T>>(cancellationToken: ct) ?? [];
    }

    private async Task EnviarAsync(string ruta, object cuerpo, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync(ruta, cuerpo, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
    }
}
