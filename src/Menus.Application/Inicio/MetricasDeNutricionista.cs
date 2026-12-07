using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Inicio;

/// <summary>
/// Métricas del nutricionista (#511): sus revalorizaciones pendientes y, de las dietas en las que está autorizado
/// (RF-07), los pacientes que atiende y la valoración promedio. El jefe de nutrición suma los menús por dictaminar.
/// </summary>
internal sealed class MetricasDeNutricionista(
    INutricionistaRepository nutricionistas,
    IPacienteRepository pacientes,
    IRevalorizacionRepository revalorizaciones,
    IValoracionRepository valoraciones,
    IMenuRepository menus)
{
    /// <summary>Calcula las métricas, en el orden en que se muestran.</summary>
    /// <param name="nutricionistaId">Ficha del nutricionista del token; sin ella o sin registro, todo queda en cero.</param>
    /// <param name="ct">Token de cancelación.</param>
    public async Task<IReadOnlyList<MetricaDeInicioDto>> CalcularAsync(Guid? nutricionistaId, CancellationToken ct)
    {
        var nutricionista = nutricionistaId is { } id ? await nutricionistas.GetByIdAsync(id, ct) : null;
        var dietas = nutricionista?.DietasAutorizadas.Select(a => a.DietaId).Distinct().ToList() ?? [];

        var pendientes = nutricionista is null
            ? 0
            : (await revalorizaciones.GetPendientesByNutricionistaAsync(nutricionista.Id, ct)).Count;

        var atendidos = new HashSet<Guid>();
        var resultados = new List<int>();
        var porDictaminar = 0;
        foreach (var dietaId in dietas)
        {
            atendidos.UnionWith((await pacientes.GetByDietaAsync(dietaId, ct)).Select(p => p.Id));
            resultados.AddRange((await valoraciones.GetByDietaAsync(dietaId, ct))
                .Select(v => ResultadoNutricional.Todos.Single(r => r.Id == v.ResultadoNutricionalId).Valor));
            if (nutricionista!.EsJefe)
            {
                porDictaminar += (await menus.GetPendientesByDietaAsync(dietaId, ct)).Count;
            }
        }

        List<MetricaDeInicioDto> metricas =
        [
            new("revalorizaciones-pendientes", "Revalorizaciones pendientes", pendientes),
            new("pacientes-atendidos", "Pacientes que atiendes", atendidos.Count),
            new("valoracion-promedio", "Valoración promedio",
                resultados.Count == 0 ? null : Math.Round((decimal)resultados.Average(), 1)),
        ];

        if (nutricionista is { EsJefe: true })
        {
            metricas.Add(new("menus-por-dictaminar", "Menús por dictaminar", porDictaminar));
        }

        return metricas;
    }
}
