using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Clic en un botón que navega, a prueba de que la página se vuelva a pintar justo antes. Las APIs falsas responden
/// de forma asíncrona, como la real; si un repintado llega entre que se busca el botón y el clic, el clic cae sobre un
/// manejador viejo y no navega, y una comprobación inmediata de la ruta falla de forma intermitente (pasó en el CI de
/// <c>main</c> y de la PR #401).
/// </summary>
internal static class ClicDeNavegacion
{
    /// <summary>
    /// Hace clic en el único botón con ese texto hasta que la ruta termina en <paramref name="rutaEsperada"/>. Repetir el
    /// clic es inocuo porque el botón lleva siempre al mismo sitio.
    /// </summary>
    /// <param name="cut">Página renderizada.</param>
    /// <param name="textoDelBoton">Texto del botón, sin espacios alrededor.</param>
    /// <param name="navegacion">Gestor de navegación de bUnit.</param>
    /// <param name="rutaEsperada">Final de la ruta a la que debe llevar.</param>
    public static void ClicHastaNavegar<TPagina>(
        this IRenderedComponent<TPagina> cut,
        string textoDelBoton,
        BunitNavigationManager navegacion,
        string rutaEsperada)
        where TPagina : IComponent
        => cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == textoDelBoton).Click();
            Assert.EndsWith(rutaEsperada, navegacion.Uri);
        });
}
