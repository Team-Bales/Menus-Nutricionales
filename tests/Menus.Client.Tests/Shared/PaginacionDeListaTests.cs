using Bunit;
using Menus.Client.Shared;
using Microsoft.AspNetCore.Components;

namespace Menus.Client.Tests.Shared;

/// <summary>Pruebas del pie compartido de las listas paginadas (#519).</summary>
public sealed class PaginacionDeListaTests : BunitContext
{
    [Fact]
    public void Muestra_el_total_y_la_pagina_actual_sobre_el_total_de_paginas()
    {
        var cut = Render<PaginacionDeLista>(p => p
            .Add(c => c.Total, 25)
            .Add(c => c.PaginaActual, 2)
            .Add(c => c.Tamano, 10));

        Assert.Contains("25 resultado(s)", cut.Markup);
        Assert.Contains("Página 2 de 3", cut.Markup);
    }

    [Fact]
    public void Sin_resultados_muestra_la_pagina_uno_de_uno()
    {
        var cut = Render<PaginacionDeLista>(p => p
            .Add(c => c.Total, 0)
            .Add(c => c.PaginaActual, 1)
            .Add(c => c.Tamano, 10));

        Assert.Contains("Página 1 de 1", cut.Markup);
    }

    [Fact]
    public void Con_tamano_invalido_no_divide_por_cero_y_muestra_una_sola_pagina()
    {
        var cut = Render<PaginacionDeLista>(p => p
            .Add(c => c.Total, 25)
            .Add(c => c.PaginaActual, 1)
            .Add(c => c.Tamano, 0));

        Assert.Contains("Página 1 de 1", cut.Markup);
    }

    [Fact]
    public void Deshabilita_anterior_en_la_primera_pagina_y_siguiente_en_la_ultima()
    {
        var primera = Render<PaginacionDeLista>(p => p
            .Add(c => c.Total, 25)
            .Add(c => c.PaginaActual, 1)
            .Add(c => c.Tamano, 10));
        Assert.True(primera.FindAll("button").Single(b => b.TextContent == "Anterior").HasAttribute("disabled"));
        Assert.False(primera.FindAll("button").Single(b => b.TextContent == "Siguiente").HasAttribute("disabled"));

        var ultima = Render<PaginacionDeLista>(p => p
            .Add(c => c.Total, 25)
            .Add(c => c.PaginaActual, 3)
            .Add(c => c.Tamano, 10));
        Assert.False(ultima.FindAll("button").Single(b => b.TextContent == "Anterior").HasAttribute("disabled"));
        Assert.True(ultima.FindAll("button").Single(b => b.TextContent == "Siguiente").HasAttribute("disabled"));
    }

    [Fact]
    public void Ocupada_deshabilita_los_dos_botones()
    {
        var cut = Render<PaginacionDeLista>(p => p
            .Add(c => c.Total, 25)
            .Add(c => c.PaginaActual, 2)
            .Add(c => c.Tamano, 10)
            .Add(c => c.Ocupada, true));

        Assert.All(cut.FindAll("button"), b => Assert.True(b.HasAttribute("disabled")));
    }

    [Fact]
    public void Un_total_negativo_no_deja_paginas_negativas()
    {
        var cut = Render<PaginacionDeLista>(p => p
            .Add(c => c.Total, -5)
            .Add(c => c.PaginaActual, 1)
            .Add(c => c.Tamano, 10));

        Assert.Contains("Página 1 de 1", cut.Markup);
    }

    [Fact]
    public void Avisa_al_pulsar_anterior_y_siguiente()
    {
        var pulsaciones = new List<string>();
        var cut = Render<PaginacionDeLista>(p => p
            .Add(c => c.Total, 25)
            .Add(c => c.PaginaActual, 2)
            .Add(c => c.Tamano, 10)
            .Add(c => c.Anterior, EventCallback.Factory.Create(this, () => pulsaciones.Add("anterior")))
            .Add(c => c.Siguiente, EventCallback.Factory.Create(this, () => pulsaciones.Add("siguiente"))));

        cut.FindAll("button").Single(b => b.TextContent == "Anterior").Click();
        cut.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();

        Assert.Equal(["anterior", "siguiente"], pulsaciones);
    }
}
