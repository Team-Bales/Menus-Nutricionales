using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de <see cref="DetallePlato"/>: composición y gestión de ingredientes (issue #65).</summary>
public sealed class DetallePlatoTests : BunitContext
{
    /// <summary>
    /// Las páginas del catálogo exigen un rol; las pruebas entran como el nutricionista que describió el plato del
    /// falso (RS-02).
    /// </summary>
    public DetallePlatoTests()
    {
        _autorizacion = AddAuthorization();
        _autorizacion.SetAuthorized("nutricionista@centro.test").SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims([new Claim(ClaimsDeSesion.EntidadId, CatalogoApiFalsa.Descriptor.ToString())]);
    }

    private readonly BunitAuthorizationContext _autorizacion;

    [Fact]
    public void Otro_nutricionista_ve_la_composicion_pero_no_puede_cambiarla_ni_reclasificar()
    {
        // RS-02 y ADR-012: solo quien describió el plato cambia su clasificación o su composición.
        _autorizacion.SetClaims([new Claim(ClaimsDeSesion.EntidadId, Guid.NewGuid().ToString())]);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        cut.WaitForAssertion(() => Assert.Contains("<td>Avena</td>", cut.Markup));
        var botones = cut.FindAll("button").Select(b => b.TextContent.Trim()).ToArray();
        Assert.DoesNotContain("Editar clasificación", botones);
        Assert.DoesNotContain("Quitar", botones);
        Assert.DoesNotContain("Agregar", botones);
        Assert.DoesNotContain("Agregar ingrediente", cut.Markup);
        Assert.Contains("Volver", botones);
    }

    [Fact]
    public void Quien_describio_el_plato_puede_reclasificar_y_cambiar_la_composicion()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        cut.WaitForAssertion(() => Assert.Contains("<td>Avena</td>", cut.Markup));
        var botones = cut.FindAll("button").Select(b => b.TextContent.Trim()).ToArray();
        Assert.Contains("Editar clasificación", botones);
        Assert.Contains("Quitar", botones);
        Assert.Contains("Agregar", botones);
    }

    [Fact]
    public void El_admin_ve_los_ingredientes_con_la_cantidad_en_es_ES_pero_no_puede_quitarlos()
    {
        _autorizacion.SetRoles(RolesDeUsuario.Admin);
        var api = new CatalogoApiFalsa();
        api.PlatoDetalle = api.PlatoDetalle with { Ingredientes = [new(CatalogoApiFalsa.AlimentoId, "Avena", 1.5m)] };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("<td>1,5</td>", cut.Markup);
            Assert.DoesNotContain("Quitar", cut.Markup);
        });
    }

    [Fact]
    public void Si_la_api_no_devuelve_el_plato_ni_un_error_muestra_el_aviso_por_defecto()
    {
        var api = new CatalogoApiFalsa { PlatoDetalle = null! };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        cut.WaitForAssertion(() => Assert.Contains("No se pudo cargar el plato.", cut.Markup));
    }

    [Fact]
    public void Un_plato_sin_ingredientes_muestra_la_tabla_vacia()
    {
        var api = new CatalogoApiFalsa();
        api.PlatoDetalle = api.PlatoDetalle with { Ingredientes = [] };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));
        Assert.DoesNotContain("Quitar", cut.Markup);
    }

    [Fact]
    public void Muestra_los_ingredientes_del_plato()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Avena con leche", cut.Markup);
            Assert.Contains("Avena", cut.Markup);
            Assert.Contains("100", cut.Markup);
        });
    }

    [Fact]
    public void La_cantidad_de_un_ingrediente_se_escribe_en_es_ES_con_cualquier_idioma_del_navegador()
    {
        var anterior = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            var api = new CatalogoApiFalsa();
            api.PlatoDetalle = api.PlatoDetalle with { Ingredientes = [new(CatalogoApiFalsa.AlimentoId, "Avena", 0.5m)] };
            Services.AddSingleton<ICatalogoApi>(api);

            var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

            cut.WaitForAssertion(() =>
            {
                Assert.Contains("<td>0,5</td>", cut.Markup);
                Assert.DoesNotContain("<td>0.5</td>", cut.Markup);
            });
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    public void Una_cantidad_que_no_es_un_numero_no_agrega_el_ingrediente_y_avisa(string cantidad)
    {
        // #516: antes se guardaba el ingrediente con la cantidad anterior (1) sin avisar.
        var alimentoNuevoId = Guid.NewGuid();
        var api = new CatalogoApiFalsa
        {
            Alimentos = [new(alimentoNuevoId, "Miel", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, Guid.NewGuid())]
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("#alimento").Change(alimentoNuevoId.ToString());
        cut.Find("#cantidad").Change(cantidad);
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("La cantidad tiene que ser un número.", cut.Markup));
        Assert.Null(api.UltimoIngredienteAgregado);
        Assert.DoesNotContain("must be a number", cut.Markup);
        // Sin la validación del navegador, que avisaría en su idioma («Please enter a number.») antes que Blazor.
        Assert.True(cut.Find("#cantidad").Closest("form")!.HasAttribute("novalidate"));
    }

    [Fact]
    public void Agregar_ingrediente_llama_a_la_api_y_recarga_el_plato()
    {
        var alimentoNuevoId = Guid.NewGuid();
        var api = new CatalogoApiFalsa
        {
            Alimentos = [new(alimentoNuevoId, "Miel", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, Guid.NewGuid())]
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("#alimento").Change(alimentoNuevoId.ToString());
        cut.Find("#cantidad").Change("5");
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimoIngredienteAgregado);
            Assert.Equal(CatalogoApiFalsa.PlatoId, api.UltimoIngredienteAgregado!.Value.PlatoId);
            Assert.Equal(alimentoNuevoId, api.UltimoIngredienteAgregado.Value.AlimentoId);
            Assert.Equal(5m, api.UltimoIngredienteAgregado.Value.Cantidad);
        });
    }

    [Fact]
    public void Agregar_sin_elegir_alimento_muestra_un_error_y_no_llama_a_la_api()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("Selecciona un alimento y una cantidad mayor que cero.", cut.Markup));
        Assert.Null(api.UltimoIngredienteAgregado);
    }

    [Fact]
    public void Agregar_con_cantidad_no_numerica_muestra_el_aviso_en_espanol_y_no_guarda()
    {
        var alimentoNuevoId = Guid.NewGuid();
        var api = new CatalogoApiFalsa
        {
            Alimentos = [new(alimentoNuevoId, "Miel", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, Guid.NewGuid())]
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("#alimento").Change(alimentoNuevoId.ToString());
        cut.Find("#cantidad").Change("abc");
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("La cantidad tiene que ser un número.", cut.Markup);
            Assert.Null(api.UltimoIngredienteAgregado);
        });
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_agregar_un_ingrediente()
    {
        var api = new CatalogoApiFalsa
        {
            Alimentos = [new(Guid.NewGuid(), "Miel", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, Guid.NewGuid())],
            ErrorAlAgregarIngrediente = ErrorDePrueba.Conflicto("No se pudo agregar el ingrediente.")
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("#alimento").Change(api.Alimentos[0].Id.ToString());
        cut.Find("#cantidad").Change("1");
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("No se pudo agregar el ingrediente.", cut.Markup));
    }

    [Fact]
    public void Quitar_ingrediente_llama_a_la_api_con_el_plato_y_el_alimento()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimoIngredienteQuitado);
            Assert.Equal(CatalogoApiFalsa.PlatoId, api.UltimoIngredienteQuitado!.Value.PlatoId);
            Assert.Equal(CatalogoApiFalsa.AlimentoId, api.UltimoIngredienteQuitado.Value.AlimentoId);
        });
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_quitar_un_ingrediente()
    {
        var api = new CatalogoApiFalsa { ErrorAlQuitarIngrediente = ErrorDePrueba.Conflicto("No se pudo quitar.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();

        cut.WaitForAssertion(() => Assert.Contains("No se pudo quitar.", cut.Markup));
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_cargar_el_plato()
    {
        var api = new CatalogoApiFalsa { ErrorAlCargarPlato = ErrorDePrueba.Conflicto("No se pudo cargar el plato.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        cut.WaitForAssertion(() => Assert.Contains("No se pudo cargar el plato.", cut.Markup));
    }

    [Fact]
    public void Editar_y_volver_navegan_a_las_rutas_correctas()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.EndsWith($"/catalogo/platos/{CatalogoApiFalsa.PlatoId}/editar", nav.Uri));

        cut.Find("button.btn-outline-secondary").Click();
        cut.WaitForAssertion(() => Assert.EndsWith("/catalogo/platos", nav.Uri));
    }

    [Fact]
    public void Muestra_el_estado_de_carga_hasta_que_llega_el_plato()
    {
        var api = new CatalogoApiPendiente();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        Assert.Contains("Cargando plato", cut.Markup);
        api.Completar();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));
    }

    [Fact]
    public void Muestra_la_ficha_nutricional_en_el_detalle_del_plato()
    {
        var api = new CatalogoApiFalsa
        {
            FichaPlato = new FichaNutricional(
                CatalogoApiFalsa.PlatoId,
                new PorcionReferencia(350, "ración"),
                new JsonObject { ["energia"] = 450 },
                new JsonObject { ["calcio"] = 200 },
                ["leche"],
                new JsonObject { ["tiempo"] = 30 },
                null)
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetallePlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("350 ración", cut.Markup);
            Assert.Contains("energia", cut.Markup);
            Assert.Contains("leche", cut.Markup);
        });
    }
}
