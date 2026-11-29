using Bunit;
using Menus.Client.Reportes;

namespace Menus.Client.Tests.Shared;

/// <summary>Pruebas de los gráficos SVG de los reportes (#91).</summary>
public sealed class GraficosTests : BunitContext
{
    [Fact]
    public void El_grafico_de_barras_dibuja_una_barra_por_dato_con_su_etiqueta_y_su_valor()
    {
        var cut = Render<GraficoDeBarras>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Usos")
            .Add(grafico => grafico.Sufijo, " menús")
            .Add(grafico => grafico.Datos, new List<BarraDeGrafico>
            {
                new("Avena", 3),
                new("Trigo", 1),
            }));

        Assert.Equal(2, cut.FindAll("rect").Count);
        Assert.Contains("Avena", cut.Markup);
        Assert.Contains("Trigo", cut.Markup);
        Assert.Contains("3 menús", cut.Markup);
    }

    [Fact]
    public void El_grafico_de_barras_resume_los_datos_que_no_entran()
    {
        var cut = Render<GraficoDeBarras>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Usos")
            .Add(grafico => grafico.Maximo, 2)
            .Add(grafico => grafico.Datos, new List<BarraDeGrafico>
            {
                new("Uno", 3),
                new("Dos", 2),
                new("Tres", 1),
            }));

        Assert.Equal(2, cut.FindAll("rect").Count);
        Assert.Contains("Se muestran los 2 primeros de 3.", cut.Markup);
    }

    [Fact]
    public void Un_grafico_sin_datos_muestra_el_estado_vacio()
    {
        var cut = Render<GraficoDeBarras>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Usos")
            .Add(grafico => grafico.Datos, new List<BarraDeGrafico>()));

        Assert.Contains("No hay datos para graficar.", cut.Markup);
    }

    [Fact]
    public void La_torta_dibuja_las_porciones_con_su_porcentaje_y_su_leyenda()
    {
        var cut = Render<GraficoTorta>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Dictámenes")
            .Add(grafico => grafico.Datos, new List<PorcionDeGrafico>
            {
                new("Aprobados", 3),
                new("Rechazados", 1),
            }));

        Assert.Equal(2, cut.FindAll("circle").Count);
        Assert.Contains("Aprobados", cut.Markup);
        Assert.Contains("Rechazados", cut.Markup);
        Assert.Contains("75%", cut.Markup);
        Assert.Contains("25%", cut.Markup);
    }

    [Fact]
    public void La_torta_ignora_las_porciones_sin_valor()
    {
        var cut = Render<GraficoTorta>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Dictámenes")
            .Add(grafico => grafico.Datos, new List<PorcionDeGrafico>
            {
                new("Aprobados", 1),
                new("Rechazados", 0),
            }));

        Assert.Single(cut.FindAll("circle"));
        Assert.Contains("100%", cut.Markup);
    }
}
