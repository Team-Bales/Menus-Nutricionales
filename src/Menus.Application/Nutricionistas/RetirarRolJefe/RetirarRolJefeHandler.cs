using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Nutricionistas.RetirarRolJefe;

/// <summary>
/// Retira la jefatura de nutrición. La operación es idempotente y no modifica las validaciones ya realizadas.
/// </summary>
internal sealed class RetirarRolJefeHandler(INutricionistaRepository nutricionistas, IUnitOfWork unidadDeTrabajo)
    : IHandler<RetirarRolJefeCommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si el nutricionista no existe.</exception>
    public async Task<Unidad> HandleAsync(RetirarRolJefeCommand solicitud, CancellationToken ct)
    {
        var nutricionista = await nutricionistas.GetByIdAsync(solicitud.NutricionistaId, ct)
            ?? throw new NoEncontradoException("nutricionista", solicitud.NutricionistaId);

        nutricionista.RetirarJefe();
        await unidadDeTrabajo.CommitAsync(ct);

        return Unidad.Valor;
    }
}
