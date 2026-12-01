using Menus.Client.Valoraciones;

namespace Menus.Client.Services;

/// <summary>Cliente HTTP de las revalorizaciones que atiende el nutricionista (#392, RF-16).</summary>
public interface IRevalorizacionesApi
{
    /// <summary>
    /// Las revalorizaciones pendientes del nutricionista, de la más antigua a la más reciente
    /// (<c>GET api/nutricionistas/{id}/revalorizaciones/pendientes</c>).
    /// </summary>
    /// <param name="nutricionistaId">El nutricionista de la sesión: la API da 403 si se piden las de otro.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">Si la API responde con un error.</exception>
    Task<IReadOnlyList<RevalorizacionPendiente>> ListarPendientesAsync(Guid nutricionistaId, CancellationToken ct = default);

    /// <summary>
    /// Registra el resultado de una revalorización (<c>POST api/revalorizaciones/{id}/resultado</c>): la API crea la nueva
    /// valoración y la vincula a la revalorización.
    /// </summary>
    /// <param name="revalorizacionId">La revalorización.</param>
    /// <param name="resultadoNutricionalId">Resultado elegido del nomenclador.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>El identificador de la valoración creada.</returns>
    /// <exception cref="ApiException">409 si no es el nutricionista ejecutante o ya tiene resultado; 422 si el resultado no es válido.</exception>
    Task<Guid> RegistrarResultadoAsync(Guid revalorizacionId, Guid resultadoNutricionalId, CancellationToken ct = default);
}
