using Menus.Application.Catalogo.Dietas.DisponibilidadCalorica;
using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Excepciones;

namespace Menus.Application.Catalogo.Platos.EliminarPlato;

/// <summary>
/// Elimina el plato si lo describió el actor y no está en uso; su composición se borra en cascada (RX-02), y después
/// su ficha nutricional (RM-09).
/// </summary>
/// <remarks>
/// Solo lo elimina quien lo describió: RS-02 ampliada a la eliminación (ADR-012). Se comprueba antes que el uso.
/// El uso se comprueba antes para dar un mensaje claro; la clave foránea en <c>RESTRICT</c> sigue siendo la última
/// barrera (ADR-010, §3). La ficha se borra después de confirmar (ADR-010, §5). También invalida la
/// disponibilidad calórica de todas las dietas (informe, «Consultas recurrentes»; #101): la baja de un ítem del
/// banco cambia con qué cuentan.
/// </remarks>
internal sealed class EliminarPlatoHandler(
    IItemAlimentarioRepository items,
    IPlatoRepository platos,
    IDietaRepository dietas,
    IUnitOfWork unidadDeTrabajo,
    IFichasNutricionales fichas,
    ICache cache,
    IActorActual actor) : IHandler<EliminarPlatoCommand, Unidad>
{
    /// <exception cref="NoEncontradoException">Si el plato no existe.</exception>
    /// <exception cref="ReglaDeNegocioException">Si el actor no lo describió (RS-02) o si figura en algún menú (RR-22).</exception>
    public async Task<Unidad> HandleAsync(EliminarPlatoCommand solicitud, CancellationToken ct)
    {
        var plato = await platos.GetByIdAsync(solicitud.Id, ct)
            ?? throw new NoEncontradoException("plato", solicitud.Id);

        ReglasDelDescriptor.ExigirParaEliminar(plato, actor.Id);

        if (await items.FiguraEnAlgunMenuAsync(plato.Id, ct))
        {
            throw new ReglaDeNegocioException(
                $"El plato «{plato.Nombre}» figura en algún menú, y el historial del menú depende de él: no se puede eliminar.",
                "RR-22");
        }

        platos.Remove(plato);
        await unidadDeTrabajo.CommitAsync(ct);
        await fichas.EliminarAsync(plato);

        await CacheDeDisponibilidadCalorica.InvalidarTodasAsync(dietas, cache, ct);

        return Unidad.Valor;
    }
}
