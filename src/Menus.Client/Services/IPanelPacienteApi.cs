using Menus.Client.GestionDeMenus;
using Menus.Client.PanelPaciente;

namespace Menus.Client.Services;

/// <summary>Contrato HTTP del panel clínico que consulta el propio paciente (#88).</summary>
public interface IPanelPacienteApi
{
    /// <summary>Nutricionistas que el paciente puede elegir para pedir una revalorización (<c>GET api/revalorizaciones/nutricionistas</c>, #386).</summary>
    Task<IReadOnlyList<NutricionistaElegible>> ListarNutricionistasElegiblesAsync(CancellationToken ct = default);

    /// <summary>Menús asignados al paciente, con su detalle.</summary>
    Task<IReadOnlyList<MenuDetalle>> ListarMenusAsync(Guid pacienteId, CancellationToken ct = default);

    /// <summary>Servicios y aceptación de ítems del paciente.</summary>
    Task<IReadOnlyList<ServicioDePaciente>> ListarConsumosAsync(Guid pacienteId, CancellationToken ct = default);

    /// <summary>Historial de valoraciones nutricionales del paciente.</summary>
    Task<IReadOnlyList<ValoracionDePaciente>> ListarValoracionesAsync(Guid pacienteId, CancellationToken ct = default);

    /// <summary>
    /// Registra el consumo del propio paciente en un servicio de su menú (<c>POST api/menus/{id}/asignaciones/{pacienteId}/servicios</c>;
    /// la API lo permite al paciente desde el #385, solo para sí mismo).
    /// </summary>
    /// <exception cref="ApiException">409 si ya se sirvió ese día o el menú no está asignado; 422 si la fecha no es válida.</exception>
    Task RegistrarConsumoAsync(Guid menuId, Guid pacienteId, ConsumoDelPacienteFormulario consumo, CancellationToken ct = default);

    /// <summary>Solicita la revalorización de una valoración propia a un nutricionista (<c>POST api/revalorizaciones</c>, RF-16).</summary>
    /// <exception cref="ApiException">403 si la valoración no es suya; 404 si la valoración o el nutricionista no existen.</exception>
    Task SolicitarRevalorizacionAsync(Guid valoracionId, Guid nutricionistaId, CancellationToken ct = default);
}
