using System.Security.Claims;
using System.Text.Json.Nodes;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Catalogo;
using Menus.Client.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using FichaComponent = Menus.Client.Shared.FichaNutricional;
using FichaRecord = Menus.Client.Catalogo.FichaNutricional;

namespace Menus.Client.Tests.Pages;

/// <summary>Ajustes de la ficha nutricional posteriores a la revisión de la PR #457 (issue #394).</summary>
public sealed class FichaNutricionalAjustesTests : BunitContext
{
    private static readonly Guid Descriptor = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static FichaRecord Ficha(JsonObject? macros = null)
        => new(CatalogoApiFalsa.AlimentoId, new PorcionReferencia(100, "g"), macros, null, ["gluten"], null, null);

    private IRenderedComponent<FichaComponent> Editar(CatalogoApiFalsa api)
    {
        Services.AddSingleton<ICatalogoApi>(api);
        AddAuthorization().SetAuthorized("nutricionista@centro.test").SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims([new Claim("entidad_id", Descriptor.ToString())]);

        var cut = Render<FichaComponent>(ps => ps
            .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
            .Add(p => p.Clase, ClaseDeItem.Alimento)
            .Add(p => p.NutricionistaId, Descriptor));

        cut.WaitForElement("button.btn-outline-primary").Click();
        cut.WaitForElement("#guardar-ficha");
        return cut;
    }

