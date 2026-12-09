using Menus.Application.Valoraciones;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Inicio;

/// <summary>Pendientes del propio paciente (#512): sus valoraciones nuevas.</summary>
internal sealed class PendientesDePaciente(IValoracionRepository valoraciones, NombresDeValoraciones nombres)
{
    /// <summary>Calcula los pendientes, sin ordenar.</summary>
    /// <param name="pacienteId">Ficha del paciente del token; sin ella, no hay pendientes.</param>
    /// <param name="ct">Token de cancelación.</param>
    public async Task<IReadOnlyList<PendienteDto>> CalcularAsync(Guid? pacienteId, CancellationToken ct)
    {
        if (pacienteId is not { } id)
        {
            return [];
        }

        var desde = DateTime.UtcNow.AddDays(-ObtenerPendientesDeInicioHandler.DiasDeNovedad);
        var nuevas = (await valoraciones.GetByPacienteAsync(id, ct)).Where(v => v.FechaValoracion >= desde).ToList();
        return
        [
            .. (await nombres.ConNombresAsync(nuevas, ct)).Select(dto => new PendienteDto(
                TiposDePendiente.ValoracionPropia, dto.Id, dto.PacienteId,
                $"Nueva valoración: {dto.Resultado.Nombre}", $"Registrada por {dto.NombreNutricionista}", dto.FechaValoracion)),
        ];
    }
}
