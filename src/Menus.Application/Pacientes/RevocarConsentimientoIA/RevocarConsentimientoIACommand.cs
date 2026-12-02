using Menus.Application.Comun;

namespace Menus.Application.Pacientes.RevocarConsentimientoIA;

/// <summary>
/// Revoca el consentimiento de un paciente para el uso de sus datos clínicos en el soporte de IA (#334). Surte
/// efecto desde la siguiente petición.
/// </summary>
/// <param name="PacienteId">Identificador del paciente.</param>
/// <param name="RegistradoPorUsuarioId">Usuario autenticado que registra la revocación.</param>
public sealed record RevocarConsentimientoIACommand(Guid PacienteId, Guid RegistradoPorUsuarioId) : ICommand<Unidad>;
