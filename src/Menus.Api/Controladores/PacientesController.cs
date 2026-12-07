using Menus.Api.Auth;
using Menus.Application.Comun;
using Menus.Application.GestionDeMenus;
using Menus.Application.GestionDeMenus.ListarConsumosDePaciente;
using Menus.Application.GestionDeMenus.ListarMenusDePaciente;
using Menus.Application.Pacientes;
using Menus.Application.Pacientes.ActualizarPaciente;
using Menus.Application.Pacientes.DesinscribirDieta;
using Menus.Application.Pacientes.InscribirDieta;
using Menus.Application.Pacientes.ListarPacientes;
using Menus.Application.Pacientes.ObtenerPaciente;
using Menus.Application.Pacientes.RegistrarConsentimientoIA;
using Menus.Application.Pacientes.RevocarConsentimientoIA;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Menus.Api.Controladores;

/// <summary>
/// Pacientes y sus inscripciones en dietas (#73). Cada acción arma el comando o la consulta y lo envía al
/// despachador (ADR-010, §8); los errores los traduce el manejador global.
/// </summary>
/// <remarks>
/// No hay <c>POST /api/pacientes</c>: el alta se hace con la cuenta del paciente, en
/// <c>/api/auth/registro/paciente</c> (#70). La gestión es para un nutricionista o el administrador (#74); el detalle
/// del paciente, los menús asignados (#84) y el histórico de consumo (#85) los ve además el propio paciente. La baja
/// de una dieta (#77) y la edición de los datos del paciente (#478) quedan reservadas al administrador, y el
/// consentimiento para la IA lo gestionan el administrador y los nutricionistas que atienden al paciente. Por eso la política va en cada acción y no en la clase: la de
/// la clase se sumaría a la de cada acción.
/// </remarks>
[ApiController]
[Route("api/pacientes")]
[Produces("application/json")]
public sealed class PacientesController(IDespachador despachador, IIdentidadAutenticada identidad) : ControllerBase
{
    /// <summary>Lista los pacientes por páginas, sin sus dietas, con filtros opcionales por sala y por dieta.</summary>
    /// <param name="sala">Sala de hospitalización.</param>
    /// <param name="dieta">Dieta en la que están inscritos.</param>
    /// <param name="page">Página, desde 1.</param>
    /// <param name="size">Pacientes por página, de 1 a 100.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <response code="200">La página, en el sobre <c>{ data, total, page, size }</c>.</response>
    /// <response code="422">La paginación no es válida.</response>
    [Authorize(Policy = Politicas.NutricionistaOAdmin)]
    [HttpGet]
    [ProducesResponseType<ResultadoPaginado<PacienteDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<ResultadoPaginado<PacienteDto>> Listar(
        Guid? sala,
        Guid? dieta,
        CancellationToken ct,
        int page = 1,
        int size = 20)
        => despachador.EnviarAsync(new ListarPacientesQuery(sala, dieta, page, size), ct);

    /// <summary>Detalle de un paciente, con su sala y sus dietas inscritas (identificador y nombre).</summary>
    /// <response code="200">El paciente.</response>
    /// <response code="403">El token es de otro paciente.</response>
    /// <response code="404">No existe.</response>
    [Authorize(Policy = Politicas.PacientePropioOPersonal)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<PacienteDetalleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PacienteDetalleDto> Obtener(Guid id, CancellationToken ct)
        => despachador.EnviarAsync(new ObtenerPacienteQuery(id), ct);

    /// <summary>Cambia el nombre, la edad y la sala de un paciente. Solo el administrador, como el alta (#478).</summary>
    /// <response code="204">Actualizado.</response>
    /// <response code="403">El token no es de un administrador.</response>
    /// <response code="404">El paciente no existe, o la sala nueva no existe.</response>
    /// <response code="422">La entrada no es válida (por ejemplo, una edad negativa).</response>
    [Authorize(Policy = Politicas.SoloAdmin)]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Actualizar(Guid id, DatosDePaciente cuerpo, CancellationToken ct)
    {
        await despachador.EnviarAsync(new ActualizarPacienteCommand(id, cuerpo.Nombre, cuerpo.Edad, cuerpo.SalaId), ct);
        return NoContent();
    }

    /// <summary>
    /// Inscribe al paciente en una dieta. Si ya está inscrito, no hace nada. El Admin inscribe a cualquier paciente; un
    /// nutricionista, solo a los que ya atiende y en dietas en las que está autorizado (#478).
    /// </summary>
    /// <response code="204">Inscrito, o ya lo estaba.</response>
    /// <response code="403">Es un nutricionista que no atiende al paciente o no está autorizado en la dieta.</response>
    /// <response code="404">El paciente no existe, o la dieta no existe.</response>
    /// <response code="422">La entrada no es válida (sin dieta).</response>
    [Authorize(Policy = Politicas.NutricionistaOAdmin)]
    [HttpPost("{id:guid}/dietas")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> InscribirDieta(Guid id, InscripcionEnDieta cuerpo, CancellationToken ct)
    {
        await despachador.EnviarAsync(new InscribirDietaCommand(id, cuerpo.DietaId), ct);
        return NoContent();
    }

    /// <summary>Retira la inscripción del paciente en una dieta. Solo el administrador.</summary>
    /// <response code="204">Retirada.</response>
    /// <response code="403">El token no es de un administrador.</response>
    /// <response code="404">El paciente no existe, o no está inscrito en esa dieta.</response>
    [Authorize(Policy = Politicas.SoloAdmin)]
    [HttpDelete("{id:guid}/dietas/{dietaId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DesinscribirDieta(Guid id, Guid dietaId, CancellationToken ct)
    {
        await despachador.EnviarAsync(new DesinscribirDietaCommand(id, dietaId), ct);
        return NoContent();
    }

    /// <summary>
    /// Registra que el paciente autoriza el uso de sus datos clínicos en el soporte de IA (#334). Queda registrada la
    /// fecha y el usuario del token. Lo registran el Admin y los nutricionistas que atienden al paciente (#478).
    /// </summary>
    /// <response code="204">Registrado, o ya lo estaba (se actualiza la fecha y el usuario).</response>
    /// <response code="403">Es un nutricionista que no está autorizado en ninguna dieta del paciente.</response>
    /// <response code="404">El paciente no existe.</response>
    [Authorize(Policy = Politicas.NutricionistaOAdmin)]
    [HttpPost("{id:guid}/consentimiento-ia")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RegistrarConsentimientoIA(Guid id, CancellationToken ct)
    {
        await despachador.EnviarAsync(new RegistrarConsentimientoIACommand(id, identidad.UsuarioId), ct);
        return NoContent();
    }

    /// <summary>
    /// Revoca el consentimiento del paciente para el soporte de IA (#334). Surte efecto desde la siguiente petición. Lo
    /// revocan el Admin y los nutricionistas que atienden al paciente (#478).
    /// </summary>
    /// <response code="204">Revocado, o ya lo estaba (se actualiza la fecha y el usuario).</response>
    /// <response code="403">Es un nutricionista que no está autorizado en ninguna dieta del paciente.</response>
    /// <response code="404">El paciente no existe.</response>
    [Authorize(Policy = Politicas.NutricionistaOAdmin)]
    [HttpDelete("{id:guid}/consentimiento-ia")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevocarConsentimientoIA(Guid id, CancellationToken ct)
    {
        await despachador.EnviarAsync(new RevocarConsentimientoIACommand(id, identidad.UsuarioId), ct);
        return NoContent();
    }

    /// <summary>
    /// Los menús asignados al paciente, del más reciente al más antiguo, con lo que incluye cada uno. Los ve el propio
    /// paciente y el personal.
    /// </summary>
    /// <response code="200">Los menús; la lista está vacía si no tiene ninguno.</response>
    /// <response code="403">El token es de otro paciente.</response>
    /// <response code="404">El paciente no existe.</response>
    [Authorize(Policy = Politicas.PacientePropioOPersonal)]
    [HttpGet("{" + Politicas.ParametroDelPaciente + ":guid}/menus")]
    [ProducesResponseType<IReadOnlyList<MenuDetalleDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<MenuDetalleDto>> ListarMenus(Guid id, CancellationToken ct)
        => despachador.EnviarAsync(new ListarMenusDePacienteQuery(id), ct);

    /// <summary>
    /// El histórico de consumo del paciente: cada día en que se le sirvió un menú, con la aceptación de cada ítem, del
    /// más reciente al más antiguo. Lo ven el propio paciente y el personal.
    /// </summary>
    /// <response code="200">Los servicios; la lista está vacía si no tiene ninguno.</response>
    /// <response code="403">El token es de otro paciente.</response>
    /// <response code="404">El paciente no existe.</response>
    [Authorize(Policy = Politicas.PacientePropioOPersonal)]
    [HttpGet("{" + Politicas.ParametroDelPaciente + ":guid}/consumos")]
    [ProducesResponseType<IReadOnlyList<ServicioDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<IReadOnlyList<ServicioDto>> ListarConsumos(Guid id, CancellationToken ct)
        => despachador.EnviarAsync(new ListarConsumosDePacienteQuery(id), ct);
}
