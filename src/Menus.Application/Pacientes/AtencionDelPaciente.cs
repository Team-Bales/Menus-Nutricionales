using Menus.Application.Comun;
using Menus.Domain;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;

namespace Menus.Application.Pacientes;

/// <summary>
/// Quién gestiona el consentimiento de un paciente para la IA y quién lo inscribe en una dieta (#478): el Admin y los
/// nutricionistas que lo atienden. Atender al paciente es estar autorizado en al menos una de las dietas en las que
/// está inscrito, la misma idea de «atender la misma dieta» que RF-07 (<see cref="GestionDeMenus.AutorizacionPorDieta"/>).
/// </summary>
/// <remarks>
/// Los casos de uso la aplican después de buscar al paciente: un paciente que no existe da 404 antes que 403, como en
/// el resto de la API. Un paciente sin dietas no lo atiende ningún nutricionista, así que solo lo gestiona el Admin.
/// La inscripción también exige atenderlo: si no, un nutricionista lo inscribiría en una dieta propia y con eso pasaría
/// a atenderlo (revisión de Heily en el #498).
/// </remarks>
internal static class AtencionDelPaciente
{
    /// <summary>Mensaje del 403.</summary>
    internal const string Mensaje =
        "Solo el Admin y los nutricionistas autorizados en alguna dieta del paciente gestionan su consentimiento para la IA.";

    /// <summary>Mensaje del 403 al inscribir.</summary>
    internal const string MensajeInscripcion =
        "Un nutricionista solo inscribe a los pacientes que ya atiende y en las dietas en las que está autorizado; la primera inscripción la hace el Admin.";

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

        var nutricionista = await NutricionistaDelTokenAsync(identidad, nutricionistas, ct);
        if (nutricionista is null || !Atiende(nutricionista, paciente))
        {
            throw new AccesoDenegadoException(Mensaje);
        }
    }

    /// <summary>
    /// Comprueba que quien hace la petición pueda inscribir al paciente en la dieta: el Admin siempre; un nutricionista,
    /// si ya atiende al paciente y está autorizado en esa dieta.
    /// </summary>
    /// <param name="identidad">Identidad del token.</param>
    /// <param name="nutricionistas">Repositorio de nutricionistas, para sus dietas autorizadas.</param>
    /// <param name="paciente">El paciente, con sus dietas inscritas.</param>
    /// <param name="dietaId">La dieta en la que se lo inscribe.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <exception cref="AccesoDenegadoException">
    /// Si no es el Admin, o si es un nutricionista que no atiende al paciente o no está autorizado en la dieta
    /// (incluye al nutricionista sin ficha en el token o que no existe).
    /// </exception>
    public static async Task ComprobarInscripcionAsync(
        IIdentidadAutenticada identidad,
        INutricionistaRepository nutricionistas,
        Paciente paciente,
        Guid dietaId,
        CancellationToken ct)
    {
        if (identidad.Rol == RolesUsuario.Admin)
        {
            return;
        }

        var nutricionista = await NutricionistaDelTokenAsync(identidad, nutricionistas, ct);
        if (nutricionista is null
            || !Atiende(nutricionista, paciente)
            || !nutricionista.DietasAutorizadas.Any(a => a.DietaId == dietaId))
        {
            throw new AccesoDenegadoException(MensajeInscripcion);
        }
    }

    /// <summary>El nutricionista del token, o nulo si el token no es de un nutricionista con ficha que exista.</summary>
    private static async Task<Nutricionista?> NutricionistaDelTokenAsync(
        IIdentidadAutenticada identidad,
        INutricionistaRepository nutricionistas,
        CancellationToken ct)
        => identidad.Rol == RolesUsuario.Nutricionista && identidad.EntidadId is { } id
            ? await nutricionistas.GetByIdAsync(id, ct)
            : null;

    /// <summary>Si el nutricionista está autorizado en alguna de las dietas en las que está inscrito el paciente.</summary>
    private static bool Atiende(Nutricionista nutricionista, Paciente paciente)
        => paciente.Dietas.Any(d => nutricionista.DietasAutorizadas.Any(a => a.DietaId == d.DietaId));
}
