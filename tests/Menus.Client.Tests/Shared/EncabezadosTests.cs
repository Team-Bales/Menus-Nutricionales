using Bunit;
using Menus.Client.Reportes;
using Microsoft.AspNetCore.Components;

namespace Menus.Client.Tests.Shared;

/// <summary>Pruebas de la cabecera ordenable y de la cabecera de impresión de los reportes (#91).</summary>
public sealed class EncabezadosTests : BunitContext
{
    [Fact]
    public void La_cabecera_activa_indica_el_orden_ascendente()
    {
        var cut = Render<EncabezadoOrdenable>(parametros => parametros
            .Add(cabecera => cabecera.Titulo, "Dieta")
            .Add(cabecera => cabecera.Columna, "dieta")
            .Add(cabecera => cabecera.Orden, new OrdenDeReporte("dieta", "asc")));

        Assert.Equal("ascending", cut.Find("th").GetAttribute("aria-sort"));
        Assert.Contains("▲", cut.Markup);
    }

    [Fact]
    public void La_cabecera_activa_indica_el_orden_descendente()
    {
        var cut = Render<EncabezadoOrdenable>(parametros => parametros
            .Add(cabecera => cabecera.Titulo, "Dieta")
            .Add(cabecera => cabecera.Columna, "dieta")
            .Add(cabecera => cabecera.Orden, new OrdenDeReporte("dieta", "desc")));

        Assert.Equal("descending", cut.Find("th").GetAttribute("aria-sort"));
        Assert.Contains("▼", cut.Markup);
    }

    [Fact]
    public void Una_cabecera_inactiva_no_indica_orden()
    {
        var cut = Render<EncabezadoOrdenable>(parametros => parametros
            .Add(cabecera => cabecera.Titulo, "Dieta")
            .Add(cabecera => cabecera.Columna, "dieta")
            .Add(cabecera => cabecera.Orden, new OrdenDeReporte("items", "asc")));

        Assert.Equal("none", cut.Find("th").GetAttribute("aria-sort"));
        Assert.Contains("↕", cut.Markup);
    }

    [Fact]
    public void Pulsar_la_cabecera_avisa_de_la_columna()
    {
        string? pulsada = null;
        var cut = Render<EncabezadoOrdenable>(parametros => parametros
            .Add(cabecera => cabecera.Titulo, "Dieta")
            .Add(cabecera => cabecera.Columna, "dieta")
            .Add(cabecera => cabecera.Orden, new OrdenDeReporte())
            .Add(cabecera => cabecera.OnOrdenar, EventCallback.Factory.Create<string>(this, columna => pulsada = columna)));

        cut.Find("button").Click();

        Assert.Equal("dieta", pulsada);
    }

    [Fact]
    public void La_cabecera_de_impresion_muestra_el_titulo_el_subtitulo_y_la_fecha()
    {
        var cut = Render<EncabezadoDeImpresion>(parametros => parametros
            .Add(cabecera => cabecera.Titulo, "Menús automáticos")
            .Add(cabecera => cabecera.Subtitulo, "Menús generados para una dieta."));

        Assert.Contains("Menús automáticos", cut.Markup);
        Assert.Contains("Menús generados para una dieta.", cut.Markup);
        Assert.Contains("Generado el", cut.Markup);
        Assert.Equal(2, cut.FindAll("p").Count);
    }

    [Fact]
    public void La_cabecera_de_impresion_sin_subtitulo_solo_muestra_la_fecha()
    {
        var cut = Render<EncabezadoDeImpresion>(parametros => parametros
            .Add(cabecera => cabecera.Titulo, "Menús automáticos"));

        Assert.Contains("Menús automáticos", cut.Markup);
        Assert.Single(cut.FindAll("p"));
        Assert.Contains("Generado el", cut.Markup);
    }
}
