using Menus.Domain.Entidades;

namespace Menus.Application.GeneracionDeMenus;

/// <summary>
/// Decide si un ítem del banco es compatible con una dieta para la generación automática (#423; informe, RF-10 y
/// «Alcance de la compatibilidad»): su grupo no está prohibido y, si es un plato, tampoco lo está el de ninguno de sus
/// ingredientes.
/// </summary>
/// <remarks>
/// <para>
/// Los grupos de los ingredientes llegan aparte (<see cref="Domain.Abstractions.Repositories.IItemAlimentarioRepository.GetGruposDeIngredientesPorPlatoAsync"/>)
/// porque el listado del banco no carga la composición. Un plato sin ingredientes registrados se juzga solo por su
/// grupo: no hay nada más que revisar.
/// </para>
/// <para>
/// R1 (disponibilidad calórica) sigue contando por el grupo propio del ítem, como lo define el informe: puede contar
/// como disponible un plato que la generación descarta por un ingrediente.
/// </para>
/// </remarks>
/// <param name="gruposProhibidos">Grupos que excluye la dieta (<see cref="Domain.Abstractions.Repositories.IDietaRepository.GetGruposProhibidosAsync"/>).</param>
/// <param name="gruposDeIngredientesPorPlato">Grupos de los ingredientes de cada plato con composición.</param>
internal sealed class CompatibilidadConLaDieta(
    IEnumerable<Guid> gruposProhibidos,
    IReadOnlyDictionary<Guid, IReadOnlyCollection<Guid>> gruposDeIngredientesPorPlato)
{
    private readonly HashSet<Guid> _gruposProhibidos = [.. gruposProhibidos];

    /// <summary>Si el ítem puede formar parte de un menú generado para la dieta.</summary>
    /// <param name="item">Alimento o plato del banco.</param>
    public bool EsCompatible(ItemAlimentario item)
        => !_gruposProhibidos.Contains(item.GrupoNutricionalId) && !TieneIngredienteProhibido(item.Id);

    private bool TieneIngredienteProhibido(Guid itemId)
        => gruposDeIngredientesPorPlato.TryGetValue(itemId, out var grupos) && grupos.Any(_gruposProhibidos.Contains);
}
