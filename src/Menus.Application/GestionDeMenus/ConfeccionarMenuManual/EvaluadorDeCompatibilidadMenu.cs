using Menus.Application.Catalogo.Fichas;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Menus.Application.GestionDeMenus.ConfeccionarMenuManual;

/// <summary>
/// Evalúa la compatibilidad de los ítems de un menú manual con su dieta.
/// Nunca bloquea la creación: cada problema se devuelve como advertencia de compatibilidad desconocida.
/// </summary>
internal sealed class EvaluadorDeCompatibilidadMenu(
    IDietaRepository dietas,
    IItemAlimentarioRepository items,
    IAlmacenDeFichas fichas,
    ILogger<EvaluadorDeCompatibilidadMenu> logger) : ICompatibilidadEvaluador
{
    private readonly IDietaRepository _dietas = dietas;
    private readonly IItemAlimentarioRepository _items = items;
    private readonly IAlmacenDeFichas _fichas = fichas;
    private readonly ILogger<EvaluadorDeCompatibilidadMenu> _logger = logger;

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> EvaluarAsync(
        Dieta dieta,
        IReadOnlyList<ItemAlimentario> itemsElegidos,
        IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> ingredientesPorPlato,
        CancellationToken ct)
    {
        var advertencias = new List<string>();
        var gruposProhibidos = new HashSet<Guid>(await _dietas.GetGruposProhibidosAsync(dieta.Id, ct));

        // Los ítems elegidos ya traen su grupo; solo los ingredientes de los platos se leen aparte.
        var idsDeIngredientes = new HashSet<Guid>(ingredientesPorPlato.Values.SelectMany(ids => ids));
        var ingredientes = (await _items.GetByIdsAsync(idsDeIngredientes, ct)).ToDictionary(i => i.Id);

        // Ítem y, para cada plato, sus ingredientes relacionales: grupo prohibido advierte, no bloquea.
        foreach (var item in itemsElegidos)
        {
            if (gruposProhibidos.Contains(item.GrupoNutricionalId))
            {
                advertencias.Add($"El ítem \"{item.Nombre}\" pertenece a un grupo nutricional prohibido por la dieta.");
            }

            if (item is Plato plato && ingredientesPorPlato.TryGetValue(plato.Id, out var idsDelPlato))
            {
                foreach (var ingredienteId in idsDelPlato)
                {
                    if (ingredientes.TryGetValue(ingredienteId, out var ingrediente)
                        && gruposProhibidos.Contains(ingrediente.GrupoNutricionalId))
                    {
                        advertencias.Add(
                            $"El plato \"{plato.Nombre}\" incluye el ingrediente \"{ingrediente.Nombre}\" cuyo grupo está prohibido por la dieta.");
                    }
                }
            }
        }

        // Fichas: ausencia, alérgenos no registrados o composición/ficha incompleta advierten compatibilidad desconocida.
        foreach (var item in itemsElegidos)
        {
            try
            {
                var clase = item is Plato ? ClaseDeItem.Plato : ClaseDeItem.Alimento;
                var ficha = await _fichas.ObtenerAsync(clase, item.Id, ct);

                if (ficha is null)
                {
                    advertencias.Add($"Sin ficha nutricional de \"{item.Nombre}\": compatibilidad desconocida.");
                }
                else if (ficha.Alergenos is null)
                {
                    advertencias.Add($"\"{item.Nombre}\" no registra alérgenos: compatibilidad desconocida.");
                }
                else if (FichaIncompleta(ficha, item is Plato))
                {
                    advertencias.Add($"\"{item.Nombre}\" tiene la ficha nutricional incompleta: compatibilidad desconocida.");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Se registra sin datos clínicos y se degrada a advertencia: nunca es un 500.
                _logger.LogWarning(ex, "No se pudo leer la ficha del ítem {ItemId}; compatibilidad desconocida.", item.Id);
                advertencias.Add($"No se pudo leer la ficha nutricional de \"{item.Nombre}\": compatibilidad desconocida.");
            }
        }

        // No hay un mapa restricción→alérgeno configurado (informe §4.5): una dieta con restricciones deja la
        // compatibilidad alérgica indeterminada. No se inventa el mapa en #393.
        if (dieta.Restricciones.Count > 0)
        {
            advertencias.Add(
                "La dieta declara restricciones alimentarias y no hay un mapa de restricciones a alérgenos configurado, " +
                "por lo que la compatibilidad alérgica no puede determinarse.");
        }

        return advertencias;
    }

    private static bool FichaIncompleta(FichaNutricionalDto ficha, bool esPlato)
    {
        var platoSinIngredientes = esPlato && (ficha.Ingredientes?.Count ?? 0) == 0;
        object?[] datos = [ficha.PorcionReferencia, ficha.Macronutrientes, ficha.Micronutrientes, ficha.ModoPreparacion];
        return platoSinIngredientes || datos.All(d => d is null);
    }
}
