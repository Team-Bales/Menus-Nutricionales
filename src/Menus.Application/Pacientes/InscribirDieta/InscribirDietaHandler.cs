using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Pacientes.InscribirDieta;

/// <summary>Inscribe al paciente en la dieta, o no hace nada si ya está inscrito (idempotente).</summary>
/// <remarks>
/// El Admin inscribe a cualquier paciente en cualquier dieta; un nutricionista, solo a los pacientes que ya atiende y
/// en dietas en las que está autorizado (#478, <see cref="AtencionDelPaciente"/>). Primero van los 404 del paciente y
/// de la dieta, y después el 403.
/// </remarks>
internal sealed class InscribirDietaHandler(
    IPacienteRepository pacientes,
    IDietaRepository dietas,
    INutricionistaRepository nutricionistas,
    IIdentidadAutenticada identidad,
    IUnitOfWork unidadDeTrabajo) : IHandler<InscribirDietaCommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si el paciente no existe, o si la dieta no existe.</exception>
    /// <exception cref="AccesoDenegadoException">
    /// Si es un nutricionista que no atiende al paciente o no está autorizado en la dieta, o si no es personal.
    /// </exception>
    public async Task<Unidad> HandleAsync(InscribirDietaCommand solicitud, CancellationToken ct)
    {
        var paciente = await pacientes.GetByIdAsync(solicitud.PacienteId, ct)
            ?? throw new NoEncontradoException("paciente", solicitud.PacienteId);

        // Si ya está inscrito, la dieta existe (la inscripción la referencia con una FK)...
        var yaInscrito = paciente.Dietas.Any(d => d.DietaId == solicitud.DietaId);
        if (!yaInscrito)
        {
            _ = await dietas.GetByIdAsync(solicitud.DietaId, ct)
                ?? throw new NoEncontradoException("dieta", solicitud.DietaId);
        }

        // ...pero la regla va antes de la idempotencia, para que repetir una inscripción no se la salte.
        await AtencionDelPaciente.ComprobarInscripcionAsync(identidad, nutricionistas, paciente, solicitud.DietaId, ct);

        if (yaInscrito)
        {
            return Unidad.Valor;
        }

        paciente.InscribirDieta(solicitud.DietaId);
        await unidadDeTrabajo.CommitAsync(ct);

        return Unidad.Valor;
    }
}
