using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.ValueObjects;

namespace Menus.Application.GeneracionDeMenus;

/// <summary>
/// Bucle común de las estrategias de <see cref="IEstrategiaGeneracionMenu"/> (#540): reparte la cantidad entre los
/// tipos de preparación y, dentro de cada tipo, pone primero los ítems de los grupos que el menú debe cubrir. Cada
/// estrategia solo decide el orden en que elige los ítems de cada grupo, así que todas respetan los mismos
/// parámetros de generación.
/// </summary>
internal static class SeleccionPorTipo
{
    /// <param name="itemsCompatibles">Ítems compatibles con la dieta (ya sin grupos prohibidos).</param>
    /// <param name="distribucion">Proporción de ítems por tipo de preparación.</param>
    /// <param name="cobertura">Grupos nutricionales que el menú debe cubrir.</param>
    /// <param name="cantidadTotal">Cantidad total de ítems del menú.</param>
    /// <param name="ordenar">Ordena los candidatos de un mismo grupo (cubierto o no) según el criterio de la estrategia.</param>
    /// <returns>Los identificadores de los ítems elegidos, sin repetir.</returns>
    internal static IReadOnlyList<Guid> Seleccionar(
        IReadOnlyList<ItemAlimentario> itemsCompatibles,
        DistribucionTiposPreparacion distribucion,
        CoberturaGruposNutricionales cobertura,
        CantidadTotalAlimentos cantidadTotal,
        Func<IEnumerable<ItemAlimentario>, IEnumerable<ItemAlimentario>> ordenar)
    {
        var gruposCubiertos = new HashSet<Guid>(cobertura.GrupoIds);
        var seleccionados = new List<Guid>();

        foreach (var (tipoId, cantidad) in EstrategiaGeneracionAleatoria.RepartirPorTipo(distribucion, cantidadTotal.Valor))
        {
            var delTipo = itemsCompatibles.Where(i => i.TipoPreparacionId == tipoId).ToList();
            if (delTipo.Count < cantidad)
            {
                throw new ReglaDeNegocioException(
                    $"No hay suficientes ítems compatibles con la dieta del tipo de preparación {tipoId}: " +
                    $"se necesitan {cantidad} y hay {delTipo.Count}.");
            }

            var prioritarios = ordenar(delTipo.Where(i => gruposCubiertos.Contains(i.GrupoNutricionalId)));
            var resto = ordenar(delTipo.Where(i => !gruposCubiertos.Contains(i.GrupoNutricionalId)));

            seleccionados.AddRange(prioritarios.Concat(resto).Take(cantidad).Select(i => i.Id));
        }

        return seleccionados;
    }
}
