using Menus.Application.Comun;
using Menus.Domain;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;

namespace Menus.Application.GestionDeMenus;

/// <summary>
/// Solo el administrador, o un nutricionista que atiende al paciente, puede registrar o revocar su
/// consentimiento para el uso de sus datos clínicos en el soporte de IA (issue #478).
/// </summary>
/// <remarks>
/// <para>
/// Un nutricionista <b>atiende</b> a un paciente cuando (a) creó algún menú asignado a ese paciente
/// (<see cref="Menu.NutricionistaCreadorId"/> a través de <see cref="IMenuRepository.GetByPacienteAsync"/>), o
/// (b) emitió alguna valoración nutricional de ese paciente (<see cref="ValoracionNutricional.NutricionistaId"/>
/// a través de <see cref="IValoracionRepository.GetByPacienteAsync"/>). Un paciente sin menús ni valoraciones solo
/// lo gestiona el administrador.
/// </para>
/// <para>
/// Se aplica después de comprobar que el paciente existe: un id que no existe da 404 antes que 403, como en el
/// resto de la API. Solo restringe al nutricionista; el administrador siempre pasa. Un paciente (o cualquier otro
/// rol que no sea personal) recibe 403.
/// </para>
/// </remarks>
internal static class AutorizacionPorPaciente
{
    /// <summary>Mensaje del 403.</summary>
    internal const string Mensaje = "Solo el administrador o un nutricionista que atiende al paciente puede registrar o revocar su consentimiento para el soporte de IA.";

    /// <summary>Comprueba que quien consulta pueda gestionar el consentimiento de IA del paciente.</summary>
    /// <param name="identidad">Identidad del token.</param>
    /// <param name="menus">Repositorio de menús, para las asignaciones del paciente.</param>
    /// <param name="valoraciones">Repositorio de valoraciones nutricionales del paciente.</param>
    /// <param name="pacienteId">Paciente cuyo consentimiento se consulta.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="AccesoDenegadoException">
    /// Si no es administrador ni un nutricionista que atiende al paciente.
    /// </exception>
    public static async Task ComprobarAsync(
        IIdentidadAutenticada identidad,
        IMenuRepository menus,
        IValoracionRepository valoraciones,
        Guid pacienteId,
        CancellationToken ct)
    {
        if (identidad.Rol == RolesUsuario.Admin)
        {
            return;
        }

        if (identidad.Rol != RolesUsuario.Nutricionista || identidad.EntidadId is not { } nutricionistaId)
        {
            throw new AccesoDenegadoException(Mensaje);
        }

        var menusDelPaciente = await menus.GetByPacienteAsync(pacienteId, ct);
        if (menusDelPaciente.Any(m => m.NutricionistaCreadorId == nutricionistaId))
        {
            return;
        }

        var valoracionesDelPaciente = await valoraciones.GetByPacienteAsync(pacienteId, ct);
        if (valoracionesDelPaciente.Any(v => v.NutricionistaId == nutricionistaId))
        {
            return;
        }

        throw new AccesoDenegadoException(Mensaje);
    }
}
