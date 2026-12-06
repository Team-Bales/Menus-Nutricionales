using System.Globalization;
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
        Assert.Contains("75 %", cut.Markup);
        Assert.Contains("25 %", cut.Markup);
    }

    [Fact]
    public void El_grafico_de_barras_escribe_los_decimales_en_es_ES_con_cualquier_idioma_del_navegador()
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");

            var cut = Render<GraficoDeBarras>(parametros => parametros
                .Add(grafico => grafico.Titulo, "Aceptación")
                .Add(grafico => grafico.Sufijo, " %")
                .Add(grafico => grafico.Datos, new List<BarraDeGrafico> { new("Avena", 55.5) }));

            Assert.Contains("55,5 %", cut.Markup);
            Assert.DoesNotContain("55.5", cut.Markup);
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }

    [Fact]
    public void La_torta_escribe_los_decimales_en_es_ES_con_cualquier_idioma_del_navegador()
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");

            var cut = Render<GraficoTorta>(parametros => parametros
                .Add(grafico => grafico.Titulo, "Dictámenes")
                .Add(grafico => grafico.Datos, new List<PorcionDeGrafico>
                {
                    new("Aprobados", 111),
                    new("Rechazados", 89),
                }));

            Assert.Contains("55,5 %", cut.Markup);
            Assert.Contains("44,5 %", cut.Markup);
            Assert.DoesNotContain("55.5%", cut.Markup);
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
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
        Assert.Contains("100 %", cut.Markup);
    }

    [Fact]
    public void El_grafico_de_barras_recorta_las_etiquetas_largas()
    {
        var cut = Render<GraficoDeBarras>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Usos")
            .Add(grafico => grafico.Datos, new List<BarraDeGrafico>
            {
                new("Alimento con un nombre demasiado largo", 3),
            }));

        var etiqueta = cut.Find("text.grafico-etiqueta").TextContent;

        Assert.EndsWith("…", etiqueta);
        Assert.Equal(26, etiqueta.Length);
    }

    [Fact]
    public void El_grafico_de_barras_siempre_dibuja_al_menos_una_con_maximo_cero()
    {
        var cut = Render<GraficoDeBarras>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Usos")
            .Add(grafico => grafico.Maximo, 0)
            .Add(grafico => grafico.Datos, new List<BarraDeGrafico>
            {
                new("Uno", 3),
                new("Dos", 2),
            }));

        Assert.Single(cut.FindAll("rect"));
        Assert.Contains("Se muestran los 1 primeros de 2.", cut.Markup);
    }

    [Fact]
    public void Un_valor_negativo_no_dibuja_ancho()
    {
        var cut = Render<GraficoDeBarras>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Usos")
            .Add(grafico => grafico.Datos, new List<BarraDeGrafico>
            {
                new("Negativo", -5),
            }));

        Assert.Equal("0", cut.Find("rect").GetAttribute("width"));
    }

    [Fact]
    public void La_torta_sin_datos_muestra_el_estado_vacio()
    {
        var cut = Render<GraficoTorta>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Dictámenes")
            .Add(grafico => grafico.Datos, new List<PorcionDeGrafico>()));

        Assert.Contains("No hay datos para graficar.", cut.Markup);
    }

    [Fact]
    public void La_torta_con_todo_en_cero_muestra_el_estado_vacio()
    {
        var cut = Render<GraficoTorta>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Dictámenes")
            .Add(grafico => grafico.Datos, new List<PorcionDeGrafico>
            {
                new("Aprobados", 0),
                new("Rechazados", 0),
            }));

        Assert.Contains("No hay datos para graficar.", cut.Markup);
    }

    [Fact]
    public void La_torta_repite_la_paleta_cuando_hay_mas_porciones_que_colores()
    {
        var datos = Enumerable.Range(0, 12).Select(indice => new PorcionDeGrafico($"Porción {indice}", 1)).ToList();
        var cut = Render<GraficoTorta>(parametros => parametros
            .Add(grafico => grafico.Titulo, "Dictámenes")
            .Add(grafico => grafico.Datos, datos));

        Assert.Equal(12, cut.FindAll("circle").Count);
    }
}
