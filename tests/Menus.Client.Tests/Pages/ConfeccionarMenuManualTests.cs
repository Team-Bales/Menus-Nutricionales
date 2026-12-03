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

        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim().StartsWith("Confeccionar")));

        cut.FindAll("button").First(b => b.TextContent.Trim().StartsWith("Confeccionar")).Click();

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));
        Assert.Contains(CatalogoApiFalsa.AlimentoId, api.UltimaConfeccion!.Value.ItemIds);
        Assert.Equal(CatalogoApiFalsa.DietaId, api.UltimaConfeccion.Value.DietaId);
    }

    [Fact]
    public void Muestra_las_advertencias_devueltas_por_la_api()
    {
        var api = new MenusApiFalsa { AdvertenciasConfeccion = ["El grupo de Manzana est\u00e1 prohibido"] };
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar").Click();
        cut.FindAll("button").First(b => b.TextContent.Trim().StartsWith("Confeccionar")).Click();

        cut.WaitForAssertion(() => Assert.Contains("El grupo de Manzana est\u00e1 prohibido", cut.Markup));
    }

    [Fact]
    public void Muestra_error_de_la_api_al_confeccionar()
    {
        var api = new MenusApiFalsa
        {
            ErrorAlConfeccionar = ErrorDePrueba.Conflicto("La dieta no tiene grupos configurados.")
        };
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar").Click();
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim().StartsWith("Confeccionar")));

        cut.FindAll("button").First(b => b.TextContent.Trim().StartsWith("Confeccionar")).Click();

        cut.WaitForAssertion(() => Assert.Contains("La dieta no tiene grupos configurados", cut.Markup));
        Assert.Null(api.UltimaConfeccion);
    }

    [Fact]
    public void Quitar_un_item_lo_saca_de_lista_de_elegidos()
    {
        var api = new MenusApiFalsa();
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ítems elegidos", cut.Markup));

        var quitar = cut.FindAll("button").First(b => b.TextContent.Trim() == "Quitar");
        quitar.Click();

        cut.WaitForAssertion(() => Assert.DoesNotContain(CatalogoApiFalsa.AlimentoId.ToString(), cut.Markup));
        Assert.Null(api.UltimaConfeccion);
    }

    [Fact]
    public void Limpiar_seleccion_quita_todos_los_items()
    {
        var api = new MenusApiFalsa();
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ítems elegidos", cut.Markup));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Limpiar selecci\u00f3n").Click();

        cut.WaitForAssertion(() => Assert.DoesNotContain(CatalogoApiFalsa.AlimentoId.ToString(), cut.Markup));
        Assert.DoesNotContain("Confeccionar men", cut.Markup);
        Assert.Null(api.UltimaConfeccion);
    }

    [Fact]
    public void Buscador_filtra_items_por_nombre()
    {
        var api = new MenusApiFalsa();
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        var buscador = cut.Find("#buscador");
        buscador.Input("ZZZ");

        cut.WaitForAssertion(() => Assert.Contains("No se encontraron \u00edtems", cut.Markup));
        Assert.DoesNotContain("Avena", cut.Markup);
        Assert.DoesNotContain("Avena con leche", cut.Markup);
    }

    [Fact]
    public void Doble_envio_segundo_clic_es_ignorado()
    {
        var api = new MenusApiFalsa();
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar").Click();
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim().StartsWith("Confeccionar")));

        // Primer clic: empieza la confeccion
        var boton = cut.FindAll("button").First(b => b.TextContent.Trim().StartsWith("Confeccionar"));
        boton.Click();
        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));

        // El boton debe estar deshabilitado despues del primer clic
        var botones = cut.FindAll("button").Where(b => b.TextContent.Trim().StartsWith("Confeccionar")).ToList();
        Assert.True(botones.All(b => b.GetAttribute("disabled") is not null));
        Assert.Single(api.UltimaConfeccion!.Value.ItemIds);
    }

    [Fact]
    public void Menu_rechazado_no_indicado_envia_null_a_la_api()
    {
        var api = new MenusApiFalsa();
        var catalogo = new CatalogoApiFalsa();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion, catalogo, api);

        var cut = Render<ConfeccionarMenuManual>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar").Click();
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim().StartsWith("Confeccionar")));

        cut.FindAll("button").First(b => b.TextContent.Trim().StartsWith("Confeccionar")).Click();
        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));
        Assert.Null(api.UltimaConfeccion.Value.MenuRechazadoId);
    }

    private sealed class EstadoDeAutenticacionFalso(ClaimsPrincipal usuario) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(usuario));
    }
}
