using Bunit;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>El nutricionista ve las dietas, pero no puede darlas de alta (#425): solo el Admin.</summary>
public sealed class CatalogoDietasNutricionistaTests : BunitContext
{
    [Fact]
    public void Un_nutricionista_no_ve_el_enlace_a_nueva_dieta()
    {
        AddAuthorization().SetAuthorized("nutri@centro.test").SetRoles(RolesDeUsuario.Nutricionista);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<CatalogoDietas>();

        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        Assert.Empty(cut.FindAll("a[href=\"catalogo/dietas/nueva\"]"));
    }
}
