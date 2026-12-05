using Menus.Application.Comun;

namespace Menus.Application.GestionDeMenus.ConfeccionarMenuManual;

/// <summary>
/// Confecciona manualmente un menú para una dieta, eligiendo los ítems uno a uno (informe, RF-11).
/// El creador es el actor actual, nunca el cliente; debe estar autorizado para la dieta (RS-03).
/// Cuando se indica un menú rechazado, el vínculo se registra en la misma operación atómica
/// (no se despacha <see cref="GestionDeMenus.RegistrarReemplazo.RegistrarReemplazoHandler"/>).
/// </summary>
/// <param name="DietaId">Dieta para la que se confecciona el menú.</param>
/// <param name="ItemIds">Ítems (alimentos o platos) que incluye el menú, sin repetir.</param>
/// <param name="MenuRechazadoId">Menú rechazado al que reemplaza este, si lo hay.</param>
public sealed record ConfeccionarMenuManualCommand(
    Guid DietaId,
    IReadOnlyList<Guid> ItemIds,
    Guid? MenuRechazadoId) : ICommand<ConfeccionarMenuManualResultado>;
