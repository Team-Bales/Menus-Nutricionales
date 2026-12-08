using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;

namespace Menus.Application.Catalogo;

/// <summary>
/// RS-02 aplicada a la eliminación de un ítem del banco: solo lo borra el nutricionista que lo describió (ADR-012).
/// </summary>
internal static class ReglasDelDescriptor
{
    /// <summary>Exige que quien elimina el ítem sea quien lo describió.</summary>
    /// <param name="item">El alimento o el plato que se quiere eliminar.</param>
    /// <param name="nutricionistaId">El nutricionista que ejecuta la acción.</param>
    /// <exception cref="ReglaDeNegocioException">Si el actor no es quien describió el ítem.</exception>
    public static void ExigirParaEliminar(ItemAlimentario item, Guid nutricionistaId)
    {
        if (item.NutricionistaId != nutricionistaId)
        {
            throw new ReglaDeNegocioException(
                $"Solo el nutricionista que describió «{item.Nombre}» puede eliminarlo (RS-02).",
                "RS-02");
        }
    }
}
