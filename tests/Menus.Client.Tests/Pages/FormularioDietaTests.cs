using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Pruebas del alta de dietas desde la administración (#425, RF-09): nombre, programa, grupos a cubrir con al menos uno
/// requerido (RK-07) y restricciones.
/// </summary>
public sealed class FormularioDietaTests : BunitContext
{
    private static readonly Guid Legumbres = Guid.Parse("11111111-2222-2222-2222-222222222222");

    private readonly CatalogoApiFalsa _api = new()
    {
        Grupos = [new(CatalogoApiFalsa.Grupo, "Cereales"), new(Legumbres, "Legumbres")],
    };

    public FormularioDietaTests()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Services.AddSingleton<ICatalogoApi>(_api);
    }

    private IRenderedComponent<FormularioDieta> Render()
    {
        var cut = Render<FormularioDieta>();
        cut.WaitForElement("#programa-dieta");
        return cut;
    }

    private static void AgregarGrupo(IRenderedComponent<FormularioDieta> cut, Guid grupo, TipoCobertura tipo)
    {
        cut.Find("#grupo-a-cubrir").Change(grupo.ToString());
        cut.Find("#tipo-de-cobertura").Change(tipo.ToString());
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Agregar grupo").Click();
    }

    [Fact]
    public void Crear_envia_nombre_programa_grupos_y_restricciones_y_lleva_al_detalle()
    {
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render();

        cut.Find("#nombre-dieta").Change("Dieta renal");
        cut.Find("#programa-dieta").Change(CatalogoApiFalsa.Programa.ToString());
        AgregarGrupo(cut, CatalogoApiFalsa.Grupo, TipoCobertura.Requerido);
        AgregarGrupo(cut, Legumbres, TipoCobertura.Restringido);
        cut.Find($"#restriccion-{CatalogoApiFalsa.Restriccion}").Change(true);
        cut.Find("#formulario-dieta").Submit();

        cut.WaitForAssertion(() => Assert.EndsWith($"/catalogo/dietas/{_api.IdCreado}", nav.Uri));
        var (nombre, programa, grupos, restricciones) = _api.UltimaDietaCreada!.Value;
        Assert.Equal("Dieta renal", nombre);
        Assert.Equal(CatalogoApiFalsa.Programa, programa);
        Assert.Equal([(CatalogoApiFalsa.Grupo, TipoCobertura.Requerido), (Legumbres, TipoCobertura.Restringido)], grupos);
        Assert.Equal([CatalogoApiFalsa.Restriccion], restricciones);
    }

    [Fact]
    public void Los_grupos_agregados_se_listan_y_se_pueden_quitar()
    {
        var cut = Render();
        AgregarGrupo(cut, CatalogoApiFalsa.Grupo, TipoCobertura.Requerido);

        cut.WaitForAssertion(() => Assert.Contains("Cereales · Requerido", cut.Find("#grupos-de-la-dieta").TextContent));
        Assert.DoesNotContain(cut.FindAll("#grupo-a-cubrir option"), o => o.GetAttribute("value") == CatalogoApiFalsa.Grupo.ToString());

        cut.FindAll("#grupos-de-la-dieta button").Single(b => b.TextContent.Trim() == "Quitar").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#grupos-de-la-dieta li")));
    }

    [Fact]
    public void Agregar_sin_elegir_grupo_no_agrega_nada()
    {
        var cut = Render();

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Agregar grupo").Click();

        Assert.Empty(cut.FindAll("#grupos-de-la-dieta li"));
    }

    [Fact]
    public void Sin_nombre_programa_ni_grupo_requerido_avisa_y_no_llama_a_la_api()
    {
        var cut = Render();
        AgregarGrupo(cut, CatalogoApiFalsa.Grupo, TipoCobertura.Restringido);

        cut.Find("#formulario-dieta").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("El nombre es obligatorio.", cut.Markup);
            Assert.Contains("Elige el programa de atención.", cut.Markup);
            Assert.Contains("Agrega al menos un grupo requerido.", cut.Markup);
        });
        Assert.Null(_api.UltimaDietaCreada);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "Ya existe una dieta con ese nombre.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "El programa no existe.")]
    public void Un_error_de_la_api_se_muestra_y_conserva_lo_escrito(HttpStatusCode estado, string mensaje)
    {
        _api.ErrorAlCrearDieta = new ApiException(estado, mensaje);
        var cut = Render();
        cut.Find("#nombre-dieta").Change("Dieta renal");
        cut.Find("#programa-dieta").Change(CatalogoApiFalsa.Programa.ToString());
        AgregarGrupo(cut, CatalogoApiFalsa.Grupo, TipoCobertura.Requerido);

        cut.Find("#formulario-dieta").Submit();

        cut.WaitForAssertion(() => Assert.Contains(mensaje, cut.Find("[role=alert]").TextContent));
        Assert.Equal("Dieta renal", cut.Find("#nombre-dieta").GetAttribute("value"));
    }

    [Fact]
    public void Cancelar_vuelve_al_listado_sin_crear()
    {
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render();

        cut.ClicHastaNavegar("Cancelar", nav, "/catalogo/dietas");

        Assert.Null(_api.UltimaDietaCreada);
    }

    [Fact]
    public void Sin_servidor_muestra_el_mensaje_de_conexion()
    {
        _api.ErrorAlCargarNomencladores = new HttpRequestException("sin red");

        var cut = Render<FormularioDieta>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Sin_restricciones_registradas_lo_dice()
    {
        _api.Restricciones = [];

        var cut = Render();

        Assert.Contains("No hay restricciones registradas.", cut.Markup);
    }

    [Fact]
    public void Un_error_al_cargar_no_muestra_el_formulario()
    {
        _api.ErrorAlCargarNomencladores = ErrorDePrueba.Conflicto("No se pudieron cargar los programas.");

        var cut = Render<FormularioDieta>();

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar los programas.", cut.Markup));
        Assert.Empty(cut.FindAll("#formulario-dieta"));
    }

    [Fact]
    public void Sin_servidor_al_crear_muestra_el_mensaje_de_conexion()
    {
        _api.ErrorAlCrearDieta = new HttpRequestException("sin red");
        var cut = Render();
        Completar(cut);

        cut.Find("#formulario-dieta").Submit();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent));
    }

    [Fact]
    public void Un_doble_envio_crea_una_sola_dieta()
    {
        _api.PausaAlCrearDieta = new TaskCompletionSource();
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render();
        Completar(cut);

        cut.Find("#formulario-dieta").Submit();
        cut.Find("#formulario-dieta").Submit();
        _api.PausaAlCrearDieta.SetResult();

        cut.WaitForAssertion(() => Assert.EndsWith($"/catalogo/dietas/{_api.IdCreado}", nav.Uri));
        Assert.Equal(1, _api.DietasCreadas);
    }

    [Fact]
    public void Desmarcar_una_restriccion_la_quita()
    {
        var cut = Render();
        Completar(cut);
        cut.Find($"#restriccion-{CatalogoApiFalsa.Restriccion}").Change(true);
        cut.Find($"#restriccion-{CatalogoApiFalsa.Restriccion}").Change(false);

        cut.Find("#formulario-dieta").Submit();

        cut.WaitForAssertion(() => Assert.NotNull(_api.UltimaDietaCreada));
        Assert.Empty(_api.UltimaDietaCreada!.Value.Restricciones);
    }

    [Fact]
    public void El_atributo_de_grupos_rechaza_una_lista_nula()
        => Assert.False(new AlMenosUnGrupoRequeridoAttribute().IsValid(null));

    private static void Completar(IRenderedComponent<FormularioDieta> cut)
    {
        cut.Find("#nombre-dieta").Change("Dieta renal");
        cut.Find("#programa-dieta").Change(CatalogoApiFalsa.Programa.ToString());
        AgregarGrupo(cut, CatalogoApiFalsa.Grupo, TipoCobertura.Requerido);
    }
}
