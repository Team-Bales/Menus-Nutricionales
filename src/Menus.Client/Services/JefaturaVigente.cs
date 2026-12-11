using System.Net.Http;
using System.Security.Claims;
using Menus.Client.Administracion;

namespace Menus.Client.Services;

/// <summary>
/// Confirma la jefatura del nutricionista de la sesión con la base, no con el claim <c>esJefeNutricion</c> del token,
/// que se fija al iniciar sesión y queda desfasado si la jefatura se retira después (#558).
/// </summary>
public static class JefaturaVigente
{
    /// <summary>
    /// Indica si el nutricionista de la sesión es jefe ahora. Si el token no lo dice, o la API no responde, devuelve
    /// <see langword="false"/>: la acción no se ofrece, y la API vuelve a comprobar la regla (RS-03) al intentarla.
    /// </summary>
    /// <param name="usuario">Usuario de la sesión.</param>
    /// <param name="administracion">Consulta del nutricionista en la API.</param>
    /// <param name="ct">Token de cancelación.</param>
    public static async Task<bool> ConfirmarAsync(ClaimsPrincipal usuario, IAdministracionApi administracion, CancellationToken ct = default)
    {
        if (!RolesDeUsuario.EsJefeNutricion(usuario)
            || !Guid.TryParse(usuario.FindFirst(ClaimsDeSesion.EntidadId)?.Value, out var nutricionistaId))
        {
            return false;
        }

        try
        {
            return (await administracion.ObtenerNutricionistaAsync(nutricionistaId, ct)).EsJefe;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }
}
