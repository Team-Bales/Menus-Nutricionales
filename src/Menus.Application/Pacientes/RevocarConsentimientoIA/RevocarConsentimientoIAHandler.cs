using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Pacientes.RevocarConsentimientoIA;

/// <summary>Revoca el consentimiento del paciente y lo guarda con la fecha y el usuario del token (#334).</summary>
internal sealed class RevocarConsentimientoIAHandler(
    IPacienteRepository pacientes,
    INutricionistaRepository nutricionistas,
    IIdentidadAutenticada identidad,
    IUnitOfWork unidadDeTrabajo) : IHandler<RevocarConsentimientoIACommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si el paciente no existe.</exception>
    /// <exception cref="AccesoDenegadoException">
    /// Si no lo pide el Admin ni un nutricionista que atiende al paciente (#478, <see cref="AtencionDelPaciente"/>).
    /// </exception>
    public async Task<Unidad> HandleAsync(RevocarConsentimientoIACommand solicitud, CancellationToken ct)
    {
        var paciente = await pacientes.GetByIdAsync(solicitud.PacienteId, ct)
            ?? throw new NoEncontradoException("paciente", solicitud.PacienteId);
        await AtencionDelPaciente.ComprobarAsync(identidad, nutricionistas, paciente, ct);

        paciente.RevocarConsentimientoIA(DateTime.UtcNow, solicitud.RegistradoPorUsuarioId);
        await unidadDeTrabajo.CommitAsync(ct);

        return Unidad.Valor;
    }
}
