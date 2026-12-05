using System.Text.Json.Nodes;
using Bunit;
using Menus.Client.Catalogo;
using Menus.Client.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Shared;

/// <summary>Pruebas de <see cref="EditorJsonBloque"/>: editor de bloques JSON libres (issue #394).</summary>
public sealed class EditorJsonBloqueTests : BunitContext
{
    private static Dictionary<string, string> ValoresIniciales() =>
        new() { ["energia"] = "200", ["proteinas"] = "10" };

    [Fact]
    public void Muestra_titulo_y_filas_de_valores()
    {
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales()));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Macronutrientes", cut.Markup);
            Assert.Contains("energia", cut.Markup);
            Assert.Contains("200", cut.Markup);
            Assert.Contains("proteinas", cut.Markup);
            Assert.Contains("10", cut.Markup);
        });
    }

    [Fact]
    public void Agregar_fila_nueva_con_clave_valida()
    {
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales()));

        var nuevaClave = cut.Find("input[placeholder='Nueva clave']");
        nuevaClave.Change("fibra");
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar fila").Click();

        cut.WaitForAssertion(() => Assert.Contains("fibra", cut.Markup));
    }

    [Fact]
    public void Agregar_fila_con_clave_vacia_o_duplicada_no_la_agrega()
    {
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales()));

        var nuevaClave = cut.Find("input[placeholder='Nueva clave']");
        var agregarFila = cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar fila");

        nuevaClave.Change("");
        agregarFila.Click();
        cut.WaitForAssertion(() => Assert.DoesNotContain("fibra", cut.Markup));

        nuevaClave.Change("energia");
        agregarFila.Click();
        cut.WaitForAssertion(() => Assert.Contains("energia", cut.Markup));
    }

    [Fact]
    public void Quitar_fila_elimina_la_clave()
    {
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales()));

        cut.FindAll("button.btn-outline-danger")[0].Click();
        cut.WaitForAssertion(() => Assert.DoesNotContain("energia", cut.Markup));
    }

    [Fact]
    public void Renombrar_clave_a_valor_valido_la_cambia()
    {
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales()));

        var claveInput = cut.FindAll("input[type='text']")
            .First(i => i.GetAttribute("value") == "energia");
        claveInput.Change("energia_kcal");

        cut.WaitForAssertion(() => Assert.Contains("energia_kcal", cut.Markup));
        Assert.DoesNotContain(">energía<", cut.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(">energia<", cut.Markup);
    }

    [Fact]
    public void Renombrar_clave_a_vacio_no_la_cambia()
    {
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales()));

        var energiaInput = cut.FindAll("input[type='text']")
            .First(i => i.GetAttribute("value") == "energia");
        energiaInput.Change("");

        cut.WaitForAssertion(() => Assert.Contains("energia", cut.Markup));
    }

    [Fact]
    public void Renombrar_clave_a_duplicada_no_la_cambia()
    {
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales()));

        var proteinasInput = cut.FindAll("input[type='text']")
            .First(i => i.GetAttribute("value") == "proteinas");
        proteinasInput.Change("energia");

        cut.WaitForAssertion(() => Assert.Contains("proteinas", cut.Markup));
    }

    [Fact]
    public void Escribir_valor_json_actualiza_el_area_de_texto()
    {
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales()));

        var textarea = cut.FindAll("textarea")[0];
        textarea.Input("250");

        cut.WaitForAssertion(() => Assert.Contains("250", cut.Markup));
    }

    [Fact]
    public void Renombrar_clave_a_la_misma_clave_no_la_cambia()
    {
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales()));

        var energiaInput = cut.FindAll("input[type='text']")
            .First(i => i.GetAttribute("value") == "energia");
        energiaInput.Change("energia");

        cut.WaitForAssertion(() => Assert.Contains("energia", cut.Markup));
    }

    [Fact]
    public void Muestra_error_de_validacion_por_clave()
    {
        var errores = new Dictionary<string, string> { ["energia"] = "No es JSON válido." };
        var cut = Render<EditorJsonBloque>(ps => ps
            .Add(p => p.Titulo, "Macronutrientes")
            .Add(p => p.Valores, ValoresIniciales())
            .Add(p => p.Errores, errores));

        cut.WaitForAssertion(() => Assert.Contains("No es JSON válido", cut.Markup));
    }
}
