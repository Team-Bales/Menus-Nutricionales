using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas del alta de pacientes desde la administración (#389).</summary>
public sealed class FormularioPacienteTests : BunitContext
{
    public FormularioPacienteTests()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
    }

    [Fact]
    public void Crea_el_paciente_y_va_a_su_detalle_para_inscribirlo_en_dietas()
    {
        var api = Servicios();
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        Completar(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.EndsWith($"/admin/pacientes/{AdministracionApiFalsa.PacienteCreadoId}", nav.Uri));
        var enviado = api.PacienteRegistrado!;
        Assert.Equal("Luis García", enviado.Nombre);
        Assert.Equal("luis@centro.test", enviado.Email);
        Assert.Equal("Segura123", enviado.Password);
        Assert.Equal(70, enviado.Edad);
        Assert.Equal(AdministracionApiFalsa.SalaId, enviado.SalaId);
    }

    [Fact]
    public void Ofrece_las_salas_existentes()
    {
        Servicios();

        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        Assert.Contains("Sala 101", cut.Find("#sala").TextContent);
        Assert.Equal("password", cut.Find("#password").GetAttribute("type"));
    }

    [Theory]
    [InlineData("0", "La edad debe estar entre 1 y 150 años.")]
    [InlineData("151", "La edad debe estar entre 1 y 150 años.")]
    public void Valida_la_edad_en_el_cliente_y_no_llama_a_la_api(string edad, string mensaje)
    {
        var api = Servicios();
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        Completar(cut, edad: edad);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains(mensaje, cut.Markup));
        Assert.Equal(0, api.Registros);
    }

    [Fact]
    public void Exige_elegir_una_sala()
    {
        var api = Servicios();
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        Completar(cut, sala: false);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Elige una sala.", cut.Markup));
        Assert.Equal(0, api.Registros);
    }

    [Fact]
    public void Un_correo_repetido_muestra_el_aviso_y_conserva_lo_escrito()
    {
        var api = Servicios();
        api.ErrorAlRegistrar = new ApiException(HttpStatusCode.Conflict, "Ya existe un usuario con ese email.");
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        Completar(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("Ya existe un usuario con ese email.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Equal("Luis García", cut.Find("#nombre").GetAttribute("value"));
        Assert.Equal("70", cut.Find("#edad").GetAttribute("value"));
    }

    [Fact]
    public void Los_errores_422_de_la_api_se_muestran_junto_a_cada_campo()
    {
        var api = Servicios();
        api.ErrorAlRegistrar = new ApiException(
            HttpStatusCode.UnprocessableEntity,
            "Los datos enviados no son válidos.",
            null,
            new Dictionary<string, string[]> { ["SalaId"] = ["La sala no existe."], ["Desconocido"] = ["Se ignora."] });
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        Completar(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("La sala no existe.", cut.Find("#sala ~ .validation-message").TextContent.Trim()));
    }

    [Fact]
    public void Si_no_cargan_las_salas_muestra_el_aviso_y_no_el_formulario()
    {
        var api = new AdministracionApiFalsa
        {
            ErrorAlListarSalas = new ApiException(HttpStatusCode.InternalServerError, "No se pudieron cargar las salas."),
        };
        Services.AddSingleton<IAdministracionApi>(api);

        var cut = Render<FormularioPaciente>();

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar las salas.", cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Sin_salas_avisa_que_hay_que_crear_una_antes()
    {
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa { Salas = [] });

        var cut = Render<FormularioPaciente>();

        cut.WaitForAssertion(() => Assert.Contains("No hay salas registradas", cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Mientras_carga_usa_el_estado_de_carga_compartido()
    {
        var pausa = new TaskCompletionSource();
        var api = Servicios();
        api.PausaAlListarSalas = pausa;

        var cut = Render<FormularioPaciente>();

        Assert.Contains("loading-state", cut.Markup);
        pausa.SetResult();
        cut.WaitForElement("#sala");
        Assert.DoesNotContain("loading-state", cut.Markup);
    }

    [Fact]
    public void Cancelar_vuelve_al_listado_sin_registrar()
    {
        var api = Servicios();
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        cut.ClicHastaNavegar("Cancelar", nav, "/admin/pacientes");
        Assert.Equal(0, api.Registros);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sin_servidor_al_registrar_muestra_el_aviso_de_conexion_y_conserva_lo_escrito(bool esSinConexion)
    {
        var api = Servicios();
        api.ErrorDeConexionAlRegistrar = esSinConexion ? new HttpRequestException("Failed to fetch") : new TaskCanceledException();
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        Completar(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent.Trim()));
        Assert.NotEmpty(cut.FindAll("form"));
    }

    [Fact]
    public void Sin_servidor_al_cargar_las_salas_muestra_el_aviso_de_conexion()
    {
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa { ErrorDeConexion = new HttpRequestException("Failed to fetch") });

        var cut = Render<FormularioPaciente>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Una_edad_que_no_es_un_numero_se_avisa_en_espanol()
    {
        var api = Servicios();
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        cut.WaitForAssertion(() => cut.Find("#edad").Change("setenta"));

        cut.WaitForAssertion(() => Assert.Contains("La edad tiene que ser un número entero.", cut.Markup));
        Assert.DoesNotContain("must be a number", cut.Markup);
    }

    [Theory]
    [InlineData("setenta")]
    [InlineData("")]
    public void Una_edad_que_no_es_un_numero_no_registra_al_paciente(string edad)
    {
        // #516: el campo conserva el valor anterior (70), pero el formulario no se envía con él.
        var api = Servicios();
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");
        Completar(cut);

        cut.Find("#edad").Change(edad);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("La edad tiene que ser un número entero.", cut.Markup));
        Assert.Null(api.PacienteRegistrado);
        // Sin la validación del navegador, que avisaría en su idioma («Please enter a number.») antes que Blazor.
        Assert.True(cut.Find("#edad").Closest("form")!.HasAttribute("novalidate"));
    }

    [Fact]
    public void Edad_no_numerica_no_registra_al_paciente_y_muestra_el_aviso_en_espanol()
    {
        var api = Servicios();
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        Completar(cut, edad: "abc");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("La edad tiene que ser un número entero.", cut.Markup));
        Assert.Equal(0, api.Registros);
        Assert.Null(api.PacienteRegistrado);
    }

    [Fact]
    public void Muestra_a_la_vez_todos_los_errores_del_formulario_vacio()
    {
        var api = Servicios();
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("El nombre es obligatorio.", cut.Markup);
            Assert.Contains("El correo es obligatorio.", cut.Markup);
            Assert.Contains("La contraseña es obligatoria.", cut.Markup);
            Assert.Contains("La edad debe estar entre 1 y 150 años.", cut.Markup);
            Assert.Contains("Elige una sala.", cut.Markup);
        });
        Assert.Equal(0, api.Registros);
    }

    [Fact]
    public void Un_segundo_envio_mientras_se_registra_no_crea_otra_cuenta()
    {
        var pausa = new TaskCompletionSource();
        var api = Servicios();
        api.PausaAlRegistrar = pausa;
        var cut = Render<FormularioPaciente>();
        cut.WaitForElement("#sala");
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
        return api;
    }

    private static void Completar(IRenderedComponent<FormularioPaciente> cut, string edad = "70", bool sala = true)
    {
        cut.Find("#nombre").Change("Luis García");
        cut.Find("#email").Change("luis@centro.test");
        cut.Find("#password").Change("Segura123");
        cut.Find("#edad").Change(edad);
        if (sala)
        {
            cut.Find("#sala").Change(AdministracionApiFalsa.SalaId.ToString());
        }
    }
}
