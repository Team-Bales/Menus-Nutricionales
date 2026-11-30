using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.AsistenteIA;

namespace Menus.Client.Services;

/// <summary>Adaptador HTTP del contrato congelado de la IA (§11.1 y §11.2) y de las valoraciones del paciente.</summary>
public sealed class AsistenteIAApi(HttpClient http) : IAsistenteIAApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public async Task<RespuestaDeIA> ConsultarAsync(SolicitudDeIA solicitud, CancellationToken ct = default)
    {
        var cuerpo = new
        {
            Tarea = solicitud.Tarea.ToString(),
            solicitud.ValoracionId,

            // Sin bloques elegidos no se envían: la API usa los de la tarea (§4). Mandar una lista vacía significa lo
            // mismo, pero así la intención queda explícita.
            Bloques = solicitud.Bloques.Count == 0 ? null : solicitud.Bloques,
            solicitud.Pregunta,
        };
        using var response = await http.PostAsJsonAsync("api/ia/consultas", cuerpo, Json, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await Leer<RespuestaDeIA>(response, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ValoracionDelPaciente>> ListarValoracionesAsync(Guid pacienteId, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/pacientes/{pacienteId}/valoraciones", ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await Leer<List<ValoracionDelPaciente>>(response, ct);
    }

    /// <inheritdoc />
    public async Task<RespuestaDeIA> ExplicarAsync(Guid valoracionId, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/valoraciones/{valoracionId}/explicacion", ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await Leer<RespuestaDeIA>(response, ct);
    }

    private static async Task<T> Leer<T>(HttpResponseMessage response, CancellationToken ct)
        => await response.Content.ReadFromJsonAsync<T>(Json, ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
}
