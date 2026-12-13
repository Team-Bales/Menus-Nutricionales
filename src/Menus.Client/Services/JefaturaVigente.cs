using System.Net.Http;
using System.Security.Claims;
using Menus.Client.Administracion;

namespace Menus.Client.Services;

/// <summary>
/// Confirma la jefatura del nutricionista de la sesión con la base. El claim <c>esJefeNutricion</c> del token es solo
/// un pre-filtro de rendimiento: si el token ni siquiera lo dice, no se consulta la API. Cuando lo dice, la base tiene
/// la última palabra, porque el claim se fija al iniciar sesión y queda desfasado si la jefatura se retira después
/// (#558).
/// </summary>
public static class JefaturaVigente
{
    /// <summary>
    /// Indica si el nutricionista de la sesión es jefe ahora. Devuelve <see langword="true"/> si la base lo confirma,
    /// <see langword="false"/> si ni siquiera el token lo dice o la base dice que ya no lo es, y
    /// <see langword="null"/> si la API no respondió y no se pudo comprobar: la acción no se ofrece, y la API vuelve a
    /// comprobar la regla (RS-03) al intentarla.
    /// </summary>
    /// <param name="usuario">Usuario de la sesión.</param>
    /// <param name="administracion">Consulta del nutricionista en la API.</param>
    /// <param name="ct">Token de cancelación: si se cancela, la excepción se propaga en lugar de tragarse.</param>
    public static async Task<bool?> ConfirmarAsync(ClaimsPrincipal usuario, IAdministracionApi administracion, CancellationToken ct = default)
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
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            return null; // no se pudo comprobar: la API no respondió
        }
    }
}
