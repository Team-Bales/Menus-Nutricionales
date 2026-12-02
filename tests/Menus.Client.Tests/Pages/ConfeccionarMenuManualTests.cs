using System.Security.Claims;
using Bunit;
using Menus.Client.GestionDeMenus;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas del componente reutilizable de confección manual de menús (#393).</summary>
public sealed class ConfeccionarMenuManualTests : BunitContext
{
    private void Servicios(IAdministracionApi administracion, ICatalogoApi catalogo, IMenusApi api)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Role, RolesDeUsuario.Nutricionista),
            new("entidad_id", AdministracionApiFalsa.NutricionistaId.ToString()),
        };
        var usuario = new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba"));
        Services.AddSingleton<AuthenticationStateProvider>(new EstadoDeAutenticacionFalso(usuario));
        Services.AddSingleton(administracion);
        Services.AddSingleton(catalogo);
        Services.AddSingleton(api);
    }

    [Fact]
    public void Muestra_las_dietas_autorizadas_y_el_catalogo_de_items()
    {
        var api = new MenusApiFalsa();
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
    }

    [Fact]
    public void Agregar_un_item_lo_pone_en_lista_de_elegidos_y_confeccionar_llama_a_la_api()
    {
        var api = new MenusApiFalsa();
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        var agregar = cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar");
        agregar.Click();

        cut.WaitForAssertion(() => cut.FindAll("button").Any(b => b.TextContent.Trim() == "Confeccionar menú"));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Confeccionar menú").Click();

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));
        Assert.Contains(CatalogoApiFalsa.AlimentoId, api.UltimaConfeccion!.Value.ItemIds);
        Assert.Equal(CatalogoApiFalsa.DietaId, api.UltimaConfeccion.Value.DietaId);
    }

    [Fact]
    public void Muestra_las_advertencias_devueltas_por_la_api()
    {
        var api = new MenusApiFalsa { AdvertenciasConfeccion = ["El grupo de Manzana está prohibido."] };
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Confeccionar menú").Click();

        cut.WaitForAssertion(() => Assert.Contains("El grupo de Manzana está prohibido.", cut.Markup));
    }

    private sealed class EstadoDeAutenticacionFalso(ClaimsPrincipal usuario) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(usuario));
    }
}
