using Menus.Api.Auth;
using Menus.Application.Comun;
using Menus.Application.IA;
using Menus.Application.IA.ConsultarIA;
using Menus.Domain.Excepciones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Menus.Api.Controladores;

/// <summary>
/// Endpoints de IA para nutricionistas (#331).
/// Solo mapea el cuerpo validado a <see cref="ConsultarIAQuery"/> y lo envía por <see cref="IDespachador"/>.
/// </summary>
/// <remarks>
/// La autorización la exige <see cref="Politicas.SoloNutricionista"/> en la clase.
/// Los errores los traduce el manejador global:
/// 400 (JSON roto), 401, 403, 404, 422 (entrada inválida), 503 (IA no disponible en tareas sin determinista).
/// </remarks>
[ApiController]
[Route("api/ia")]
[Authorize(Policy = Politicas.SoloNutricionista)]
[Produces("application/json")]
public sealed class IAController(IDespachador despachador) : ControllerBase
{
    private static readonly HashSet<string> TareasPermitidas = new(StringComparer.Ordinal)
    {
        nameof(TareaIA.ExplicarAnalisis),
        nameof(TareaIA.SugerirAcciones),
        nameof(TareaIA.GuionParaPaciente)
    };

    /// <summary>
    /// El nutricionista solicita una tarea de IA sobre una valoración.
    /// </summary>
    /// <param name="cuerpo">La tarea, la valoración, los bloques opcionales y la pregunta opcional.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>
    /// <c>RespuestaIADto</c> con <c>generadoPorIA</c> indicando si el texto salió del modelo.
    /// </returns>
    /// <response code="200">Respuesta de la IA o determinista (<c>ExplicarAnalisis</c> con IA caída).</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">El rol no es nutricionista.</response>
    /// <response code="403">El nutricionista no está autorizado para la dieta del menú de la valoración.</response>
    /// <response code="404">La valoración no existe.</response>
    /// <response code="422">Entrada inválida (tarea, bloque o pregunta).</response>
    /// <response code="503">IA no disponible en <c>SugerirAcciones</c> o <c>GuionParaPaciente</c>.</response>
    [HttpPost("consultas")]
    [ProducesResponseType<RespuestaIADto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RespuestaIADto>> Consultar(CuerpoDeConsultaIA cuerpo, CancellationToken ct)
    {
        var tarea = ValidarTarea(cuerpo.Tarea);
        var bloques = cuerpo.Bloques?.Count > 0 ? cuerpo.Bloques : null;

        var consulta = new ConsultarIAQuery(tarea, cuerpo.ValoracionId, bloques, cuerpo.Pregunta);
        var respuesta = await despachador.EnviarAsync(consulta, ct);
        return Ok(respuesta);
    }

    private static TareaIA ValidarTarea(string? tarea)
    {
        if (string.IsNullOrWhiteSpace(tarea) || !TareasPermitidas.Contains(tarea))
        {
            throw new DatoInvalidoException("tarea", "La tarea debe ser ExplicarAnalisis, SugerirAcciones o GuionParaPaciente.");
        }

        return Enum.Parse<TareaIA>(tarea);
    }
}
