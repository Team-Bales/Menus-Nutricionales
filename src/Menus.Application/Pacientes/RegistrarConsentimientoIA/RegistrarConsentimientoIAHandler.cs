using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Pacientes.RegistrarConsentimientoIA;

/// <summary>Registra el consentimiento del paciente y lo guarda con la fecha y el usuario del token (#334).</summary>
internal sealed class RegistrarConsentimientoIAHandler(
    IPacienteRepository pacientes,
    IUnitOfWork unidadDeTrabajo) : IHandler<RegistrarConsentimientoIACommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si el paciente no existe.</exception>
    public async Task<Unidad> HandleAsync(RegistrarConsentimientoIACommand solicitud, CancellationToken ct)
    {
        var paciente = await pacientes.GetByIdAsync(solicitud.PacienteId, ct)
            ?? throw new NoEncontradoException("paciente", solicitud.PacienteId);

        paciente.RegistrarConsentimientoIA(DateTime.UtcNow, solicitud.RegistradoPorUsuarioId);
        await unidadDeTrabajo.CommitAsync(ct);

        return Unidad.Valor;
    }
}
