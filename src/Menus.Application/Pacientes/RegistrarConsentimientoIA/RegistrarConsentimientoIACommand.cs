using Menus.Application.Comun;

namespace Menus.Application.Pacientes.RegistrarConsentimientoIA;

/// <summary>
/// Registra que un paciente autoriza el uso de sus datos clínicos en el soporte de IA (#334). Es idempotente: si ya
/// había consentimiento, actualiza la fecha y el usuario.
/// </summary>
/// <param name="PacienteId">Identificador del paciente.</param>
/// <param name="RegistradoPorUsuarioId">Usuario autenticado que registra el consentimiento.</param>
public sealed record RegistrarConsentimientoIACommand(Guid PacienteId, Guid RegistradoPorUsuarioId) : ICommand<Unidad>;
