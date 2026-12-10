using System.Security.Claims;
using Bunit;
using Menus.Client.Catalogo;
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
    private void Servicios(IAdministracionApi administracion, CatalogoApiFalsa catalogo, IMenusApi api, bool conEntidad = true)
    {
        var claims = new List<Claim> { new(ClaimTypes.Role, RolesDeUsuario.Nutricionista) };
        if (conEntidad)
        {
            claims.Add(new("entidad_id", AdministracionApiFalsa.NutricionistaId.ToString()));
        }

        var usuario = new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba"));
        Services.AddSingleton<AuthenticationStateProvider>(new EstadoDeAutenticacionFalso(usuario));
        Services.AddSingleton(administracion);
        Services.AgregarCatalogo(catalogo);
        Services.AddSingleton(api);
    }

    private static bool EsConfeccionar(AngleSharp.Dom.IElement boton) => boton.TextContent.Trim().StartsWith("Confeccion");

    private static bool EsAgregar(AngleSharp.Dom.IElement boton) => boton.TextContent.Trim() == "Agregar";

    private static bool EsQuitar(AngleSharp.Dom.IElement boton) => boton.TextContent.Trim() == "Quitar";

    private IRenderedComponent<ConfeccionarMenuManual> Montar(
        MenusApiFalsa? api = null,
        CatalogoApiFalsa? catalogo = null,
        AdministracionApiFalsa? administracion = null,
        Guid? menuRechazado = null,
        bool conEntidad = true)
    {
        Servicios(administracion ?? new AdministracionApiFalsa(), catalogo ?? new CatalogoApiFalsa(), api ?? new MenusApiFalsa(), conEntidad);
        var cut = Render<ConfeccionarMenuManual>(p =>
        {
            if (menuRechazado is { } id)
            {
                p.Add(c => c.MenuRechazadoId, id);
            }
        });
        cut.WaitForState(() => !cut.Markup.Contains("Cargando cat"), TimeSpan.FromSeconds(10));
        return cut;
    }

    /// <summary>
    /// Agrega el primer ítem del catálogo. Si la página se repinta entre buscar el botón y pulsarlo, bUnit ignora el
    /// clic sobre el manejador obsoleto y falla con «Sequence contains no matching element». Dentro de
    /// <c>WaitForAssertion</c> la búsqueda y el clic corren en el hilo del renderizador, así que ningún repintado se
    /// cuela entre ambos; solo se pulsa mientras el ítem no aparezca elegido.
    /// </summary>
    private static void AgregarElPrimero(IRenderedComponent<ConfeccionarMenuManual> cut)
    {
        var antes = cut.FindAll("button").Count(EsQuitar);
        cut.WaitForAssertion(() =>
        {
            if (cut.FindAll("button").Count(EsQuitar) == antes)
            {
                cut.FindAll("button").First(EsAgregar).Click();
            }

            Assert.True(cut.FindAll("button").Count(EsQuitar) > antes);
        });
    }

    /// <summary>
    /// Confecciona el menú, esperando a que el botón exista en el render actual antes de pulsarlo; así no se clica
    /// un manejador de una repintada anterior («Sequence contains no matching element»).
    /// </summary>
    private static void Confeccionar(IRenderedComponent<ConfeccionarMenuManual> cut)
    {
        cut.WaitForAssertion(() =>
        {
            var botones = cut.FindAll("button").Where(EsConfeccionar).ToList();
            Assert.NotEmpty(botones);
            botones[0].Click();
        });
    }

    [Fact]
    public void Muestra_las_dietas_autorizadas_y_el_catalogo_de_items()
    {
        var cut = Montar();

        Assert.Contains("Dieta basal", cut.Markup);
        Assert.Contains("Avena", cut.Markup);
        Assert.Contains("Avena con leche", cut.Markup);
    }

    [Fact]
    public void Sin_identificador_de_nutricionista_en_la_sesion_no_ofrece_dietas()
    {
        var administracion = new AdministracionApiFalsa();
        var cut = Montar(administracion: administracion, conEntidad: false);

        Assert.DoesNotContain("Dieta basal", cut.Markup);
        Assert.Null(administracion.NutricionistaConsultado);
    }

    [Fact]
    public void Con_mas_de_cien_platos_ofrece_todos_pidiendo_varias_paginas()
    {
        var catalogo = new CatalogoApiFalsa
        {
            PaginarPlatos = true,
            Platos = [.. Enumerable.Range(1, 230).Select(n =>
                new Plato(Guid.NewGuid(), $"Plato {n:000}", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, Guid.NewGuid(), 1))],
        };
        var cut = Montar(catalogo: catalogo);

        Assert.Contains("Plato 230", cut.Markup);
        Assert.Contains("(231 resultado(s))", cut.Markup);
        Assert.Equal(3, catalogo.UltimaConsultaPlatos!.Value.Page);
    }

    [Fact]
    public void Si_la_ultima_pagina_de_platos_viene_llena_se_pide_una_mas_y_termina()
    {
        var catalogo = new CatalogoApiFalsa
        {
            PaginarPlatos = true,
            Platos = [.. Enumerable.Range(1, 100).Select(n =>
                new Plato(Guid.NewGuid(), $"Plato {n:000}", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, Guid.NewGuid(), 1))],
        };
        var cut = Montar(catalogo: catalogo);

        Assert.Contains("(101 resultado(s))", cut.Markup);
        Assert.Equal(2, catalogo.UltimaConsultaPlatos!.Value.Page);
    }

    [Fact]
    public void Una_dieta_del_parametro_que_no_esta_autorizada_cae_a_la_primera_autorizada()
    {
        Servicios(new AdministracionApiFalsa(), new CatalogoApiFalsa(), new MenusApiFalsa());
        var cut = Render<ConfeccionarMenuManual>(p => p.Add(c => c.DietaId, Guid.NewGuid()));
        cut.WaitForState(() => !cut.Markup.Contains("Cargando cat"), TimeSpan.FromSeconds(10));

        Assert.Equal(CatalogoApiFalsa.DietaId.ToString(), cut.Find("#dieta").GetAttribute("value"));
    }

    [Fact]
    public void Agregar_un_item_lo_pone_en_la_lista_de_elegidos_y_confeccionar_llama_a_la_api()
    {
        var api = new MenusApiFalsa();
        var cut = Montar(api);

        AgregarElPrimero(cut);
        Assert.Contains("Ítems elegidos (1)", cut.Markup);
        Confeccionar(cut);

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));
        Assert.Equal([CatalogoApiFalsa.AlimentoId], api.UltimaConfeccion!.Value.ItemIds);
        Assert.Equal(CatalogoApiFalsa.DietaId, api.UltimaConfeccion.Value.DietaId);
    }

    [Fact]
    public void Tras_el_exito_avisa_y_limpia_la_seleccion_para_no_crear_un_duplicado()
    {
        var api = new MenusApiFalsa();
        var cut = Montar(api);
        AgregarElPrimero(cut);

        Confeccionar(cut);

        cut.WaitForAssertion(() => Assert.Contains("Menú creado correctamente", cut.Markup));
        Assert.Contains("No hay ítems elegidos", cut.Markup);
        Assert.DoesNotContain(cut.FindAll("button"), EsConfeccionar);
        Assert.Equal(1, api.Confecciones);
    }

    [Fact]
    public void Muestra_las_advertencias_devueltas_por_la_api()
    {
        var api = new MenusApiFalsa { AdvertenciasConfeccion = ["El grupo de Manzana est\u00e1 prohibido"] };
        var cut = Montar(api);
        AgregarElPrimero(cut);

        Confeccionar(cut);

        cut.WaitForAssertion(() => Assert.Contains("El grupo de Manzana est\u00e1 prohibido", cut.Markup));
    }

    [Fact]
    public void Muestra_el_error_de_la_api_al_confeccionar_y_conserva_la_seleccion()
    {
        var api = new MenusApiFalsa { ErrorAlConfeccionar = ErrorDePrueba.Conflicto("La dieta no tiene grupos configurados.") };
        var cut = Montar(api);
        AgregarElPrimero(cut);

        Confeccionar(cut);

        cut.WaitForAssertion(() => Assert.Contains("La dieta no tiene grupos configurados", cut.Markup));
        Assert.Null(api.UltimaConfeccion);
        Assert.Contains("Ítems elegidos (1)", cut.Markup);
    }

    [Fact]
    public void Muestra_el_aviso_de_conexion_si_no_hay_servidor_al_confeccionar()
    {
        var api = new MenusApiFalsa { ErrorAlConfeccionar = new HttpRequestException("sin red") };
        var cut = Montar(api);
        AgregarElPrimero(cut);

        Confeccionar(cut);

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Quitar_desde_la_lista_de_elegidos_saca_el_item()
    {
        var cut = Montar();
        AgregarElPrimero(cut);
        Assert.Equal(2, cut.FindAll("button").Count(EsQuitar));

        // El último «Quitar» es el de la lista de elegidos; el primero, el del catálogo.
        cut.FindAll("button").Last(EsQuitar).Click();

        Assert.Contains("No hay ítems elegidos", cut.Markup);
        Assert.DoesNotContain(cut.FindAll("button"), EsQuitar);
    }

    [Fact]
    public void Quitar_desde_el_catalogo_saca_el_item()
    {
        var cut = Montar();
        AgregarElPrimero(cut);
        var antes = cut.FindAll("button").Count(EsQuitar);

        // El clic y la comprobación corren en el hilo del renderizador, sin repintados entre medio.
        cut.WaitForAssertion(() =>
        {
            if (cut.FindAll("button").Count(EsQuitar) == antes)
            {
                cut.FindAll("button").First(EsQuitar).Click();
            }

            Assert.True(cut.FindAll("button").Count(EsQuitar) < antes);
        });

        Assert.Contains("No hay ítems elegidos", cut.Markup);
    }

    [Fact]
    public void Limpiar_seleccion_quita_todos_los_items()
    {
        var api = new MenusApiFalsa();
        var cut = Montar(api);
        AgregarElPrimero(cut);
        Assert.Contains("Ítems elegidos (1)", cut.Markup);

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Limpiar selección").Click();

        Assert.Contains("No hay ítems elegidos", cut.Markup);
        Assert.DoesNotContain(cut.FindAll("button"), EsConfeccionar);
        Assert.Equal(0, api.Confecciones);
    }

    [Fact]
    public void Buscador_filtra_items_por_nombre()
    {
        var cut = Montar();

        cut.Find("#buscador").Input("leche");
        Assert.Contains("Avena con leche", cut.Markup);
        Assert.Contains("(1 resultado(s))", cut.Markup);

        cut.Find("#buscador").Input("ZZZ");
        Assert.Contains("No se encontraron ítems", cut.Markup);
        Assert.DoesNotContain("Avena", cut.Markup);
    }

    [Fact]
    public async Task Mientras_se_confecciona_el_boton_se_deshabilita_y_un_segundo_clic_no_envia_otro_menu()
    {
        var api = new MenusApiFalsa { PausaAlConfeccionar = new TaskCompletionSource() };
        var cut = Montar(api);
        AgregarElPrimero(cut);
        var boton = cut.FindAll("button").First(EsConfeccionar);

        boton.Click();
        cut.WaitForAssertion(() => Assert.NotNull(cut.FindAll("button").First(EsConfeccionar).GetAttribute("disabled")));
        Assert.Equal(1, api.Confecciones);

        // Aunque el clic llegue (el navegador no siempre respeta «disabled» en un doble clic muy rápido), no envía otro.
        await cut.InvokeAsync(() => boton.TriggerEventAsync("onclick", new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));
        Assert.Equal(1, api.Confecciones);

        api.PausaAlConfeccionar.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("Menú creado correctamente", cut.Markup));
        Assert.Equal(1, api.Confecciones);
    }

    [Fact]
    public void Sin_menu_rechazado_envia_null_a_la_api()
    {
        var api = new MenusApiFalsa();
        var cut = Montar(api);
        AgregarElPrimero(cut);

        Confeccionar(cut);

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));
        Assert.Null(api.UltimaConfeccion!.Value.MenuRechazadoId);
    }

    [Fact]
    public void Con_menu_rechazado_lo_ofrece_vinculado_y_lo_envia_a_la_api()
    {
        var api = new MenusApiFalsa();
        var cut = Montar(api, menuRechazado: MenusApiFalsa.MenuId);
        Assert.Contains("Rechazado el", cut.Markup);
        AgregarElPrimero(cut);

        Confeccionar(cut);

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));
        Assert.Equal(MenusApiFalsa.MenuId, api.UltimaConfeccion!.Value.MenuRechazadoId);
    }

    [Fact]
    public void Elegir_ninguno_en_el_menu_rechazado_envia_null_y_no_un_guid_vacio()
    {
        var api = new MenusApiFalsa();
        var cut = Montar(api, menuRechazado: MenusApiFalsa.MenuId);
        AgregarElPrimero(cut);

        cut.Find("#origen").Change(Guid.Empty.ToString());
        Confeccionar(cut);

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));
        Assert.Null(api.UltimaConfeccion!.Value.MenuRechazadoId);
    }

    [Fact]
    public void Si_no_se_puede_leer_el_menu_rechazado_muestra_el_error_y_no_lo_vincula()
    {
        var api = new MenusApiFalsa { ErrorAlObtener = ErrorDePrueba.Conflicto("El menú ya no existe.") };
        var cut = Montar(api, menuRechazado: MenusApiFalsa.MenuId);
        Assert.Contains("El menú ya no existe.", cut.Markup);
        AgregarElPrimero(cut);

        Confeccionar(cut);

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));
        Assert.Null(api.UltimaConfeccion!.Value.MenuRechazadoId);
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_la_carga_de_los_catalogos()
    {
        var catalogo = new CatalogoApiFalsa { ErrorAlCargarDieta = ErrorDePrueba.Conflicto("Catálogo no disponible.") };
        var cut = Montar(catalogo: catalogo);

        Assert.Contains("Catálogo no disponible.", cut.Markup);
    }

    [Fact]
    public void Muestra_el_aviso_de_conexion_si_no_hay_servidor_al_cargar_los_catalogos()
    {
        var catalogo = new CatalogoApiFalsa { ErrorAlCargarDieta = new HttpRequestException("sin red") };
        var cut = Montar(catalogo: catalogo);

        Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup);
    }

    private sealed class EstadoDeAutenticacionFalso(ClaimsPrincipal usuario) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(usuario));
    }
}
