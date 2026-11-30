using Menus.Client.Catalogo;
using Menus.Client.GestionDeMenus;

namespace Menus.Client.Services;

/// <summary>Contrato de la UI con los endpoints de menús (#80).</summary>
/// <remarks>
/// Cada método llama a un endpoint de la API con el token de la sesión. Si la API responde con un error, lanza
/// <see cref="ApiException"/> con el <c>detail</c> del <c>ProblemDetails</c>, que se muestra en la página.
/// </remarks>
public interface IMenusApi
{
    /// <summary>
    /// Genera un menú automáticamente para la dieta indicada
    /// (<c>POST api/dietas/{dietaId}/menus/generacion-automatica</c>) y devuelve su identificador.
    /// </summary>
    /// <param name="solicitud">Dieta, cantidad total, distribución y grupos a cubrir.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task<Guid> GenerarAutomaticamenteAsync(SolicitudDeGeneracion solicitud, CancellationToken ct = default);

    /// <summary>Una página de menús de una dieta (<c>GET api/menus?dietaId=…</c>), del más reciente al más antiguo.</summary>
    /// <param name="dietaId">Dieta de los menús.</param>
    /// <param name="page">Página, desde 1.</param>
    /// <param name="size">Menús por página.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task<Pagina<MenuResumen>> ListarPorDietaAsync(Guid dietaId, int page, int size, CancellationToken ct = default);

    /// <summary>Un menú con su parametrización y sus ítems (<c>GET api/menus/{id}</c>).</summary>
    /// <param name="id">Identificador del menú.</param>
    /// <param name="ct">Token de cancelación.</param>
    Task<MenuDetalle> ObtenerAsync(Guid id, CancellationToken ct = default);

    /// <summary>Menús asignados a un paciente, con sus ítems (<c>GET api/pacientes/{id}/menus</c>, #390).</summary>
    Task<IReadOnlyList<MenuDetalle>> ListarDePacienteAsync(Guid pacienteId, CancellationToken ct = default);

    /// <summary>Servicios de los menús de un paciente con la aceptación de cada ítem (<c>GET api/pacientes/{id}/consumos</c>).</summary>
    Task<IReadOnlyList<ServicioDePaciente>> ListarServiciosDePacienteAsync(Guid pacienteId, CancellationToken ct = default);

    /// <summary>Asigna un menú final a un paciente inscrito en su dieta (RF-13, <c>POST api/menus/{id}/asignaciones</c>).</summary>
    /// <exception cref="ApiException">409 si no es final, el paciente no está inscrito, ya lo tiene o el nutricionista no está autorizado.</exception>
    Task AsignarAsync(Guid menuId, Guid pacienteId, CancellationToken ct = default);

    /// <summary>Registra el servicio de un día y si se aceptó cada ítem (RF-14, <c>POST …/asignaciones/{pacienteId}/servicios</c>).</summary>
    /// <exception cref="ApiException">409 si ya se sirvió ese día o el menú no está asignado; 422 si la fecha no es válida.</exception>
    Task RegistrarServicioAsync(Guid menuId, Guid pacienteId, ServicioFormulario servicio, CancellationToken ct = default);
}
