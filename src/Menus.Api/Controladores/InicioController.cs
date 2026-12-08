using Menus.Application.Comun;
using Menus.Application.Inicio;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Menus.Api.Controladores;

/// <summary>
/// Datos del inicio de la aplicación (#511). Lo puede pedir cualquier usuario con sesión: el caso de uso decide qué
/// métricas corresponden al rol del token, así que cada uno recibe solo las suyas.
/// </summary>
[ApiController]
[Route("api/inicio")]
[Produces("application/json")]
public sealed class InicioController(IDespachador despachador) : ControllerBase
{
    /// <summary>Resumen del inicio: las métricas del rol de quien lo pide.</summary>
    /// <param name="ct">Token de cancelación.</param>
    /// <response code="200">Las métricas del rol: totales del sistema para el Admin, las de sus dietas para el nutricionista y las propias para el paciente.</response>
    /// <response code="401">Sin sesión o con el token caducado.</response>
    [HttpGet("resumen")]
    [Authorize]
    [ProducesResponseType<ResumenDeInicioDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<ResumenDeInicioDto> Resumen(CancellationToken ct)
        => despachador.EnviarAsync(new ObtenerResumenDeInicioQuery(), ct);
}
