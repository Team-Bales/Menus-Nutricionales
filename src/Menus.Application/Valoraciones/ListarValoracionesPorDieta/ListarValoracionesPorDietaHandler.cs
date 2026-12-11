using Menus.Application.Comun;
using Menus.Application.GestionDeMenus;
using Menus.Domain.Abstractions.Repositories;

namespace Menus.Application.Valoraciones.ListarValoracionesPorDieta;

/// <summary>Comprueba que la dieta exista, que el nutricionista esté autorizado para ella y devuelve sus valoraciones.</summary>
internal sealed class ListarValoracionesPorDietaHandler(
    IDietaRepository dietas,
    IValoracionRepository valoraciones,
    NombresDeValoraciones nombres,
    IIdentidadAutenticada identidad,
    INutricionistaRepository nutricionistas) : IHandler<ListarValoracionesPorDietaQuery, IReadOnlyList<ValoracionDto>>
{
    /// <exception cref="NoEncontradoException">Si la dieta no existe.</exception>
    /// <exception cref="AccesoDenegadoException">
    /// Si el nutricionista del token no está autorizado para la dieta (RF-07).
    /// </exception>
    public async Task<IReadOnlyList<ValoracionDto>> HandleAsync(ListarValoracionesPorDietaQuery solicitud, CancellationToken ct)
    {
        _ = await dietas.GetByIdAsync(solicitud.DietaId, ct)
            ?? throw new NoEncontradoException("dieta", solicitud.DietaId);
        await AutorizacionPorDieta.ComprobarAsync(identidad, nutricionistas, solicitud.DietaId, ct);

        var resultado = await valoraciones.GetByDietaAsync(solicitud.DietaId, ct);
        return await nombres.ConNombresAsync(resultado, ct);
    }
}
