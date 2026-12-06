using Menus.Application.Comun;
using Menus.Application.GestionDeMenus;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Pacientes.RevocarConsentimientoIA;

/// <summary>Revoca el consentimiento del paciente y lo guarda con la fecha y el usuario del token (#334).</summary>
internal sealed class RevocarConsentimientoIAHandler(
    IPacienteRepository pacientes,
    IMenuRepository menus,
    IValoracionRepository valoraciones,
    IIdentidadAutenticada identidad,
    IUnitOfWork unidadDeTrabajo) : IHandler<RevocarConsentimientoIACommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si el paciente no existe.</exception>
    /// <exception cref="AccesoDenegadoException">
    /// Si no es administrador ni un nutricionista que atiende al paciente.
    /// </exception>
    public async Task<Unidad> HandleAsync(RevocarConsentimientoIACommand solicitud, CancellationToken ct)
    {
        // 404 antes que 403: un paciente que no existe nunca se autoriza.
        var paciente = await pacientes.GetByIdAsync(solicitud.PacienteId, ct)
            ?? throw new NoEncontradoException("paciente", solicitud.PacienteId);

        await AutorizacionPorPaciente.ComprobarAsync(identidad, menus, valoraciones, solicitud.PacienteId, ct);

        paciente.RevocarConsentimientoIA(DateTime.UtcNow, solicitud.RegistradoPorUsuarioId);
        await unidadDeTrabajo.CommitAsync(ct);

        return Unidad.Valor;
    }
}
