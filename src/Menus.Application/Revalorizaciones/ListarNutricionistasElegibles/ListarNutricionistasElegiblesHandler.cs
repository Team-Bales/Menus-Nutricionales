using System.Globalization;
using Menus.Application.Comun;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Revalorizaciones.ListarNutricionistasElegibles;

/// <summary>Manejador de <see cref="ListarNutricionistasElegiblesQuery"/>.</summary>
/// <remarks>
/// Ordena por nombre, sin distinguir mayúsculas, y después por identificador, para que dos nutricionistas con el mismo
/// nombre salgan siempre en el mismo orden. La lista es corta (el personal de la clínica), así que se ordena en memoria.
/// </remarks>
internal sealed class ListarNutricionistasElegiblesHandler(INutricionistaRepository nutricionistas)
    : IHandler<ListarNutricionistasElegiblesQuery, IReadOnlyList<NutricionistaElegibleDto>>
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<NutricionistaElegibleDto>> HandleAsync(
        ListarNutricionistasElegiblesQuery consulta,
        CancellationToken ct)
    {
        var todos = await nutricionistas.ListAsync(ct);
        return
        [
            .. todos
                .OrderBy(n => n.Nombre, StringComparer.Create(CultureInfo.InvariantCulture, ignoreCase: true))
                .ThenBy(n => n.Id)
                .Select(n => new NutricionistaElegibleDto(n.Id, n.Nombre)),
        ];
    }
}
