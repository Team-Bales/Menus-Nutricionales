using Menus.Application.Comun;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Catalogo.Nomencladores.RestriccionesAlimentarias;

/// <summary>Una restricción alimentaria con los grupos nutricionales que excluye (#425).</summary>
/// <param name="Id">Identificador de la restricción.</param>
/// <param name="Nombre">Nombre de la restricción.</param>
/// <param name="GruposExcluidos">Los grupos que excluye, por nombre.</param>
public sealed record RestriccionAlimentariaDto(Guid Id, string Nombre, IReadOnlyList<NomencladorDto> GruposExcluidos);

/// <summary>El detalle de una restricción alimentaria, con sus grupos excluidos.</summary>
/// <param name="Id">Identificador de la restricción.</param>
public sealed record ObtenerRestriccionAlimentariaQuery(Guid Id) : IQuery<RestriccionAlimentariaDto>;

/// <summary>Busca la restricción con sus exclusiones y les pone nombre a los grupos.</summary>
internal sealed class ObtenerRestriccionAlimentariaHandler(
    IRestriccionAlimentariaRepository restricciones,
    INomencladorRepository<GrupoNutricional> grupos) : IHandler<ObtenerRestriccionAlimentariaQuery, RestriccionAlimentariaDto>
{
    /// <exception cref="NoEncontradoException">Si la restricción no existe.</exception>
    public async Task<RestriccionAlimentariaDto> HandleAsync(ObtenerRestriccionAlimentariaQuery solicitud, CancellationToken ct)
    {
        var restriccion = await restricciones.GetConExclusionesAsync(solicitud.Id, ct)
            ?? throw new NoEncontradoException("restricción alimentaria", solicitud.Id);

        var excluidos = restriccion.GruposExcluidos.Select(e => e.GrupoNutricionalId).ToHashSet();
        var nombres = (await grupos.ListAsync(ct))
            .Where(g => excluidos.Contains(g.Id))
            .OrderBy(g => g.Nombre, StringComparer.CurrentCulture)
            .Select(NomencladorDto.Desde)
            .ToList();

        return new RestriccionAlimentariaDto(restriccion.Id, restriccion.Nombre, nombres);
    }
}
