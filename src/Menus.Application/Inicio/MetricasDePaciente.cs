using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Inicio;

/// <summary>Métricas del propio paciente (#511): su última valoración, los menús que tiene asignados (solo se asignan menús aprobados) y su consumo reciente.</summary>
internal sealed class MetricasDePaciente(IValoracionRepository valoraciones, IMenuRepository menus)
{
    /// <summary>Días que cuenta «la semana», incluido hoy.</summary>
    private const int DiasDeLaSemana = 7;

    /// <summary>Calcula las métricas, en el orden en que se muestran.</summary>
    /// <param name="pacienteId">Ficha del paciente del token; sin ella, todo queda vacío o en cero.</param>
    /// <param name="ct">Token de cancelación.</param>
    public async Task<IReadOnlyList<MetricaDeInicioDto>> CalcularAsync(Guid? pacienteId, CancellationToken ct)
    {
        ResultadoNutricional? ultimo = null;
        var asignados = 0;
        var servicios = 0;

        if (pacienteId is { } id)
        {
            var ultimaValoracion = (await valoraciones.GetByPacienteAsync(id, ct))
                .OrderByDescending(v => v.FechaValoracion)
                .FirstOrDefault();
            ultimo = ultimaValoracion is null
                ? null
                : ResultadoNutricional.Todos.Single(r => r.Id == ultimaValoracion.ResultadoNutricionalId);

            var desde = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1 - DiasDeLaSemana);
            var misMenus = await menus.GetByPacienteAsync(id, ct);
            asignados = misMenus.Count;
            servicios = misMenus
                .SelectMany(m => m.Asignaciones)
                .Where(a => a.PacienteId == id)
                .SelectMany(a => a.Servicios)
                .Count(s => s.FechaServicio >= desde);
        }

        return
        [
            new("ultima-valoracion", "Última valoración", ultimo?.Valor, ultimo?.Nombre),
            new("menus-asignados", "Menús asignados", asignados),
            new("consumos-semana", "Consumos de la semana", servicios),
        ];
    }
}
