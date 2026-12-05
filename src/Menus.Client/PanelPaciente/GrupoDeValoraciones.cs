using Menus.Client.Administracion;
using Menus.Client.GestionDeMenus;

namespace Menus.Client.PanelPaciente;

/// <summary>Las valoraciones del paciente de una misma dieta, o las que no se pueden atribuir a ninguna (#411).</summary>
public sealed record GrupoDeValoraciones(string Nombre, IReadOnlyList<ValoracionDePaciente> Valoraciones)
{
    /// <summary>Nombre del grupo con las valoraciones de menús que no están entre los asignados o cuya dieta no figura entre las inscritas.</summary>
    public const string NombreDeOtras = "Otras";

    /// <summary>
    /// Agrupa las valoraciones por la dieta de su menú, en el orden de las dietas inscritas; una dieta sin valoraciones no
    /// genera grupo y las que no se atribuyen a ninguna dieta inscrita van al final, en <see cref="NombreDeOtras"/>.
    /// </summary>
    public static IReadOnlyList<GrupoDeValoraciones> PorDieta(
        IReadOnlyList<ValoracionDePaciente> valoraciones,
        IReadOnlyList<MenuDetalle> menus,
        IReadOnlyList<DietaInscrita> dietas)
    {
        // Un menú desconocido da Guid.Empty, que no es el identificador de ninguna dieta.
        var dietaDelMenu = menus.ToDictionary(menu => menu.Id, menu => menu.DietaId);
        var grupos = new List<GrupoDeValoraciones>();
        for (var i = 0; i < dietas.Count; i++)
        {
            var dieta = dietas[i];
            var propias = valoraciones.Where(v => dietaDelMenu.GetValueOrDefault(v.MenuId) == dieta.Id).ToList();
            if (propias.Count > 0)
            {
                grupos.Add(new GrupoDeValoraciones(dieta.Nombre, propias));
            }
        }

        var otras = valoraciones.Where(v => !dietas.Any(d => d.Id == dietaDelMenu.GetValueOrDefault(v.MenuId))).ToList();
        if (otras.Count > 0)
        {
            grupos.Add(new GrupoDeValoraciones(NombreDeOtras, otras));
        }

        return grupos;
    }
}
