using Menus.Application.Comun;
using Menus.Domain.Abstractions;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.ValueObjects;

namespace Menus.Application.GestionDeMenus.ConfeccionarMenuManual;

/// <summary>
/// Confecciona manualmente un menú para una dieta (informe, RF-11): el nutricionista elige los ítems a mano,
/// sin parámetros automáticos. El menú queda <see cref="Menu.EsPendiente"/>, listo para el dictamen RF-12.
/// </summary>
internal sealed class ConfeccionarMenuManualHandler(
    IDietaRepository dietas,
    INutricionistaRepository nutricionistas,
    IItemAlimentarioRepository items,
    IMenuRepository menus,
    IPlatoRepository platos,
    IUnitOfWork unidadDeTrabajo,
    IActorActual actor,
    ICompatibilidadEvaluador compatibilidad) : IHandler<ConfeccionarMenuManualCommand, ConfeccionarMenuManualResultado>
{
    /// <exception cref="NoEncontradoException">Si la dieta, algún ítem o el menú rechazado no existen.</exception>
    /// <exception cref="ReglaDeNegocioException">
    /// Si el nutricionista no está autorizado para la dieta (RF-06, RS-03).
    /// </exception>
    public async Task<ConfeccionarMenuManualResultado> HandleAsync(
        ConfeccionarMenuManualCommand solicitud,
        CancellationToken ct)
    {
        var dieta = await dietas.GetByIdAsync(solicitud.DietaId, ct)
            ?? throw new NoEncontradoException("dieta", solicitud.DietaId);

        var nutricionistaId = actor.Id;
        var nutricionista = await nutricionistas.GetByIdAsync(nutricionistaId, ct)
            ?? throw new NoEncontradoException("nutricionista", nutricionistaId);

        if (nutricionista.DietasAutorizadas.All(a => a.DietaId != solicitud.DietaId))
        {
            throw new ReglaDeNegocioException(
                $"El nutricionista {nutricionistaId} no está autorizado para la dieta {solicitud.DietaId} (RF-06).",
                "RS-03");
        }

        var ids = solicitud.ItemIds;
        var encontrados = await items.GetByIdsAsync(ids, ct);

        // Se cargan todos los ítems y se verifica que volvió exactamente el conjunto pedido.
        if (encontrados.Count != ids.Count || encontrados.Any(i => !ids.Contains(i.Id)))
        {
            var faltante = ids.First(id => !encontrados.Any(e => e.Id == id));
            throw new NoEncontradoException("ítem", faltante);
        }

        // Derivación de parámetros automáticos sin pedírselos al cliente (RK-09 / RD-11).
        var cantidadTotal = CantidadTotalAlimentos.Crear(ids.Count);
        var distribucion = encontrados
            .GroupBy(i => i.TipoPreparacionId)
            .Select(g => (Tipo: g.Key, Proporcion: (decimal)g.Count() / ids.Count))
            .ToList();
        var cobertura = encontrados.Select(i => i.GrupoNutricionalId).Distinct().ToList();

        var menu = new Menu(
            Guid.NewGuid(),
            solicitud.DietaId,
            nutricionistaId,
            DateTime.UtcNow,
            (int)cantidadTotal,
            esAutomatico: false,
            distribucion,
            cobertura);

        foreach (var itemId in ids)
        {
            menu.AgregarItem(itemId);
        }

        // Si hay origen, se carga el menú rechazado y se registra el vínculo antes de AddAsync.
        if (solicitud.MenuRechazadoId is { } rechazadoId && rechazadoId != Guid.Empty)
        {
            var rechazado = await menus.GetByIdAsync(rechazadoId, ct)
                ?? throw new NoEncontradoException("menú", rechazadoId);
            menu.RegistrarComoReemplazo(rechazado);
        }

        var ingredientesPorPlato = await ObtenerIngredientesPorPlatoAsync(encontrados, platos, ct);
        var advertencias = await compatibilidad.EvaluarAsync(dieta, encontrados, ingredientesPorPlato, ct);

        await menus.AddAsync(menu, ct);
        await unidadDeTrabajo.CommitAsync(ct);

        return new ConfeccionarMenuManualResultado(menu.Id, advertencias);
    }

    private static async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Guid>>> ObtenerIngredientesPorPlatoAsync(
        IReadOnlyList<ItemAlimentario> encontrados,
        IPlatoRepository platos,
        CancellationToken ct)
    {
        var resultado = new Dictionary<Guid, IReadOnlyList<Guid>>();
        foreach (var plato in encontrados.OfType<Plato>())
        {
            var conIngredientes = await platos.GetConIngredientesAsync(plato.Id, ct);
            resultado[plato.Id] = conIngredientes is null
                ? []
                : [.. conIngredientes.Ingredientes.Select(i => i.AlimentoId)];
        }

        return resultado;
    }
}
