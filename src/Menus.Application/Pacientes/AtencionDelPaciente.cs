using Menus.Application.Comun;
using Menus.Domain;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;

namespace Menus.Application.Pacientes;

/// <summary>
/// Quién gestiona el consentimiento de un paciente para la IA (#478): el Admin y los nutricionistas que lo atienden.
/// Atender al paciente es estar autorizado en al menos una de las dietas en las que está inscrito, la misma idea de
/// «atender la misma dieta» que RF-07 (<see cref="GestionDeMenus.AutorizacionPorDieta"/>).
/// </summary>
/// <remarks>
/// Los casos de uso la aplican después de buscar al paciente: un paciente que no existe da 404 antes que 403, como en
/// el resto de la API. Un paciente sin dietas no lo atiende ningún nutricionista, así que solo lo gestiona el Admin.
/// </remarks>
internal static class AtencionDelPaciente
{
    /// <summary>Mensaje del 403.</summary>
    internal const string Mensaje =
        "Solo el Admin y los nutricionistas autorizados en alguna dieta del paciente gestionan su consentimiento para la IA.";

    /// <summary>Comprueba que quien hace la petición pueda gestionar el consentimiento del paciente.</summary>
    /// <param name="identidad">Identidad del token.</param>
    /// <param name="nutricionistas">Repositorio de nutricionistas, para sus dietas autorizadas.</param>
    /// <param name="paciente">El paciente, con sus dietas inscritas.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="AccesoDenegadoException">
    /// Si no es el Admin ni un nutricionista autorizado en alguna dieta del paciente (incluye al nutricionista sin
    /// ficha en el token o que no existe).
    /// </exception>
    public static async Task ComprobarAsync(
        IIdentidadAutenticada identidad,
        INutricionistaRepository nutricionistas,
        Paciente paciente,
        CancellationToken ct)
    {
        if (identidad.Rol == RolesUsuario.Admin)
        {
            return;
        }

        var nutricionista = identidad.Rol == RolesUsuario.Nutricionista && identidad.EntidadId is { } id
            ? await nutricionistas.GetByIdAsync(id, ct)
            : null;
        if (nutricionista is null
            || !paciente.Dietas.Any(d => nutricionista.DietasAutorizadas.Any(a => a.DietaId == d.DietaId)))
        {
            throw new AccesoDenegadoException(Mensaje);
        }
    }
}
