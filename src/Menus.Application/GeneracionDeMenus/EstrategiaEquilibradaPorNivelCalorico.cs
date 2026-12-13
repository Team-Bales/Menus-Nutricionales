using Menus.Domain.Entidades;
using Menus.Domain.ValueObjects;

namespace Menus.Application.GeneracionDeMenus;

/// <summary>
/// Estrategia de <see cref="IEstrategiaGeneracionMenu"/> que reparte los ítems de cada tipo por igual entre los
/// niveles calóricos (#540): elige un ítem de cada nivel por turno, en orden al azar, en vez de al azar sobre todos.
/// Los parámetros de generación (distribución, cobertura y cantidad) se aplican igual que en
/// <see cref="EstrategiaGeneracionAleatoria"/>, a través de <see cref="SeleccionPorTipo"/>.
/// <para>El bucle común (<see cref="SeleccionPorTipo"/>) satisface primero la cobertura: los ítems de los grupos que
/// el menú debe cubrir se eligen antes que los demás. El equilibrio (intercalar por nivel calórico) solo decide el
/// orden dentro de cada grupo de prioridad, así que la cobertura prevalece sobre el equilibrio.</para>
/// </summary>
public sealed class EstrategiaEquilibradaPorNivelCalorico : IEstrategiaGeneracionMenu
{
    /// <inheritdoc/>
    public IReadOnlyList<Guid> SeleccionarItems(
        IReadOnlyList<ItemAlimentario> itemsCompatibles,
        DistribucionTiposPreparacion distribucion,
        CoberturaGruposNutricionales cobertura,
        CantidadTotalAlimentos cantidadTotal)
        => SeleccionPorTipo.Seleccionar(
            itemsCompatibles,
            distribucion,
            cobertura,
            cantidadTotal,
            IntercalarPorNivel);

    /// <summary>
    /// Intercala los ítems por nivel calórico: un ítem de cada nivel por turno, con el orden de los niveles y el de
    /// los ítems dentro de cada nivel al azar.
    /// </summary>
    internal static IEnumerable<ItemAlimentario> IntercalarPorNivel(IEnumerable<ItemAlimentario> candidatos)
    {
        var colas = candidatos
            .GroupBy(i => i.NivelCaloricoId)
            .Select(g => new Queue<ItemAlimentario>(g.OrderBy(_ => Random.Shared.Next())))
            .OrderBy(_ => Random.Shared.Next())
            .ToList();

        while (colas.Any(c => c.Count > 0))
        {
            foreach (var cola in colas.Where(c => c.Count > 0))
            {
                yield return cola.Dequeue();
            }
        }
    }
}
