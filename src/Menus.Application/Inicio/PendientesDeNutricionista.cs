using Menus.Application.Valoraciones;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Inicio;

/// <summary>
/// Pendientes del nutricionista (#512): las revalorizaciones que le pidieron, las valoraciones nuevas que otros
/// registraron en sus dietas (RF-07) y, si es jefe de nutrición, los menús de esas dietas sin dictamen.
/// </summary>
internal sealed class PendientesDeNutricionista(
    INutricionistaRepository nutricionistas,
    IRevalorizacionRepository revalorizaciones,
    IValoracionRepository valoraciones,
    IMenuRepository menus,
    IDietaRepository dietas,
    NombresDeValoraciones nombres)
{
    /// <summary>Calcula los pendientes, sin ordenar.</summary>
    /// <param name="nutricionistaId">Ficha del nutricionista del token; sin ella o sin registro, no hay pendientes.</param>
    /// <param name="ct">Token de cancelación.</param>
    public async Task<IReadOnlyList<PendienteDto>> CalcularAsync(Guid? nutricionistaId, CancellationToken ct)
    {
        var nutricionista = nutricionistaId is { } id ? await nutricionistas.GetByIdAsync(id, ct) : null;
        if (nutricionista is null)
        {
            return [];
        }

        var pendientes = new List<PendienteDto>();

        foreach (var revalorizacion in await revalorizaciones.GetPendientesByNutricionistaAsync(nutricionista.Id, ct))
        {
            if (await valoraciones.GetByIdAsync(revalorizacion.ValoracionRevisadaId, ct) is { } revisada)
            {
                var dto = await nombres.ConNombresAsync(revisada, ct);
                pendientes.Add(new(
                    TiposDePendiente.Revalorizacion, revalorizacion.Id, revisada.PacienteId,
                    $"Revalorización solicitada por {dto.NombrePaciente}", $"Resultado actual: {dto.Resultado.Nombre}",
                    revalorizacion.FechaSolicitud));
            }
        }

        var dietasAutorizadas = nutricionista.DietasAutorizadas.Select(a => a.DietaId).Distinct().ToList();
        var desde = DateTime.UtcNow.AddDays(-ObtenerPendientesDeInicioHandler.DiasDeNovedad);
        foreach (var dietaId in dietasAutorizadas)
        {
            var nuevas = (await valoraciones.GetByDietaAsync(dietaId, ct))
                .Where(v => v.FechaValoracion >= desde && v.NutricionistaId != nutricionista.Id)
                .ToList();
            foreach (var dto in await nombres.ConNombresAsync(nuevas, ct))
            {
                pendientes.Add(new(
                    TiposDePendiente.ValoracionDePaciente, dto.Id, dto.PacienteId,
                    $"Valoración {dto.Resultado.Nombre} de {dto.NombrePaciente}", $"Registrada por {dto.NombreNutricionista}",
                    dto.FechaValoracion));
            }
        }

        if (nutricionista.EsJefe)
        {
            var nombresDeDietas = (await dietas.GetByIdsAsync(dietasAutorizadas, ct)).ToDictionary(d => d.Id, d => d.Nombre);
            foreach (var dietaId in dietasAutorizadas)
            {
                foreach (var menu in await menus.GetPendientesByDietaAsync(dietaId, ct))
                {
                    pendientes.Add(new(
                        TiposDePendiente.MenuPorDictaminar, menu.Id, null,
                        $"Menú de {nombresDeDietas.GetValueOrDefault(dietaId, "una dieta")} por dictaminar", null,
                        menu.FechaCreacion));
                }
            }
        }

        return pendientes;
    }
}