    private static FichaRecord Guardar(IRenderedComponent<FichaComponent> cut, CatalogoApiFalsa api)
    {
        cut.Find("#guardar-ficha").Click();
        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaFichaAlimentoGuardada));
        return api.UltimaFichaAlimentoGuardada!.Value.Ficha;
    }

    private static AngleSharp.Dom.IElement Clave(IRenderedComponent<FichaComponent> cut, string clave)
        => cut.FindAll("input[type='text']").Single(i => i.GetAttribute("value") == clave);

    [Fact]
    public void Un_bloque_vacio_se_guarda_vacio_y_no_nulo()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(macros: []) };

        var guardada = Guardar(Editar(api), api);

        Assert.NotNull(guardada.Macronutrientes);
        Assert.Empty(guardada.Macronutrientes);
        Assert.Null(guardada.Micronutrientes);
    }

    [Fact]
    public void Quitar_todas_las_filas_de_un_bloque_lo_guarda_vacio()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(macros: new JsonObject { ["energia"] = 200 }) };
        var cut = Editar(api);

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Quitar").Click();
        var guardada = Guardar(cut, api);

        Assert.NotNull(guardada.Macronutrientes);
        Assert.Empty(guardada.Macronutrientes);
    }

    [Fact]
    public void Una_ficha_nueva_sin_tocar_nada_se_guarda_con_los_bloques_nulos()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = null };

        var guardada = Guardar(Editar(api), api);

        Assert.Null(guardada.Macronutrientes);
        Assert.Null(guardada.Alergenos);
        Assert.Null(guardada.PorcionReferencia);
    }

    [Fact]
    public void Un_valor_nulo_de_un_bloque_se_edita_y_se_conserva()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(macros: new JsonObject { ["fibra"] = null }) };
        var cut = Editar(api);

        Assert.Equal("null", cut.Find("textarea").GetAttribute("value"));
        var guardada = Guardar(cut, api);

        Assert.True(guardada.Macronutrientes!.ContainsKey("fibra"));
        Assert.Null(guardada.Macronutrientes["fibra"]);
    }

    [Theory]
    [InlineData("energia", "Ya existe la clave «energia».")]
    [InlineData("  ", "La clave no puede quedar vacía.")]
    public void Renombrar_una_clave_a_un_valor_no_admitido_lo_avisa(string nueva, string aviso)
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(macros: new JsonObject { ["energia"] = 200, ["proteinas"] = 10 }) };
        var cut = Editar(api);

        Clave(cut, "proteinas").Change(nueva);

        Assert.Contains(aviso, cut.Find("[role='alert']").TextContent);
        Assert.NotNull(Clave(cut, "proteinas"));
    }

    [Fact]
    public void El_aviso_de_la_clave_desaparece_al_renombrar_bien()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(macros: new JsonObject { ["energia"] = 200, ["proteinas"] = 10 }) };
        var cut = Editar(api);
        Clave(cut, "proteinas").Change("energia");

        Clave(cut, "proteinas").Change("fibra");

        Assert.Empty(cut.FindAll("[role='alert']"));
        Assert.NotNull(Clave(cut, "fibra"));
    }

    [Fact]
    public void Mientras_guarda_no_se_puede_guardar_de_nuevo_ni_cancelar()
    {
        var pausa = new TaskCompletionSource();
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(), PausaAlGuardarFicha = pausa };
        var cut = Editar(api);

        cut.Find("#guardar-ficha").Click();
        cut.Find("#guardar-ficha").Click();

        Assert.Equal(1, api.GuardadosDeFicha);
        Assert.True(cut.Find("#guardar-ficha").HasAttribute("disabled"));
        Assert.True(cut.Find("#cancelar-ficha").HasAttribute("disabled"));

        pausa.SetResult();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#guardar-ficha")));
    }

    [Fact]
    public void Si_el_guardado_falla_se_puede_reintentar()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(), ErrorAlGuardarFichaAlimento = ErrorDePrueba.Conflicto("No se guardó.") };
        var cut = Editar(api);

        cut.Find("#guardar-ficha").Click();

        cut.WaitForAssertion(() => Assert.Contains("No se guardó.", cut.Markup));
        Assert.False(cut.Find("#guardar-ficha").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(0, "lactosa")]
    [InlineData(1, "gluten")]
    public void El_boton_de_un_alergeno_quita_ese_alergeno(int boton, string queda)
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha() with { Alergenos = ["gluten", "lactosa"] } };
        var cut = Editar(api);

        cut.FindAll("button[aria-label='Quitar alérgeno']")[boton].Click();
        var guardada = Guardar(cut, api);

        Assert.Equal([queda], guardada.Alergenos!);
    }

    [Fact]
    public void Un_solo_Enter_agrega_el_alergeno_escrito()
    {
        // En el navegador, escribir dispara «input» y el Enter llega como «keypress» sin un «change» antes (#518).
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha() };
        var cut = Editar(api);

        cut.Find("input[placeholder='Nuevo alérgeno']").Input("lactosa");
        cut.Find("input[placeholder='Nuevo alérgeno']").KeyPress(new KeyboardEventArgs { Key = "Enter" });
        var guardada = Guardar(cut, api);

        Assert.Equal(["gluten", "lactosa"], guardada.Alergenos!);
    }

    [Fact]
    public void Una_tecla_distinta_de_Enter_no_agrega_el_alergeno()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha() };
        var cut = Editar(api);

        cut.Find("input[placeholder='Nuevo alérgeno']").Input("lactosa");
        cut.Find("input[placeholder='Nuevo alérgeno']").KeyPress(new KeyboardEventArgs { Key = "a" });
        var guardada = Guardar(cut, api);

        Assert.Equal(["gluten"], guardada.Alergenos!);
    }

    [Theory]
    [InlineData("energia", "Ya existe la clave «energia».")]
    [InlineData("  ", "La clave no puede quedar vacía.")]
    public void Agregar_una_fila_con_una_clave_no_admitida_lo_avisa(string nueva, string aviso)
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(macros: new JsonObject { ["energia"] = 200 }) };
        var cut = Editar(api);

        cut.FindAll("input[placeholder='Nueva clave']")[0].Change(nueva);
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar fila").Click();

        Assert.Contains(aviso, cut.Find("[role='alert']").TextContent);
        Assert.Single(cut.FindAll("textarea"));
    }

    [Fact]
    public void Agregar_una_fila_sin_haber_escrito_la_clave_lo_avisa()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(macros: new JsonObject { ["energia"] = 200 }) };
        var cut = Editar(api);

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar fila").Click();

        Assert.Contains("La clave no puede quedar vacía.", cut.Find("[role='alert']").TextContent);
        Assert.Single(cut.FindAll("textarea"));
    }

    [Fact]
    public void Un_alergeno_repetido_se_muestra_una_vez_y_se_quita_entero()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha() with { Alergenos = ["gluten", "lactosa", "gluten"] } };
        var cut = Editar(api);

        Assert.Equal(2, cut.FindAll("button[aria-label='Quitar alérgeno']").Count);
        cut.FindAll("button[aria-label='Quitar alérgeno']")[0].Click();
        var guardada = Guardar(cut, api);

        Assert.Equal(["lactosa"], guardada.Alergenos!);
    }

    [Fact]
    public void Una_clave_que_llega_sin_valor_se_trata_como_vacia()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(macros: new JsonObject { ["energia"] = 200 }) };
        var cut = Editar(api);

        Clave(cut, "energia").Change((string?)null);

        Assert.Contains("La clave no puede quedar vacía.", cut.Find("[role='alert']").TextContent);
        Assert.NotNull(Clave(cut, "energia"));
    }

    [Fact]
    public void Un_valor_que_llega_sin_contenido_no_rompe_la_edicion()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = Ficha(macros: new JsonObject { ["energia"] = 200 }) };
        var cut = Editar(api);

        cut.Find("textarea").Input((string?)null);

        Assert.Equal(string.Empty, cut.Find("textarea").GetAttribute("value") ?? string.Empty);
    }
}
