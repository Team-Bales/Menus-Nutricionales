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
}
