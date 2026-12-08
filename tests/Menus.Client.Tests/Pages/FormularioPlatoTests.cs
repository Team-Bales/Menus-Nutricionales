using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de <see cref="FormularioPlato"/> (alta y edición, issue #65).</summary>
public sealed class FormularioPlatoTests : BunitContext
{
    /// <summary>Las pruebas entran como el nutricionista que describió el plato del falso (RS-02).</summary>
    public FormularioPlatoTests()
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
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        cut.WaitForAssertion(() => Assert.Contains(
            "Solo el nutricionista que describió «Avena con leche» puede editarlo.", cut.Find("#sin-permiso").TextContent));
        Assert.Empty(cut.FindAll("form"));
        Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Volver al listado");
    }

    [Fact]
    public void Nuevo_crea_el_plato_con_la_clasificacion_y_el_ingrediente_elegidos()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");

        cut.Find("#nombre").Change("Avena con leche");
        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find("#tipo").Change(CatalogoApiFalsa.Tipo.ToString());
        cut.Find("#nivel").Change(CatalogoApiFalsa.Nivel.ToString());
        cut.Find("#alimento-0").Change(CatalogoApiFalsa.AlimentoId.ToString());
        cut.Find("#cantidad-0").Change("3");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaClasificacionCreada);
            Assert.Equal("Avena con leche", api.UltimaClasificacionCreada!.Nombre);
            Assert.NotNull(api.UltimosIngredientesCreados);
            var ingrediente = Assert.Single(api.UltimosIngredientesCreados!);
            Assert.Equal(CatalogoApiFalsa.AlimentoId, ingrediente.AlimentoId);
            Assert.Equal(3m, ingrediente.Cantidad);
            Assert.EndsWith("/catalogo/platos", nav.Uri);
        });
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    public void Una_cantidad_que_no_es_un_numero_no_crea_el_plato_y_avisa_en_espanol(string cantidad)
    {
        // #516: el aviso salía en inglés («The Cantidad field must be a number.»).
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");

        cut.Find("#nombre").Change("Avena con leche");
        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find("#tipo").Change(CatalogoApiFalsa.Tipo.ToString());
        cut.Find("#nivel").Change(CatalogoApiFalsa.Nivel.ToString());
        cut.Find("#alimento-0").Change(CatalogoApiFalsa.AlimentoId.ToString());
        cut.Find("#cantidad-0").Change(cantidad);
        cut.Find("form").Submit();

        // El aviso sale junto al campo, no solo en el resumen de arriba.
        cut.WaitForAssertion(() =>
            Assert.Contains("La cantidad tiene que ser un número.", cut.Find("#cantidad-0").ParentElement!.TextContent));
        Assert.Null(api.UltimaClasificacionCreada);
        Assert.DoesNotContain("must be a number", cut.Markup);
        // Sin la validación del navegador, que avisaría en su idioma («Please enter a number.») antes que Blazor.
        Assert.True(cut.Find("#cantidad-0").Closest("form")!.HasAttribute("novalidate"));
    }

    [Fact]
    public void Agregar_y_quitar_fila_de_ingrediente_cambia_la_cantidad_de_filas()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");

        Assert.Single(cut.FindAll(".fila-ingrediente"));

        cut.Find("button.btn-outline-primary.btn-sm").Click();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".fila-ingrediente").Count));

        cut.FindAll("button.btn-outline-danger")[0].Click();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".fila-ingrediente")));
    }

    [Fact]
    public void No_envia_nada_si_los_ingredientes_tienen_un_alimento_repetido()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");

        cut.Find("#nombre").Change("Avena con leche");
        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find("#tipo").Change(CatalogoApiFalsa.Tipo.ToString());
        cut.Find("#nivel").Change(CatalogoApiFalsa.Nivel.ToString());
        cut.Find("#alimento-0").Change(CatalogoApiFalsa.AlimentoId.ToString());
        cut.Find("#cantidad-0").Change("1");
        cut.Find("button.btn-outline-primary.btn-sm").Click();
        cut.WaitForElement("#alimento-1").Change(CatalogoApiFalsa.AlimentoId.ToString());
        cut.Find("#cantidad-1").Change("1");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("sin repetir", cut.Markup));
        Assert.Null(api.UltimaClasificacionCreada);
    }

    [Fact]
    public void Nuevo_con_cantidad_no_numerica_no_crea_el_plato_y_muestra_el_aviso_en_espanol()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");

        cut.Find("#nombre").Change("Avena con leche");
        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find("#tipo").Change(CatalogoApiFalsa.Tipo.ToString());
        cut.Find("#nivel").Change(CatalogoApiFalsa.Nivel.ToString());
        cut.Find("#alimento-0").Change(CatalogoApiFalsa.AlimentoId.ToString());
        cut.Find("#cantidad-0").Change("abc");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("La cantidad tiene que ser un número.", cut.Markup);
            Assert.Null(api.UltimaClasificacionCreada);
            Assert.Null(api.UltimosIngredientesCreados);
        });
    }

    [Fact]
    public void Editar_precarga_la_clasificacion_y_no_muestra_ingredientes_iniciales()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Editar plato", cut.Markup);
            Assert.Equal("Avena con leche", cut.Find("#nombre").GetAttribute("value"));
            Assert.Empty(cut.FindAll(".fila-ingrediente"));
        });
    }

    [Fact]
    public void Editar_actualiza_la_clasificacion_sin_pedir_ingredientes()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.PlatoId));
        cut.WaitForElement("#nombre");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaActualizacion);
            Assert.Equal(CatalogoApiFalsa.PlatoId, api.UltimaActualizacion!.Value.Id);
            Assert.EndsWith("/catalogo/platos", nav.Uri);
        });
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_cargar_los_alimentos_disponibles()
    {
        var api = new CatalogoApiFalsa { ErrorAlCargarAlimento = ErrorDePrueba.Conflicto("No se pudieron cargar los alimentos.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, null));

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar los alimentos.", cut.Markup));
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_guardar()
    {
        var api = new CatalogoApiFalsa { ErrorAlGuardar = ErrorDePrueba.Conflicto("No se pudo crear el plato.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, null));
        cut.WaitForElement("#nombre");
        // #nombre aparece antes de que lleguen las opciones de los selectores: se espera a que termine la carga.
        cut.WaitForElement($"#grupo option[value='{CatalogoApiFalsa.Grupo}']");

        cut.Find("#nombre").Change("Avena con leche");
        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find("#tipo").Change(CatalogoApiFalsa.Tipo.ToString());
        cut.Find("#nivel").Change(CatalogoApiFalsa.Nivel.ToString());
        cut.Find("#alimento-0").Change(CatalogoApiFalsa.AlimentoId.ToString());
        cut.Find("#cantidad-0").Change("1");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("No se pudo crear el plato.", cut.Markup));
    }

    [Fact]
    public void Muestra_el_estado_de_carga_hasta_que_llegan_los_datos()
    {
        var api = new CatalogoApiPendiente();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<FormularioPlato>(ps => ps.Add(p => p.Id, null));

        Assert.Contains("Cargando formulario", cut.Markup);
        api.Completar();
        cut.WaitForElement("#nombre");
    }
}
