using Menus.Domain.Nomenclators;

namespace Menus.Domain.Abstractions.Repositories;

/// <summary>
/// Repositorio de <see cref="RestriccionAlimentaria"/>: el de un nomenclador, más la lectura con los grupos que excluye
/// (relación <c>Excluye</c>, #425).
/// </summary>
public interface IRestriccionAlimentariaRepository : INomencladorRepository<RestriccionAlimentaria>
{
    /// <summary>
    /// Busca la restricción con sus <see cref="RestriccionAlimentaria.GruposExcluidos"/> cargados, para poder agregar
    /// o quitar exclusiones: <see cref="IRepository{TEntity, TId}.GetByIdAsync"/> no los trae.
    /// </summary>
    /// <param name="id">Identificador de la restricción.</param>
    /// <param name="cancellationToken">Token de cancelación.</param>
    /// <returns>La restricción con sus exclusiones, o nulo si no existe.</returns>
    Task<RestriccionAlimentaria?> GetConExclusionesAsync(Guid id, CancellationToken cancellationToken = default);
}
