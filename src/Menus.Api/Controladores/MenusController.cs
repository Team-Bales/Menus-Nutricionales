using Menus.Api.Auth;
using Menus.Application.Comun;
using Menus.Application.GeneracionDeMenus.GenerarMenuAutomaticamente;
using Menus.Application.GestionDeMenus;
using Menus.Application.GestionDeMenus.AsignarMenu;
using Menus.Application.GestionDeMenus.ConfeccionarMenuManual;
using Menus.Application.GestionDeMenus.ListarMenus;
using Menus.Application.GestionDeMenus.ObtenerMenu;
using Menus.Application.GestionDeMenus.RegistrarReemplazo;
using Menus.Application.GestionDeMenus.RegistrarServicio;
using Menus.Application.GestionDeMenus.ValidarMenu;
using Menus.Domain.Entidades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Menus.Api.Controladores;

/// <summary>
/// Menús: generación automática (#98), listado por dieta, detalle, dictamen, menú de reemplazo (#80), asignación a
/// pacientes (#84) y servicio con su consumo (#85). Cada acción arma el comando o la consulta y lo envía al despachador (ADR-010, §8); los errores los
/// traduce el manejador global.
/// </summary>
/// <remarks>
/// <para>
/// Las acciones son para un nutricionista (#74), salvo registrar el servicio, que también lo hace el propio paciente
/// (#385), y el listado, que el Admin necesita para el reporte de desempeño (#91). Por eso la política va en cada
/// acción y no en la clase: la de la clase se sumaría a la de la acción, y un paciente nunca pasaría (lo mismo que
/// arregló el #285 en las valoraciones).
/// </para>
/// <para>
/// Además, generar exige que el nutricionista esté autorizado para la dieta (RF-06) y dictaminar, que sea jefe de
/// nutrición autorizado para la dieta (RS-03); eso lo comprueban los casos de uso.
/// </para>
/// </remarks>
[ApiController]
[Route("api/menus")]
[Produces("application/json")]
public sealed class MenusController(IDespachador despachador) : ControllerBase
{
    /// <summary>
    /// Genera automáticamente un menú para la dieta, aplicando los parámetros de generación (informe, RF-10).
    /// </summary>
    /// <response code="201">Creado; <c>Location</c> apunta al menú.</response>
    /// <response code="404">La dieta no existe, o el actor no es un nutricionista existente.</response>
    /// <response code="409">
    /// El nutricionista no está autorizado para la dieta (RF-06), o no hay ítems compatibles suficientes.
    /// </response>
    /// <response code="422">La entrada no es válida (por ejemplo, proporciones que no suman 1).</response>
    [Authorize(Policy = Politicas.SoloNutricionista)]
    [HttpPost("~/api/dietas/{dietaId:guid}/menus/generacion-automatica")]
    [ProducesResponseType<IdCreadoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GenerarAutomaticamente(Guid dietaId, CuerpoDeGeneracionAutomatica cuerpo, CancellationToken ct)
    {
        // Sin Distribucion en el cuerpo, cuerpo.Distribucion llega null (Program.cs suprime el [Required]
        // implícito para que el validador responda 422, no el binder): no desreferenciarlo aquí, para que sea
        // GenerarMenuAutomaticamenteValidator quien lo rechace con 422 en vez de un 500 por NullReferenceException.
        IReadOnlyList<(Guid TipoPreparacionId, decimal Proporcion)> distribucion = cuerpo.Distribucion is null
            ? []
            : [.. cuerpo.Distribucion.Select(p => (p.TipoPreparacionId, p.Proporcion))];

        var comando = new GenerarMenuAutomaticamenteCommand(
            dietaId,
            cuerpo.CantidadTotalAlimentos,
            distribucion,
            cuerpo.GruposNutricionalesIds ?? [],
            cuerpo.Estrategia);

        var creado = await despachador.EnviarAsync(comando, ct);
        return Created($"/api/menus/{creado.Id}", creado);
    }

    /// <summary>
    /// Confecciona manualmente un menú para la dieta, eligiendo los ítems uno a uno (informe, RF-11).
    /// El creador es el actor autenticado y debe estar autorizado para la dieta (RS-03).
    /// </summary>
    /// <response code="201">Creado; <c>Location</c> apunta al menú.</response>
    /// <response code="404">La dieta no existe, o algún ítem no existe.</response>
    /// <response code="409">El nutricionista no está autorizado para la dieta (RF-06, RS-03).</response>
    /// <response code="422">La entrada no es válida.</response>
    [Authorize(Policy = Politicas.SoloNutricionista)]
    [HttpPost("~/api/dietas/{dietaId:guid}/menus")]
    [ProducesResponseType<ConfeccionarMenuManualResultado>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ConfeccionarManual(Guid dietaId, CuerpoDeConfeccionManual? cuerpo, CancellationToken ct)
    {
        if (cuerpo is null)
        {
            return UnprocessableEntity(new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Detail = "El cuerpo de la solicitud es obligatorio."
            });
        }

        var comando = new ConfeccionarMenuManualCommand(dietaId, cuerpo.ItemIds ?? [], cuerpo.MenuRechazadoId);
        var creado = await despachador.EnviarAsync(comando, ct);
        return Created($"/api/menus/{creado.Id}", creado);
    }

    /// <summary>
    /// Lista por páginas los menús de una dieta, del más reciente al más antiguo, los haya creado cualquiera de los
    /// nutricionistas autorizados para ella.
    /// </summary>
    /// <param name="dietaId">Dieta de los menús. Es obligatoria.</param>
    /// <param name="estado">Solo los menús en ese estado: <c>Pendiente</c>, <c>Final</c> o <c>Rechazado</c>.</param>
    /// <param name="page">Página, desde 1.</param>
    /// <param name="size">Menús por página, de 1 a 100.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <response code="200">La página, en el sobre <c>{ data, total, page, size }</c>.</response>
    /// <response code="404">La dieta no existe.</response>
    /// <response code="422">Falta la dieta, o la paginación no es válida.</response>
    [Authorize(Policy = Politicas.NutricionistaOAdmin)]
    [HttpGet]
    [ProducesResponseType<ResultadoPaginado<MenuDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<ResultadoPaginado<MenuDto>> Listar(
        Guid dietaId,
        EstadoDeMenu? estado,
        CancellationToken ct,
        int page = 1,
        int size = 20)
        => despachador.EnviarAsync(new ListarMenusQuery(dietaId, estado, page, size), ct);

    /// <summary>Detalle de un menú, con su parametrización, sus ítems y su dictamen, todo con nombre.</summary>
    /// <response code="200">El menú.</response>
    /// <response code="404">No existe.</response>
    [Authorize(Policy = Politicas.SoloNutricionista)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<MenuDetalleDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<MenuDetalleDto> Obtener(Guid id, CancellationToken ct)
        => despachador.EnviarAsync(new ObtenerMenuQuery(id), ct);

    /// <summary>
    /// Registra el dictamen del jefe de nutrición: aprueba el menú, que pasa a ser final, o lo rechaza, y queda
    /// registrado como rechazado.
    /// </summary>
    /// <response code="204">Dictaminado.</response>
    /// <response code="404">El menú no existe.</response>
    /// <response code="409">
    /// El actor no es jefe de nutrición autorizado para la dieta (RS-03), es quien creó el menú (RS-05), o el menú ya
    /// tiene dictamen (RS-15).
    /// </response>
    [Authorize(Policy = Politicas.SoloNutricionista)]
    [HttpPost("{id:guid}/validar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Validar(Guid id, DictamenDeMenu cuerpo, CancellationToken ct)
    {
        await despachador.EnviarAsync(new ValidarMenuCommand(id, cuerpo.Aprobado, cuerpo.Observaciones), ct);
        return NoContent();
    }

    /// <summary>Registra que el menú se confeccionó en lugar de uno rechazado (relación <c>Origina</c>).</summary>
    /// <response code="204">Registrado.</response>
    /// <response code="404">Alguno de los dos menús no existe.</response>
    /// <response code="403">El nutricionista no está autorizado para la dieta de alguno de los dos menús.</response>
    /// <response code="409">
    /// El otro menú no fue rechazado (RS-17) o es de otra dieta (RS-18), este ya tiene dictamen o ya reemplaza a otro,
    /// o el rechazo ya originó otro menú (RK-15).
    /// </response>
    /// <response code="422">Falta el menú rechazado.</response>
    [Authorize(Policy = Politicas.SoloNutricionista)]
    [HttpPost("{id:guid}/reemplazo")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegistrarReemplazo(Guid id, MenuReemplazado cuerpo, CancellationToken ct)
    {
        await despachador.EnviarAsync(new RegistrarReemplazoCommand(id, cuerpo.MenuRechazadoId), ct);
        return NoContent();
    }

    /// <summary>
    /// Asigna el menú a un paciente inscrito en su dieta. Un menú se asigna a varios pacientes, una sola vez a cada uno.
    /// </summary>
    /// <response code="204">Asignado.</response>
    /// <response code="404">El menú o el paciente no existen.</response>
    /// <response code="409">
    /// El nutricionista no está autorizado para la dieta del menú, el paciente no está inscrito en ella (RS-04), el menú
    /// no es final (RS-16) o ya está asignado a ese paciente (RC-13).
    /// </response>
    /// <response code="422">Falta el paciente.</response>
    [Authorize(Policy = Politicas.SoloNutricionista)]
    [HttpPost("{id:guid}/asignaciones")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Asignar(Guid id, AsignacionDeMenu cuerpo, CancellationToken ct)
    {
        await despachador.EnviarAsync(new AsignarMenuCommand(id, cuerpo.PacienteId), ct);
        return NoContent();
    }

    /// <summary>
    /// Registra que el menú asignado se le sirvió al paciente ese día y, en el mismo paso, si aceptó o rechazó cada ítem.
    /// Lo registra cualquier nutricionista, o el propio paciente (#385).
    /// </summary>
    /// <response code="403">Un paciente registra el servicio de otro, o el rol no es nutricionista ni paciente.</response>
    /// <response code="204">Registrado.</response>
    /// <response code="404">El menú o el paciente no existen.</response>
    /// <response code="409">
    /// El menú no es final o no está asignado al paciente, el paciente ya no está inscrito en su dieta (RS-04), ya se le
    /// sirvió ese día (RC-17), o un ítem no está en el menú (RX-01).
    /// </response>
    /// <response code="422">
    /// Falta el día, un ítem se repite (RC-14), o el día es futuro o anterior a la aprobación del menú (RS-14).
    /// </response>
    [Authorize(Policy = Politicas.NutricionistaOPaciente)]
    [HttpPost("{id:guid}/asignaciones/{pacienteId:guid}/servicios")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegistrarServicio(Guid id, Guid pacienteId, ServicioDeMenu cuerpo, CancellationToken ct)
    {
        // Un elemento nulo en la lista llega como un consumo sin ítem, para que el validador responda 422 y no un 500.
        IReadOnlyList<ConsumoDelServicio> consumos =
            [.. (cuerpo.Consumos ?? []).Select(c => new ConsumoDelServicio(c?.ItemId ?? Guid.Empty, c?.Aceptacion ?? false))];

        await despachador.EnviarAsync(new RegistrarServicioCommand(id, pacienteId, cuerpo.Fecha, consumos), ct);
        return NoContent();
    }
}
