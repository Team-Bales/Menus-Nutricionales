using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Catalogo;
using Menus.Client.GestionDeMenus;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP de los endpoints de menús (#80).</summary>
public sealed class MenusApi(HttpClient http) : IMenusApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public async Task<Guid> GenerarAutomaticamenteAsync(SolicitudDeGeneracion solicitud, CancellationToken ct = default)
    {
        var cuerpo = new
        {
            solicitud.CantidadTotalAlimentos,
            Distribucion = solicitud.Distribucion.Select(d => new
            {
                d.TipoPreparacionId,
                d.Proporcion
            }),
            solicitud.GruposNutricionalesIds,
            solicitud.Estrategia
        };

        var ruta = $"api/dietas/{solicitud.DietaId}/menus/generacion-automatica";
        var creado = await EnviarAsync<MenuCreado>(HttpMethod.Post, ruta, cuerpo, ct);
        return creado.Id;
    }

    /// <inheritdoc />
    public Task<Pagina<MenuResumen>> ListarPorDietaAsync(Guid dietaId, int page, int size, CancellationToken ct = default)
        => ObtenerAsync<Pagina<MenuResumen>>($"api/menus?dietaId={dietaId}&page={page}&size={size}", ct);

    /// <inheritdoc/>
    public async Task<ConfeccionMenuManualResultado> ConfeccionarMenuManualAsync(
        Guid dietaId,
        IReadOnlyList<Guid> itemIds,
        Guid? menuRechazadoId = null,
        CancellationToken ct = default)
    {
        var cuerpo = new ConfeccionarMenuManualSolicitud(itemIds, menuRechazadoId);
        var ruta = $"api/dietas/{dietaId}/menus";
        return await EnviarAsync<ConfeccionMenuManualResultado>(HttpMethod.Post, ruta, cuerpo, ct);
    }


    /// <inheritdoc />
    public Task<MenuDetalle> ObtenerAsync(Guid id, CancellationToken ct = default)
        => ObtenerAsync<MenuDetalle>($"api/menus/{id}", ct);

    /// <inheritdoc/>
    public async Task ValidarAsync(Guid menuId, bool aprobado, DictamenFormulario formulario, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/menus/{menuId}/validar")
        {
            Content = JsonContent.Create(new { aprobado, observaciones = formulario.Observaciones }, options: Json),
        };
        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
    }

    /// <inheritdoc/>
    public async Task RegistrarReemplazoAsync(Guid menuNuevoId, Guid menuRechazadoId, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"api/menus/{menuNuevoId}/reemplazo")
        {
            Content = JsonContent.Create(new { menuRechazadoId }, options: Json),
        };
        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<MenuDetalle>> ListarDePacienteAsync(Guid pacienteId, CancellationToken ct = default)
        => ObtenerAsync<IReadOnlyList<MenuDetalle>>($"api/pacientes/{pacienteId}/menus", ct);

    /// <inheritdoc/>
    public Task<IReadOnlyList<ServicioDePaciente>> ListarServiciosDePacienteAsync(Guid pacienteId, CancellationToken ct = default)
        => ObtenerAsync<IReadOnlyList<ServicioDePaciente>>($"api/pacientes/{pacienteId}/consumos", ct);

    /// <inheritdoc/>
    public Task AsignarAsync(Guid menuId, Guid pacienteId, CancellationToken ct = default)
        => EnviarSinContenidoAsync(HttpMethod.Post, $"api/menus/{menuId}/asignaciones", new { pacienteId }, ct);

    /// <inheritdoc/>
    public Task RegistrarServicioAsync(Guid menuId, Guid pacienteId, ServicioFormulario servicio, CancellationToken ct = default)
    {
        // El nombre del ítem solo sirve para pintar el formulario: la API recibe el ítem y si se aceptó.
        var cuerpo = new
        {
            servicio.Fecha,
            Consumos = servicio.Consumos.Select(c => new { c.ItemId, c.Aceptacion }),
        };
        return EnviarSinContenidoAsync(HttpMethod.Post, $"api/menus/{menuId}/asignaciones/{pacienteId}/servicios", cuerpo, ct);
    }

    private async Task<T> ObtenerAsync<T>(string ruta, CancellationToken ct)
    {
        using var response = await http.GetAsync(ruta, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    private async Task EnviarSinContenidoAsync(HttpMethod method, string ruta, object cuerpo, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, ruta) { Content = JsonContent.Create(cuerpo, options: Json) };
        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
    }

    private async Task<T> EnviarAsync<T>(HttpMethod method, string ruta, object cuerpo, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, ruta) { Content = JsonContent.Create(cuerpo, options: Json) };
        using var response = await http.SendAsync(request, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }
}
