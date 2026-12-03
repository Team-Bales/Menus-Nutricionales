using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de la edición de nutricionistas desde la administración (#396).</summary>
public sealed class EditarNutricionistaTests : BunitContext
{
    private readonly AdministracionApiFalsa _api = new();
    private readonly CatalogoApiFalsa _catalogo = new();

    public EditarNutricionistaTests()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Services.AddSingleton<IAdministracionApi>(_api);
        Services.AddSingleton<ICatalogoApi>(_catalogo);
    }

    [Fact]
    public void Precarga_los_datos_y_guarda_los_cambios()
    {
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<EditarNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForElement("#especialidad");

        Assert.Equal("Ana Pérez", cut.Find("#nombre").GetAttribute("value"));

        cut.Find("#nombre").Change("Ana Gómez");
        cut.Find("#especialidad").Change(CatalogoApiFalsa.Especialidad.ToString());
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.EndsWith($"/admin/nutricionistas/{AdministracionApiFalsa.NutricionistaId}", nav.Uri));
        var (id, formulario) = _api.NutricionistaActualizado!.Value;
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, id);
        Assert.Equal("Ana Gómez", formulario.Nombre);
        Assert.Equal(CatalogoApiFalsa.Especialidad, formulario.EspecialidadId);
    }

    [Fact]
    public void Valida_el_nombre_y_la_especialidad_antes_de_enviar()
    {
        var cut = Render<EditarNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForElement("#especialidad");

        cut.Find("#nombre").Change(string.Empty);
        cut.Find("#especialidad").Change(Guid.Empty.ToString());
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("El nombre es obligatorio.", cut.Markup);
            Assert.Contains("Elige una especialidad.", cut.Markup);
        });
        Assert.Null(_api.NutricionistaActualizado);
    }

    [Fact]
    public void Los_errores_422_de_la_api_se_muestran_junto_al_campo()
    {
        _api.ErrorAlActualizar = new ApiException(
            HttpStatusCode.UnprocessableEntity,
            "Los datos enviados no son válidos.",
            null,
            new Dictionary<string, string[]> { ["Nombre"] = ["El nombre no puede superar 150 caracteres."] });
        var cut = Render<EditarNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForElement("#especialidad");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("El nombre no puede superar 150 caracteres.", cut.Find("#nombre ~ .validation-message").TextContent.Trim());
            Assert.Equal("Los datos enviados no son válidos.", cut.Find("[role=alert]").TextContent.Trim());
        });
        Assert.Equal("Ana Pérez", cut.Find("#nombre").GetAttribute("value"));
    }

    [Fact]
    public void Sin_servidor_muestra_el_aviso_de_conexion()
    {
        _api.ErrorDeConexionAlActualizar = new HttpRequestException("sin red");
        var cut = Render<EditarNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForElement("#especialidad");

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Sin_servidor_al_cargar_muestra_el_aviso_de_conexion()
    {
        _catalogo.ErrorAlCargarNomencladores = new HttpRequestException("sin red");

        var cut = Render<EditarNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Un_doble_envio_no_guarda_dos_veces()
    {
        var pausa = new TaskCompletionSource();
        _api.PausaAlActualizar = pausa;
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<EditarNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForElement("#especialidad");

        cut.Find("form").Submit();
        cut.Find("form").Submit();
        pausa.SetResult();

        cut.WaitForAssertion(() => Assert.EndsWith($"/admin/nutricionistas/{AdministracionApiFalsa.NutricionistaId}", nav.Uri));
        Assert.Equal(1, _api.Actualizaciones);
    }

    [Fact]
    public void Si_no_cargan_las_especialidades_no_muestra_el_formulario()
    {
        _catalogo.ErrorAlCargarNomencladores =
            new ApiException(HttpStatusCode.InternalServerError, "No se pudieron cargar las especialidades.");

        var cut = Render<EditarNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar las especialidades.", cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Sin_especialidades_avisa_y_no_muestra_el_formulario()
    {
        _catalogo.Especialidades.Clear();

        var cut = Render<EditarNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));

        cut.WaitForAssertion(() => Assert.Contains("No hay especialidades registradas.", cut.Markup));
        Assert.Empty(cut.FindAll("form"));
    }

    [Fact]
    public void Cancelar_vuelve_al_detalle()
    {
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<EditarNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForElement("#especialidad");

        cut.ClicHastaNavegar("Cancelar", nav, $"/admin/nutricionistas/{AdministracionApiFalsa.NutricionistaId}");
    }
}
