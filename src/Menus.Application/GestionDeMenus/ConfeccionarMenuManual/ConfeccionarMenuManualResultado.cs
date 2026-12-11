namespace Menus.Application.GestionDeMenus.ConfeccionarMenuManual;

/// <summary>Resultado de confeccionar un menú manual: su identificador y las advertencias de compatibilidad.</summary>
/// <param name="Id">Identificador del menú creado.</param>
/// <param name="Advertencias">Advertencias de compatibilidad, una por ítem afectado; nunca bloquean la creación.</param>
public sealed record ConfeccionarMenuManualResultado(Guid Id, IReadOnlyList<string> Advertencias);
