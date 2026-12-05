using Menus.Domain.Entidades;

namespace Menus.Application.GestionDeMenus.ConfeccionarMenuManual;

/// <summary>
/// Evalúa la compatibilidad de los ítems de un menú manual con la dieta y devuelve advertencias no bloqueantes.
/// Es usada solo por <see cref="ConfeccionarMenuManualHandler"/>.
/// </summary>
public interface ICompatibilidadEvaluador
{
    /// <summary>
    /// Devuelve las advertencias de compatibilidad para <paramref name="items"/> en <paramref name="dieta"/>.
    /// Ninguna advertencia impide crear el menú.
    /// </summary>
    /// <param name="dieta">Dieta del menú.</param>
    /// <param name="items">Ítems elegidos.</param>
    /// <param name="ingredientesPorPlato">Para cada plato, los identificadores de sus ingredientes (alimentos).</param>
    /// <param name="ct">Token de cancelación.</param>
    Task<IReadOnlyList<string>> EvaluarAsync(
        Dieta dieta,
        IReadOnlyList<ItemAlimentario> items,
        IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> ingredientesPorPlato,
        CancellationToken ct);
}
