using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de la navegación entre páginas de las listas (#519).</summary>
public sealed class NavegacionDeListasTests : BunitContext
{
    [Fact]
    public void Alimentos_muestra_la_pagina_y_conserva_la_tabla_mientras_carga()
    {
        ComoNutricionista();
        var api = new CatalogoApiFalsa { TotalAlimentos = 25 };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarAlimentos = new TaskCompletionSource();
        cut.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();

        Assert.Contains("Avena", cut.Markup);
        Assert.DoesNotContain("Cargando alimentos", cut.Markup);
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarAlimentos.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("Página 2 de 3", cut.Markup));
    }

    [Fact]
    public void Platos_muestra_la_pagina_y_conserva_la_tabla_mientras_carga()
    {
        ComoNutricionista();
        var api = new CatalogoApiFalsa { TotalPlatos = 25 };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarPlatos = new TaskCompletionSource();
        cut.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();

        Assert.Contains("Avena con leche", cut.Markup);
        Assert.DoesNotContain("Cargando platos", cut.Markup);
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarPlatos.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("Página 2 de 3", cut.Markup));
    }

    [Fact]
    public void Dietas_muestra_la_pagina_y_conserva_la_tabla_mientras_carga()
    {
        ComoAdmin();
        var api = new CatalogoApiFalsa { TotalDietas = 25 };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoDietas>();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarDietas = new TaskCompletionSource();
        cut.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();

        Assert.Contains("Dieta basal", cut.Markup);
        Assert.DoesNotContain("Cargando dietas", cut.Markup);
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarDietas.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("Página 2 de 3", cut.Markup));
    }

    [Fact]
    public void Pacientes_muestra_la_pagina_y_conserva_la_tabla_mientras_carga()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa { TotalPacientes = 25 };
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<Pacientes>();
        cut.WaitForAssertion(() => Assert.Contains("Yudivián Almeida", cut.Markup));
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarPacientes = new TaskCompletionSource();
        cut.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();

        Assert.Contains("Yudivián Almeida", cut.Markup);
        Assert.DoesNotContain("Cargando pacientes", cut.Markup);
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarPacientes.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("Página 2 de 3", cut.Markup));
    }

    [Fact]
    public void Nutricionistas_muestra_la_pagina_y_conserva_la_tabla_mientras_carga()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa { TotalNutricionistas = 25 };
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<Nutricionistas>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarNutricionistas = new TaskCompletionSource();
        cut.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();

        Assert.Contains("Ana Pérez", cut.Markup);
        Assert.DoesNotContain("Cargando nutricionistas", cut.Markup);
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListarNutricionistas.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("Página 2 de 3", cut.Markup));
    }

    [Fact]
    public void Menus_muestra_la_pagina_y_conserva_la_tabla_mientras_carga()
    {
        ComoNutricionista();
        var api = new MenusApiFalsa { Total = 25 };
        ServiciosDeMenus(api);

        var cut = Render<GeneracionDeMenus>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListar = new TaskCompletionSource();
        cut.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();

        Assert.Contains("Ana Pérez", cut.Markup);
        Assert.DoesNotContain("Cargando menús", cut.Markup);
        Assert.Contains("Página 1 de 3", cut.Markup);

        api.PausaAlListar.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("Página 2 de 3", cut.Markup));
    }

    [Fact]
    public void En_menus_la_lista_generada_aparece_antes_del_catalogo_manual()
    {
        ComoNutricionista();
        ServiciosDeMenus(new MenusApiFalsa());

        var cut = Render<GeneracionDeMenus>();
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Menús generados", cut.Markup);
            Assert.Contains("Confección manual de menú", cut.Markup);
        });

        var indiceLista = cut.Markup.IndexOf("Menús generados", StringComparison.Ordinal);
        var indiceManual = cut.Markup.IndexOf("Confección manual de menú", StringComparison.Ordinal);

        Assert.True(indiceLista < indiceManual,
            "La lista de menús generados debe alcanzarse antes que el catálogo de la confección manual.");
    }

    private void ComoAdmin()
        => AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);

    private void ComoNutricionista()
        => AddAuthorization().SetAuthorized("nutri@centro.test")
            .SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims(new Claim("entidad_id", AdministracionApiFalsa.NutricionistaId.ToString()));

    private void ServiciosDeMenus(MenusApiFalsa menus)
    {
        Services.AddSingleton<IMenusApi>(menus);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa());
    }
}
