using Menus.Api.Auth;
using Menus.Application.Comun;
using Menus.Application.Comunicados;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Menus.Api.Controladores;

/// <summary>
/// Comunicados de la prensa interna (#513): los lee cualquier usuario con sesión, filtrados por su rol, y solo el
/// administrador los publica, edita y retira.
/// </summary>
[ApiController]
[Route("api/comunicados")]
[Produces("application/json")]
public sealed class ComunicadosController(IDespachador despachador) : ControllerBase
{
    /// <summary>Los comunicados vigentes dirigidos al rol de la sesión, del más reciente al más antiguo.</summary>
    /// <param name="recientes">Cuántos de los más recientes devolver (usado en el inicio); si se omite, todos.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <response code="200">Los comunicados.</response>
    /// <response code="401">No autenticado.</response>
    /// <response code="422"><paramref name="recientes"/> tiene que ser mayor que cero cuando se indica.</response>
    [HttpGet]
    [Authorize]
    [ProducesResponseType<IReadOnlyList<ComunicadoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<IReadOnlyList<ComunicadoDto>> Listar(int? recientes = null, CancellationToken ct = default)
        => despachador.EnviarAsync(new ListarComunicadosQuery(recientes), ct);

    /// <summary>Todos los comunicados, retirados incluidos.</summary>
    /// <response code="200">Los comunicados.</response>
    /// <response code="401">No autenticado.</response>
    /// <response code="403">No es administrador.</response>
    [HttpGet("todos")]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<IReadOnlyList<ComunicadoDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<IReadOnlyList<ComunicadoDto>> ListarTodos(CancellationToken ct)
        => despachador.EnviarAsync(new ListarTodosLosComunicadosQuery(), ct);

    /// <summary>Publica un comunicado.</summary>
    /// <response code="201">Publicado.</response>
    /// <response code="401">No autenticado.</response>
    /// <response code="403">No es administrador.</response>
    /// <response code="422">La entrada no es válida.</response>
    [HttpPost]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType<IdCreadoDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Publicar(CuerpoDeComunicado cuerpo, CancellationToken ct)
    {
        var creado = await despachador.EnviarAsync(
            new PublicarComunicadoCommand(cuerpo.Titulo, cuerpo.Texto, cuerpo.Destinatario), ct);
        return Created($"/api/comunicados/{creado.Id}", creado);
    }

    /// <summary>Cambia un comunicado vigente.</summary>
    /// <response code="204">Actualizado.</response>
    /// <response code="401">No autenticado.</response>
    /// <response code="403">No es administrador.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">Ya está retirado.</response>
    /// <response code="422">La entrada no es válida.</response>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Editar(Guid id, CuerpoDeComunicado cuerpo, CancellationToken ct)
    {
        await despachador.EnviarAsync(
            new EditarComunicadoCommand(id, cuerpo.Titulo, cuerpo.Texto, cuerpo.Destinatario), ct);
        return NoContent();
    }

    /// <summary>Deja de mostrar un comunicado; no se borra.</summary>
    /// <response code="204">Retirado.</response>
    /// <response code="401">No autenticado.</response>
    /// <response code="403">No es administrador.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">Ya estaba retirado.</response>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Politicas.SoloAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Retirar(Guid id, CancellationToken ct)
    {
        await despachador.EnviarAsync(new RetirarComunicadoCommand(id), ct);
        return NoContent();
    }
}
