using Menus.Application.Comun;
using Menus.Application.IA.Orquestacion;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.IA.ObtenerExplicacion;

/// <summary>
/// La explicación determinista de una valoración (#330; la ruta es <c>GET /api/valoraciones/{id}/explicacion</c>, del
/// #331, §11.2).
/// </summary>
/// <param name="ValoracionId">La valoración.</param>
public sealed record ObtenerExplicacionQuery(Guid ValoracionId) : IQuery<RespuestaIADto>;

/// <summary>Manejador de <see cref="ObtenerExplicacionQuery"/>.</summary>
/// <remarks>
/// La ve el paciente valorado y el personal, como la valoración misma (§11.2). Nunca llama al modelo, así que el
/// paciente, el usuario masivo, no genera llamadas al LLM (ADR-015). Como la ruta lleva el id de la valoración y no
/// el del paciente, la comprobación va aquí.
/// </remarks>
internal sealed class ObtenerExplicacionHandler(
    IValoracionRepository valoraciones,
    IIdentidadAutenticada identidad,
    ExplicadorIA explicador) : IHandler<ObtenerExplicacionQuery, RespuestaIADto>
{
    /// <exception cref="NoEncontradoException">Si la valoración no existe.</exception>
    /// <exception cref="AccesoDenegadoException">Si la pide un paciente que no es el valorado.</exception>
    public async Task<RespuestaIADto> HandleAsync(ObtenerExplicacionQuery solicitud, CancellationToken ct)
    {
        var valoracion = await valoraciones.GetByIdAsync(solicitud.ValoracionId, ct)
            ?? throw new NoEncontradoException("valoración", solicitud.ValoracionId);

        if (!identidad.EsPersonalOElPaciente(valoracion.PacienteId))
        {
            throw new AccesoDenegadoException("Solo el paciente valorado y el personal ven esta explicación.");
        }

        return await explicador.ExplicarDeterministaAsync(valoracion, ct);
    }
}
