using System.Security.Claims;

namespace Menus.Client.Services;

/// <summary>
/// RS-02 en el cliente: solo el nutricionista que describió un alimento o un plato lo edita, compone, describe en la
/// ficha o elimina (ADR-012). Sirve para no ofrecer acciones que la API rechazaría con 409.
/// </summary>
public static class DescriptorDelItem
{
    /// <summary>El nutricionista de la sesión, o nulo si el usuario no es nutricionista o no trae su identificador.</summary>
    /// <param name="usuario">El usuario de la sesión.</param>
    /// <returns>El id del nutricionista (claim <c>entidad_id</c>, ADR-011).</returns>
    public static Guid? NutricionistaDeLaSesion(ClaimsPrincipal usuario)
        => usuario.IsInRole(RolesDeUsuario.Nutricionista)
            && Guid.TryParse(usuario.FindFirst(ClaimsDeSesion.EntidadId)?.Value, out var id)
                ? id
                : null;

    /// <summary>Indica si el nutricionista de la sesión es quien describió el ítem.</summary>
    /// <param name="nutricionistaDeLaSesion">El de <see cref="NutricionistaDeLaSesion"/>.</param>
    /// <param name="descriptor">El nutricionista que describió el ítem.</param>
    /// <returns><see langword="true"/> si coinciden.</returns>
    public static bool EsDescriptor(Guid? nutricionistaDeLaSesion, Guid descriptor)
        => nutricionistaDeLaSesion is { } id && id == descriptor;
}
