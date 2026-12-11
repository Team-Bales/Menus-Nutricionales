using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de la edición de pacientes desde la administración (#396).</summary>
public sealed class EditarPacienteTests : BunitContext
{
    private readonly AdministracionApiFalsa _api = new();

    public EditarPacienteTests()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Services.AddSingleton<IAdministracionApi>(_api);
    }

    [Fact]
    public void Precarga_los_datos_y_guarda_los_cambios()
    {
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var otraSala = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        _api.Salas.Add(new(otraSala, "Sala 102"));
        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForElement("#sala");

        Assert.Equal("Yudivián Almeida", cut.Find("#nombre").GetAttribute("value"));
        Assert.Equal("45", cut.Find("#edad").GetAttribute("value"));

        cut.Find("#nombre").Change("Yudivián Pérez");
        cut.Find("#edad").Change("50");
        cut.Find("#sala").Change(otraSala.ToString());
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.EndsWith($"/admin/pacientes/{AdministracionApiFalsa.PacienteId}", nav.Uri));
        var (id, formulario) = _api.PacienteActualizado!.Value;
        Assert.Equal(AdministracionApiFalsa.PacienteId, id);
        Assert.Equal("Yudivián Pérez", formulario.Nombre);
        Assert.Equal(50, formulario.Edad);
        Assert.Equal(otraSala, formulario.SalaId);
    }

    [Theory]
    [InlineData("setenta")]
    [InlineData("")]
    public void Una_edad_que_no_es_un_numero_no_se_guarda_y_avisa_en_espanol(string edad)
    {
        // #516: el campo conserva el valor anterior (45), pero el formulario no se envía con él.
        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForElement("#sala");

        cut.Find("#edad").Change(edad);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("La edad tiene que ser un número entero.", cut.Markup));
        Assert.Null(_api.PacienteActualizado);
        Assert.DoesNotContain("must be a number", cut.Markup);
        // Sin la validación del navegador, que avisaría en su idioma («Please enter a number.») antes que Blazor.
        Assert.True(cut.Find("#edad").Closest("form")!.HasAttribute("novalidate"));
    }

    [Fact]
    public void Valida_la_edad_y_la_sala_antes_de_enviar()
    {
        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForElement("#sala");

        cut.Find("#edad").Change("0");
        cut.Find("#sala").Change(Guid.Empty.ToString());
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("La edad debe estar entre 1 y 150 años.", cut.Markup);
            Assert.Contains("Elige una sala.", cut.Markup);
        });
        Assert.Null(_api.PacienteActualizado);
    }

    [Fact]
    public void Edad_no_numerica_no_actualiza_al_paciente_y_muestra_el_aviso_en_espanol()
    {
        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForElement("#sala");

        cut.Find("#edad").Change("abc");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("La edad tiene que ser un número entero.", cut.Markup));
        Assert.Null(_api.PacienteActualizado);
        Assert.Equal(0, _api.Actualizaciones);
    }

    [Fact]
    public void Los_errores_422_de_la_api_se_muestran_junto_al_campo()
    {
        _api.ErrorAlActualizar = new ApiException(
            HttpStatusCode.UnprocessableEntity,
            "Los datos enviados no son válidos.",
            null,
            new Dictionary<string, string[]> { ["Edad"] = ["La edad no puede ser negativa."] });
        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForElement("#sala");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("La edad no puede ser negativa.", cut.Find("#edad ~ .validation-message").TextContent.Trim());
            Assert.Equal("Los datos enviados no son válidos.", cut.Find("[role=alert]").TextContent.Trim());
        });
        Assert.Equal("Yudivián Almeida", cut.Find("#nombre").GetAttribute("value"));
    }

    [Fact]
    public void Sin_servidor_muestra_el_aviso_de_conexion()
    {
        _api.ErrorDeConexionAlActualizar = new HttpRequestException("sin red");
        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForElement("#sala");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Sin_servidor_al_cargar_muestra_el_aviso_de_conexion()
    {
        _api.ErrorDeConexion = new HttpRequestException("sin red");

        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Un_doble_envio_no_guarda_dos_veces()
    {
        var pausa = new TaskCompletionSource();
        _api.PausaAlActualizar = pausa;
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForElement("#sala");

        cut.Find("form").Submit();
        cut.Find("form").Submit();
        pausa.SetResult();

        cut.WaitForAssertion(() => Assert.EndsWith($"/admin/pacientes/{AdministracionApiFalsa.PacienteId}", nav.Uri));
        Assert.Equal(1, _api.Actualizaciones);
    }

    [Fact]
    public void Si_falla_la_carga_del_paciente_muestra_el_error()
    {
        _api.Error = new ApiException(HttpStatusCode.NotFound, "El paciente no existe.");

        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains("El paciente no existe.", cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Sin_salas_avisa_y_no_muestra_el_formulario()
    {
        _api.Salas.Clear();

        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains("No hay salas registradas.", cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Cancelar_vuelve_al_detalle()
    {
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<EditarPaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForElement("#sala");

        cut.ClicHastaNavegar("Cancelar", nav, $"/admin/pacientes/{AdministracionApiFalsa.PacienteId}");
    }
}
