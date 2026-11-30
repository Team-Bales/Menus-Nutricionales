using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas del alta de nutricionistas desde la administración (#389).</summary>
public sealed class FormularioNutricionistaTests : BunitContext
{
    public FormularioNutricionistaTests()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
    }

    [Fact]
    public void Crea_el_nutricionista_y_va_a_su_detalle_para_autorizarle_dietas()
    {
        var api = Servicios();
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        Completar(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.EndsWith($"/admin/nutricionistas/{AdministracionApiFalsa.NutricionistaCreadoId}", nav.Uri));
        var enviado = api.NutricionistaRegistrado!;
        Assert.Equal("Ana Pérez", enviado.Nombre);
        Assert.Equal("ana@centro.test", enviado.Email);
        Assert.Equal("Segura123", enviado.Password);
        Assert.Equal(CatalogoApiFalsa.Especialidad, enviado.EspecialidadId);
    }

    [Fact]
    public void Ofrece_las_especialidades_del_catalogo_y_la_contrasena_no_se_ve()
    {
        Servicios();

        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        Assert.Contains("Nutrición clínica", cut.Find("#especialidad").TextContent);
        Assert.Equal("password", cut.Find("#password").GetAttribute("type"));
        Assert.Equal("new-password", cut.Find("#password").GetAttribute("autocomplete"));
    }

    [Theory]
    [InlineData("", "ana@centro.test", "Segura123", "El nombre es obligatorio.")]
    [InlineData("Ana Pérez", "no-es-un-correo", "Segura123", "El correo no tiene un formato válido.")]
    [InlineData("Ana Pérez", "ana@centro.test", "corta", "La contraseña debe tener entre 8 y 100 caracteres.")]
    public void Valida_en_el_cliente_y_no_llama_a_la_api(string nombre, string email, string password, string mensaje)
    {
        var api = Servicios();
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        Completar(cut, nombre, email, password);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains(mensaje, cut.Markup));
        Assert.Equal(0, api.Registros);
    }

    [Fact]
    public void Exige_elegir_una_especialidad()
    {
        var api = Servicios();
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        Completar(cut, especialidad: false);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Elige una especialidad.", cut.Markup));
        Assert.Equal(0, api.Registros);
    }

    [Fact]
    public void Un_correo_repetido_muestra_el_aviso_y_conserva_lo_escrito()
    {
        var api = Servicios();
        api.ErrorAlRegistrar = new ApiException(HttpStatusCode.Conflict, "Ya existe un usuario con ese email.");
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        Completar(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("Ya existe un usuario con ese email.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Equal("Ana Pérez", cut.Find("#nombre").GetAttribute("value"));
        Assert.Equal("ana@centro.test", cut.Find("#email").GetAttribute("value"));
    }

    [Fact]
    public void Los_errores_422_de_la_api_se_muestran_junto_a_cada_campo()
    {
        var api = Servicios();
        api.ErrorAlRegistrar = new ApiException(
            HttpStatusCode.UnprocessableEntity,
            "Los datos enviados no son válidos.",
            null,
            new Dictionary<string, string[]> { ["Email"] = ["El email no puede exceder 254 caracteres."] });
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        Completar(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            var mensaje = cut.Find("#email ~ .validation-message");
            Assert.Equal("El email no puede exceder 254 caracteres.", mensaje.TextContent.Trim());
        });
        Assert.Equal("Los datos enviados no son válidos.", cut.Find("[role=alert]").TextContent.Trim());
    }

    [Fact]
    public void Al_corregir_un_campo_desaparece_su_error_de_la_api()
    {
        var api = Servicios();
        api.ErrorAlRegistrar = new ApiException(
            HttpStatusCode.UnprocessableEntity,
            "Los datos enviados no son válidos.",
            null,
            new Dictionary<string, string[]> { ["Email"] = ["El email no puede exceder 254 caracteres."] });
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");
        Completar(cut);
        cut.Find("form").Submit();
        cut.WaitForAssertion(() => Assert.Contains("254 caracteres", cut.Markup));

        cut.Find("#email").Change("otra@centro.test");

        Assert.DoesNotContain("254 caracteres", cut.Markup);
    }

    [Fact]
    public void Sin_servidor_muestra_el_aviso_de_conexion()
    {
        var api = Servicios();
        api.ErrorAlRegistrar = new ApiException(HttpStatusCode.ServiceUnavailable, MensajesDeConexion.SinServidor);
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        Completar(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Si_no_cargan_las_especialidades_muestra_el_aviso_y_no_el_formulario()
    {
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa());
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa
        {
            ErrorAlCargarNomencladores = new ApiException(HttpStatusCode.InternalServerError, "No se pudieron cargar las especialidades."),
        });

        var cut = Render<FormularioNutricionista>();

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar las especialidades.", cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Mientras_carga_usa_el_estado_de_carga_compartido()
    {
        var catalogo = new CatalogoApiPendiente();
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa());
        Services.AddSingleton<ICatalogoApi>(catalogo);

        var cut = Render<FormularioNutricionista>();

        Assert.Contains("loading-state", cut.Markup);
        catalogo.Completar();
        cut.WaitForElement("#especialidad");
        Assert.DoesNotContain("loading-state", cut.Markup);
    }

    [Fact]
    public void Cancelar_vuelve_al_listado_sin_registrar()
    {
        var api = Servicios();
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Cancelar").Click();

        Assert.EndsWith("/admin/nutricionistas", nav.Uri);
        Assert.Equal(0, api.Registros);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sin_servidor_al_registrar_muestra_el_aviso_de_conexion_y_conserva_lo_escrito(bool esSinConexion)
    {
        var api = Servicios();
        api.ErrorDeConexionAlRegistrar = esSinConexion ? new HttpRequestException("Failed to fetch") : new TaskCanceledException();
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        Completar(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent.Trim()));
        Assert.NotEmpty(cut.FindAll("form"));
    }

    [Fact]
    public void Sin_servidor_al_cargar_las_especialidades_muestra_el_aviso_de_conexion()
    {
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa());
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa { ErrorAlCargarNomencladores = new HttpRequestException("Failed to fetch") });

        var cut = Render<FormularioNutricionista>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Muestra_a_la_vez_todos_los_errores_del_formulario_vacio()
    {
        var api = Servicios();
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("El nombre es obligatorio.", cut.Markup);
            Assert.Contains("El correo es obligatorio.", cut.Markup);
            Assert.Contains("La contraseña es obligatoria.", cut.Markup);
            Assert.Contains("Elige una especialidad.", cut.Markup);
        });
        Assert.Equal(0, api.Registros);
    }

    [Fact]
    public void Un_segundo_envio_mientras_se_registra_no_crea_otra_cuenta()
    {
        var pausa = new TaskCompletionSource();
        var api = Servicios();
        api.PausaAlRegistrar = pausa;
        var cut = Render<FormularioNutricionista>();
        cut.WaitForElement("#especialidad");
        Completar(cut);

        cut.Find("form").Submit();
        cut.Find("form").Submit();
        pausa.SetResult();

        cut.WaitForAssertion(() => Assert.Equal(1, api.Registros));
    }

    private AdministracionApiFalsa Servicios()
    {
        var api = new AdministracionApiFalsa();
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        return api;
    }

    private static void Completar(
        IRenderedComponent<FormularioNutricionista> cut,
        string nombre = "Ana Pérez",
        string email = "ana@centro.test",
        string password = "Segura123",
        bool especialidad = true)
    {
        cut.Find("#nombre").Change(nombre);
        cut.Find("#email").Change(email);
        cut.Find("#password").Change(password);
        if (especialidad)
        {
            cut.Find("#especialidad").Change(CatalogoApiFalsa.Especialidad.ToString());
        }
    }
}
