using System.Text.Json.Nodes;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de <see cref="DetalleAlimento"/>: muestra el alimento y su ficha nutricional (issue #394).</summary>
public sealed class DetalleAlimentoTests : BunitContext
{
    public DetalleAlimentoTests()
    {
        AddAuthorization().SetAuthorized("nutricionista@centro.test").SetRoles(RolesDeUsuario.Nutricionista);
    }

    [Fact]
    public void Muestra_el_alimento_y_su_ficha_nutricional()
    {
        var api = new CatalogoApiFalsa
        {
            FichaAlimento = new FichaNutricional(
                CatalogoApiFalsa.AlimentoId,
                new PorcionReferencia(100, "g"),
                new JsonObject { ["energia"] = 200, ["proteinas"] = 10 },
                new JsonObject { ["hierro"] = 2 },
                ["gluten"],
                new JsonObject { ["horno"] = 180 },
                null)
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetalleAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));

        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("100 g", cut.Markup);
            Assert.Contains("energia", cut.Markup);
            Assert.Contains("gluten", cut.Markup);
            Assert.Contains("horno", cut.Markup);
        });
    }

    [Fact]
    public void Muestra_el_error_si_falla_al_cargar_el_alimento()
    {
        var api = new CatalogoApiFalsa { ErrorAlCargarAlimento = ErrorDePrueba.Conflicto("No se pudo cargar el alimento.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetalleAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));

        cut.WaitForAssertion(() => Assert.Contains("No se pudo cargar el alimento.", cut.Markup));
    }

    [Fact]
    public void Volver_navega_al_listado_de_alimentos()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<DetalleAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("button.btn-outline-secondary").Click();

        cut.WaitForAssertion(() => Assert.EndsWith("/catalogo/alimentos", nav.Uri));
    }

    [Fact]
    public void El_detalle_del_alimento_pone_su_nombre_en_el_titulo_y_un_guion_si_falta_un_nomenclador()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa { Grupos = [] });

        var cut = Render<DetalleAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));

        cut.WaitForAssertion(() => Assert.Equal("—", cut.Find("tbody tr td").TextContent.Trim()));
        var titulo = Render(cut.FindComponent<PageTitle>().Instance.ChildContent!);
        Assert.Equal("Avena", titulo.Markup.Trim());
    }
}
