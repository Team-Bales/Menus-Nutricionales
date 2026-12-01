using Menus.Client.Valoraciones;

namespace Menus.Client.Services;

/// <summary>Cliente HTTP de las valoraciones nutricionales (#391, RF-15).</summary>
public interface IValoracionesApi
{
    /// <summary>El nomenclador de resultados nutricionales, de menor a mayor valor.</summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">Si la API responde con un error.</exception>
    Task<IReadOnlyList<ResultadoNutricional>> ListarResultadosAsync(CancellationToken ct = default);

    /// <summary>Registra la valoración de un menú asignado a un paciente. Solo la registra un nutricionista.</summary>
    /// <param name="menuId">Menú de la asignación.</param>
    /// <param name="pacienteId">Paciente valorado.</param>
    /// <param name="resultadoNutricionalId">Resultado elegido del nomenclador.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>El identificador de la valoración creada.</returns>
    /// <exception cref="ApiException">Si la API responde con un error (p. ej. 404 si la asignación no existe).</exception>
    Task<Guid> RegistrarAsync(Guid menuId, Guid pacienteId, Guid resultadoNutricionalId, CancellationToken ct = default);

    /// <summary>
    /// El detalle de una valoración, con el resultado y los nombres (<c>GET api/valoraciones/{id}</c>). Lo ven el paciente
    /// valorado y el personal.
    /// </summary>
    /// <param name="id">La valoración.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">Si la API responde con un error.</exception>
    Task<Valoracion> ObtenerAsync(Guid id, CancellationToken ct = default);

    /// <summary>Las valoraciones de un paciente, de la más reciente a la más antigua.</summary>
    /// <param name="pacienteId">Paciente.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">Si la API responde con un error.</exception>
    Task<IReadOnlyList<Valoracion>> ListarDePacienteAsync(Guid pacienteId, CancellationToken ct = default);

    /// <summary>Las valoraciones de los menús de una dieta, de la más reciente a la más antigua.</summary>
    /// <param name="dietaId">Dieta.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="ApiException">Si la API responde con un error.</exception>
    Task<IReadOnlyList<Valoracion>> ListarDeDietaAsync(Guid dietaId, CancellationToken ct = default);
}
