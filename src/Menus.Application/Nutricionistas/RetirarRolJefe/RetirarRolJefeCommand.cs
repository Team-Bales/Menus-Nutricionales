using Menus.Application.Comun;

namespace Menus.Application.Nutricionistas.RetirarRolJefe;

/// <summary>Retira a un nutricionista la jefatura de nutrición.</summary>
/// <param name="NutricionistaId">Identificador del nutricionista.</param>
public sealed record RetirarRolJefeCommand(Guid NutricionistaId) : ICommand<Unidad>;
