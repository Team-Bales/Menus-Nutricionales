using System.Security.Claims;
using System.Text.Json.Nodes;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de <see cref="FormularioAlimento"/> (alta y edición, issue #65).</summary>
public sealed class FormularioAlimentoTests : BunitContext
{
    /// <summary>Las pruebas entran como el nutricionista que describió el alimento del falso (RS-02).</summary>
    public FormularioAlimentoTests()
    {
        _autorizacion = AddAuthorization();
        _autorizacion.SetAuthorized("nutricionista@centro.test").SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims([new Claim(ClaimsDeSesion.EntidadId, CatalogoApiFalsa.Descriptor.ToString())]);
    }

    private readonly BunitAuthorizationContext _autorizacion;

    [Fact]
    public void Otro_nutricionista_que_abre_la_edicion_por_url_ve_un_aviso_y_no_el_formulario()
    {
        // RS-02: la API rechazaría el guardado; se avisa antes de que lo intente.
        _autorizacion.SetClaims([new Claim(ClaimsDeSesion.EntidadId, Guid.NewGuid().ToString())]);
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));

        cut.WaitForAssertion(() => Assert.Contains(
            "Solo el nutricionista que describió «Avena» puede editarlo.", cut.Find("#sin-permiso").TextContent));
        Assert.Empty(cut.FindAll("form"));
        Assert.Empty(cut.FindAll("button[type=submit]"));
        Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Volver al listado");
    }

    [Fact]
    public void Nuevo_crea_el_alimento_con_la_clasificacion_elegida_y_vuelve_al_listado()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");

        cut.Find("#nombre").Change("Quinoa");
        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find("#tipo").Change(CatalogoApiFalsa.Tipo.ToString());
        cut.Find("#nivel").Change(CatalogoApiFalsa.Nivel.ToString());
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaClasificacionCreada);
            Assert.Equal("Quinoa", api.UltimaClasificacionCreada!.Nombre);
            Assert.Equal(CatalogoApiFalsa.Grupo, api.UltimaClasificacionCreada.GrupoNutricionalId);
            Assert.EndsWith("/catalogo/alimentos", nav.Uri);
        });
    }

    [Fact]
    public void Nuevo_no_envia_nada_si_falta_elegir_un_grupo()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");

        cut.Find("#nombre").Change("Quinoa");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Selecciona un grupo nutricional.", cut.Markup));
        Assert.Null(api.UltimaClasificacionCreada);
    }

    [Fact]
    public void Editar_precarga_la_clasificacion_del_alimento_y_no_permite_cambiar_el_nombre()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Editar alimento", cut.Markup);
            var nombre = cut.Find("#nombre");
            Assert.Equal("Avena", nombre.GetAttribute("value"));
            Assert.NotNull(nombre.GetAttribute("disabled"));
        });
    }

    [Fact]
    public void Editar_actualiza_la_clasificacion_y_vuelve_al_listado()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));
        cut.WaitForElement("#nombre");

        cut.Find("#nivel").Change(CatalogoApiFalsa.Nivel.ToString());
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaActualizacion);
            Assert.Equal(CatalogoApiFalsa.AlimentoId, api.UltimaActualizacion!.Value.Id);
            Assert.EndsWith("/catalogo/alimentos", nav.Uri);
        });
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_guardar()
    {
        var api = new CatalogoApiFalsa { ErrorAlGuardar = ErrorDePrueba.Conflicto("El nombre ya existe.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");
        // #nombre aparece antes de que lleguen las opciones de los selectores: se espera a que termine la carga.
        cut.WaitForElement($"#grupo option[value='{CatalogoApiFalsa.Grupo}']");

        cut.Find("#nombre").Change("Quinoa");
        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find("#tipo").Change(CatalogoApiFalsa.Tipo.ToString());
        cut.Find("#nivel").Change(CatalogoApiFalsa.Nivel.ToString());
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("El nombre ya existe.", cut.Markup));
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_cargar_el_alimento()
    {
        var api = new CatalogoApiFalsa { ErrorAlCargarAlimento = ErrorDePrueba.Conflicto("No se pudo cargar.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));

        cut.WaitForAssertion(() => Assert.Contains("No se pudo cargar.", cut.Markup));
    }

    [Fact]
    public void Cancelar_vuelve_al_listado_sin_guardar()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");

        cut.Find("button.btn-outline-secondary").Click();

        cut.WaitForAssertion(() => Assert.EndsWith("/catalogo/alimentos", nav.Uri));
        Assert.Null(api.UltimaClasificacionCreada);
    }

    [Fact]
    public void Muestra_el_estado_de_carga_hasta_que_llegan_los_nomencladores()
    {
        var api = new CatalogoApiPendiente();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, null));

        Assert.Contains("Cargando formulario", cut.Markup);
        api.Completar();
        cut.WaitForElement("#nombre");
    }

    [Fact]
    public void Editar_alimento_muestra_la_ficha_despues_de_cargar()
    {
        var api = new CatalogoApiFalsa
        {
            FichaAlimento = new FichaNutricional(
                CatalogoApiFalsa.AlimentoId,
                new PorcionReferencia(100, "g"),
                new JsonObject { ["energia"] = 200 },
                new JsonObject(),
                ["gluten"],
                new JsonObject { ["horno"] = 180 },
                null)
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));
        cut.WaitForElement("#nombre");

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("100 g", cut.Markup);
            Assert.Contains("energia", cut.Markup);
            Assert.Contains("gluten", cut.Markup);
        });
    }

    [Fact]
    public void Editar_alimento_no_muestra_ficha_en_alta()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");

        Assert.DoesNotContain("Ficha nutricional", cut.Markup);
    }

    [Fact]
    public void Editar_alimento_guarda_la_ficha_modificada()
    {
        var api = new CatalogoApiFalsa
        {
            FichaAlimento = new FichaNutricional(
                CatalogoApiFalsa.AlimentoId,
                new PorcionReferencia(100, "g"),
                new JsonObject { ["energia"] = 200 },
                new JsonObject(),
                ["gluten"],
                new JsonObject { ["horno"] = 180 },
                null)
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioAlimento>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.AlimentoId));
        cut.WaitForElement("#nombre");
        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));

        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        var textareas = cut.FindAll("textarea");
        textareas[0].Input("250");
        cut.Find("#guardar-ficha").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaFichaAlimentoGuardada);
            Assert.Equal(250, api.UltimaFichaAlimentoGuardada!.Value.Ficha.Macronutrientes!["energia"]!.GetValue<double>());
        });
    }
}
