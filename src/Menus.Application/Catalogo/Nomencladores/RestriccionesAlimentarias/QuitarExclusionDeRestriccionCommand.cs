using Menus.Application.Catalogo.Dietas.DisponibilidadCalorica;
using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Catalogo.Nomencladores.RestriccionesAlimentarias;

/// <summary>
/// Quita la exclusión de un grupo nutricional en una restricción alimentaria (#425). Idempotente: si no lo excluía,
/// no hace nada.
/// </summary>
/// <param name="RestriccionId">Identificador de la restricción.</param>
/// <param name="GrupoNutricionalId">Identificador del grupo que deja de estar excluido.</param>
public sealed record QuitarExclusionDeRestriccionCommand(Guid RestriccionId, Guid GrupoNutricionalId) : ICommand<Unidad>;

/// <summary>Quita la exclusión e invalida la disponibilidad calórica de las dietas, como al agregarla.</summary>
internal sealed class QuitarExclusionDeRestriccionHandler(
    IRestriccionAlimentariaRepository restricciones,
    IDietaRepository dietas,
    IUnitOfWork unidadDeTrabajo,
    ICache cache) : IHandler<QuitarExclusionDeRestriccionCommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si la restricción no existe.</exception>
    public async Task<Unidad> HandleAsync(QuitarExclusionDeRestriccionCommand solicitud, CancellationToken ct)
    {
        var restriccion = await restricciones.GetConExclusionesAsync(solicitud.RestriccionId, ct)
            ?? throw new NoEncontradoException("restricción alimentaria", solicitud.RestriccionId);

        if (restriccion.GruposExcluidos.All(e => e.GrupoNutricionalId != solicitud.GrupoNutricionalId))
        {
            return Unidad.Valor;
        }

        restriccion.QuitarExclusion(solicitud.GrupoNutricionalId);
        await unidadDeTrabajo.CommitAsync(ct);
        await CacheDeDisponibilidadCalorica.InvalidarTodasAsync(dietas, cache, ct);
        return Unidad.Valor;
    }
}
