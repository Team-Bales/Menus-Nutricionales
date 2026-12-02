using Microsoft.AspNetCore.Components;

namespace Menus.Client.Services;

/// <summary>Rutas de inicio de sesión y validación del destino al que se vuelve después.</summary>
public static class RutasDeSesion
{
    /// <summary>Ruta de la pantalla de inicio de sesión.</summary>
    public const string Login = "/login";

    /// <summary>Parámetro de la query del login que dice por qué se cerró la sesión (#424).</summary>
    public const string ParametroSesion = "sesion";

    /// <summary>Valor de <see cref="ParametroSesion"/> cuando el token caducó o la API lo rechazó.</summary>
    public const string SesionCaducada = "caducada";

    /// <summary>
    /// Ruta de login que recuerda la página actual en <c>returnUrl</c>, para volver a ella al entrar.
    /// Si ya se está en el login (o en la raíz), no lleva <c>returnUrl</c>.
    /// </summary>
    /// <param name="navegacion">Navegador de la aplicación, del que se toma la URL actual.</param>
    /// <param name="sesionCaducada">
    /// Si la sesión se cerró porque el token caducó o la API lo rechazó: el login lo dice
    /// (<c>sesion=caducada</c>, #424).
    /// </param>
    public static string LoginVolviendoAqui(NavigationManager navegacion, bool sesionCaducada = false)
    {
        var actual = RutaActual(navegacion);
        var parametros = new List<string>();
        if (actual != "/" && !EsLaPantallaDeLogin(actual))
        {
            parametros.Add($"returnUrl={Uri.EscapeDataString(actual)}");
        }

        if (sesionCaducada)
        {
            parametros.Add($"{ParametroSesion}={SesionCaducada}");
        }

        return parametros.Count == 0 ? Login : $"{Login}?{string.Join('&', parametros)}";
    }

    /// <summary>Si la página actual es la de inicio de sesión, con o sin parámetros.</summary>
    /// <param name="navegacion">Navegador de la aplicación, del que se toma la URL actual.</param>
    public static bool EstaEnElLogin(NavigationManager navegacion) => EsLaPantallaDeLogin(RutaActual(navegacion));

    /// <summary>
    /// Devuelve <paramref name="returnUrl"/> solo si es una ruta local de la aplicación; si no, la raíz.
    /// Evita redirecciones abiertas a otros dominios (<c>https://…</c>, <c>//dominio</c>, <c>/\dominio</c>)
    /// y volver al propio login.
    /// </summary>
    /// <param name="returnUrl">Destino recibido en la query string.</param>
    public static string DestinoSeguro(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl)
            || !returnUrl.StartsWith('/')
            || returnUrl.StartsWith("//", StringComparison.Ordinal)
            || returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            || EsLaPantallaDeLogin(returnUrl))
        {
            return "/";
        }

        return returnUrl;
    }

    private static string RutaActual(NavigationManager navegacion) => "/" + navegacion.ToBaseRelativePath(navegacion.Uri);

    private static bool EsLaPantallaDeLogin(string ruta)
        => ruta.Equals(Login, StringComparison.OrdinalIgnoreCase)
           || ruta.StartsWith(Login + "?", StringComparison.OrdinalIgnoreCase)
           || ruta.StartsWith(Login + "/", StringComparison.OrdinalIgnoreCase);
}
