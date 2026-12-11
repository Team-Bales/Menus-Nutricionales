using System.IO;
using Bunit;
using Menus.Client.Reportes;

namespace Menus.Client.Tests.Shared;

/// <summary>Pruebas de la cabecera de impresión y del botón de exportar a PDF, compartidos por las pantallas (#411).</summary>
public sealed class ImpresionTests : BunitContext
{
    [Fact]
    public void La_cabecera_de_impresion_muestra_el_titulo_el_subtitulo_y_la_fecha()
    {
        var cut = Render<EncabezadoDeImpresion>(parametros => parametros
            .Add(cabecera => cabecera.Titulo, "Mi información nutricional")
            .Add(cabecera => cabecera.Subtitulo, "Tus menús y valoraciones."));

        Assert.Contains("Mi información nutricional", cut.Markup);
        Assert.Contains("Tus menús y valoraciones.", cut.Markup);
        Assert.Contains("Generado el", cut.Markup);
        Assert.Equal(2, cut.FindAll("p").Count);
    }

    [Fact]
    public void La_cabecera_de_impresion_sin_subtitulo_solo_muestra_la_fecha()
    {
        var cut = Render<EncabezadoDeImpresion>(parametros => parametros
            .Add(cabecera => cabecera.Titulo, "Mi información nutricional"));

        Assert.Contains("Mi información nutricional", cut.Markup);
        Assert.Single(cut.FindAll("p"));
        Assert.Contains("Generado el", cut.Markup);
    }

    [Fact]
    public void El_boton_de_exportar_abre_el_dialogo_de_impresion_y_no_sale_impreso()
    {
        JSInterop.SetupVoid("window.print");
        var cut = Render<BotonExportarPdf>();

        cut.Find("button").Click();

        Assert.Contains(JSInterop.Invocations, invocacion => invocacion.Identifier == "window.print");
        Assert.Contains("no-print", cut.Find("button").ClassName);
    }
    [Fact]
    public void El_css_de_data_table_desplaza_horizontalmente_y_conserva_la_regla_de_impresion()
    {
        var css = File.ReadAllText(RutaAppCss());

        var bloqueDataTable = BloqueDe(css, ".data-table");

        // El bloque normal de .data-table no puede cortar con overflow: hidden en pantallas estrechas.
        Assert.DoesNotContain("overflow: hidden", bloqueDataTable);
        // Debe declarar el scroll horizontal explícito del contenedor de tabla.
        Assert.Contains("overflow-x: auto", bloqueDataTable);

        // El bloque @media print debe conservar la regla que prevalece al imprimir tablas anchas.
        var bloqueImpresion = BloqueMediaPrint(css);
        Assert.Contains(".table-responsive { overflow: visible !important; }", bloqueImpresion);
    }

    private static string RutaAppCss()
    {
        var directorio = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && directorio is not null; i++)
        {
            var candidato = Path.Combine(directorio.FullName, "src", "Menus.Client", "wwwroot", "css", "app.css");
            if (File.Exists(candidato))
            {
                return candidato;
            }
            directorio = directorio.Parent;
        }
        throw new FileNotFoundException("No se encontro src/Menus.Client/wwwroot/css/app.css subiendo desde el directorio de salida de las pruebas.");
    }

    private static string BloqueDe(string css, string selector)
    {
        var marca = selector + " {";
        var inicio = css.IndexOf(marca, StringComparison.Ordinal);
        Assert.True(inicio >= 0, $"No se encontro el selector '{selector}' en app.css.");
        var fin = css.IndexOf('}', inicio + marca.Length);
        Assert.True(fin >= 0, $"El bloque de '{selector}' no esta cerrado en app.css.");
        return css.Substring(inicio, fin - inicio + 1);
    }

    private static string BloqueMediaPrint(string css)
    {
        var inicio = css.IndexOf("@media print", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "No se encontro el bloque @media print en app.css.");
        var llave = css.IndexOf('{', inicio);
        Assert.True(llave >= 0, "El bloque @media print no tiene llave de apertura.");
        var profundidad = 0;
        var fin = llave;
        for (var i = llave; i < css.Length; i++)
        {
            if (css[i] == '{')
            {
                profundidad++;
            }
            else if (css[i] == '}')
            {
                if (--profundidad == 0)
                {
                    fin = i;
                    break;
                }
            }
        }
        Assert.True(profundidad == 0, "El bloque @media print no esta cerrado.");
        return css.Substring(inicio, fin - inicio + 1);
    }
}
