using Menus.Application.Comun;
using Menus.Application.Inicio;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Menus.Api.Controladores;

/// <summary>
/// Cola de pendientes del inicio (#512). La puede pedir cualquier usuario con sesión: el caso de uso decide qué
/// pendientes corresponden al rol del token, así que cada uno recibe solo los suyos.
/// </summary>
[ApiController]
[Route("api/inicio/pendientes")]
[Produces("application/json")]
public sealed class PendientesDeInicioController(IDespachador despachador) : ControllerBase
{
    /// <summary>Lo que espera la atención de quien entra: lo más reciente primero, con un máximo de elementos.</summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <response code="200">El total de pendientes y los más recientes. El Admin recibe lo que le falta al catálogo: pacientes sin dieta, nutricionistas sin dietas autorizadas y dietas sin menús.</response>
    /// <response code="401">Sin sesión o con el token caducado.</response>
    [HttpGet]
    [Authorize]
    [ProducesResponseType<PendientesDeInicioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<PendientesDeInicioDto> Pendientes(CancellationToken ct)
        => despachador.EnviarAsync(new ObtenerPendientesDeInicioQuery(), ct);
}
