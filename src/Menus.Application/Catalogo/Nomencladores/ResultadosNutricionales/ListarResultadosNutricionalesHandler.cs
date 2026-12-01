using Menus.Application.Comun;
using Menus.Application.Valoraciones;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Catalogo.Nomencladores.ResultadosNutricionales;

/// <summary>
/// Devuelve el catálogo tal como lo define el dominio, con el valor numérico de cada resultado: es fijo (ADR-006,
/// ADR-008), así que no hace falta ir a la base.
/// </summary>
internal sealed class ListarResultadosNutricionalesHandler
    : IHandler<ListarResultadosNutricionalesQuery, IReadOnlyList<ResultadoNutricionalDto>>
{
    /// <inheritdoc/>
    public Task<IReadOnlyList<ResultadoNutricionalDto>> HandleAsync(
        ListarResultadosNutricionalesQuery solicitud, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<ResultadoNutricionalDto>>(
            [.. ResultadoNutricional.Todos.Select(ResultadoNutricionalDto.Desde)]);
}
