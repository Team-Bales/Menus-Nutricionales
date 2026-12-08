using System;
using System.Net;
using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Administracion;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas del detalle de paciente del issue #77.</summary>
public sealed class DetallePacienteTests : BunitContext
{
    public DetallePacienteTests()
    {
        // MenusDelPaciente (renderizado por DetallePaciente) depende de TimeProvider desde el #473.
        Services.AddSingleton(TimeProvider.System);
    }

    [Fact]
    public void Muestra_los_datos_las_dietas_y_permite_inscribir()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa
        {
            DetalleDelPaciente = new(
                AdministracionApiFalsa.PacienteId,
                "Yudivián Almeida",
                45,
                new(AdministracionApiFalsa.SalaId, "Sala 101"),
                []),
        };
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Yudivián Almeida", cut.Markup);
            Assert.Contains("Sala 101", cut.Markup);
            Assert.Contains("Dieta basal", cut.Markup);
        });
        EsperarMenus(cut);

        cut.Find("#dieta").Change(CatalogoApiFalsa.DietaId.ToString());
        cut.FindAll("button").Single(b => b.TextContent == "Inscribir en dieta").Click();

        cut.WaitForAssertion(() => Assert.Equal(
            (AdministracionApiFalsa.PacienteId, CatalogoApiFalsa.DietaId),
            api.UltimaInscripcion));
        cut.WaitForAssertion(() => Assert.Contains("Paciente inscrito en la dieta.", cut.Markup));
    }

    [Fact]
    public void Inscribir_en_una_dieta_ya_inscrita_avisa_sin_llamar_a_la_api()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa();
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        EsperarMenus(cut);

        cut.Find("#dieta").Change(CatalogoApiFalsa.DietaId.ToString());
        cut.FindAll("button").Single(b => b.TextContent == "Inscribir en dieta").Click();

        cut.WaitForAssertion(() => Assert.Contains("El paciente ya está inscrito en esa dieta.", cut.Markup));
        Assert.Null(api.UltimaInscripcion);
    }

    [Fact]
    public void Solo_el_admin_puede_desinscribir()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa();
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        EsperarMenus(cut);
        cut.FindAll("button").Single(b => b.TextContent == "Desinscribir").Click();

        cut.WaitForAssertion(() => Assert.Equal(
            (AdministracionApiFalsa.PacienteId, CatalogoApiFalsa.DietaId),
            api.UltimaDesinscripcion));
    }

    [Fact]
    public void El_admin_ve_el_enlace_para_editar()
    {
        ComoAdmin();
        Servicios(new AdministracionApiFalsa());

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Editar", cut.Markup));

        var enlace = cut.FindAll("a").Single(a => a.TextContent.Trim() == "Editar");

        Assert.Equal($"admin/pacientes/{AdministracionApiFalsa.PacienteId}/editar", enlace.GetAttribute("href"));
    }

    [Fact]
    public void Un_nutricionista_no_ve_el_enlace_para_editar()
    {
        ComoNutricionista();
        Servicios(new AdministracionApiFalsa());

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        Assert.DoesNotContain(cut.FindAll("a"), a => a.TextContent.Trim() == "Editar");
    }

    [Fact]
    public void Un_nutricionista_no_ve_el_boton_de_desinscribir()
    {
        ComoNutricionista();
        Servicios(new AdministracionApiFalsa());

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent == "Desinscribir");
        Assert.Contains(cut.FindAll("button"), b => b.TextContent == "Inscribir en dieta");
    }

    [Fact]
    public void Un_nutricionista_no_ve_un_paciente_ajeno_a_sus_dietas()
    {
        ComoNutricionista();
        var api = new AdministracionApiFalsa
        {
            Detalle = new(
                AdministracionApiFalsa.NutricionistaId,
                "Ana Pérez",
                CatalogoApiFalsa.Especialidad,
                false,
                [new(Guid.NewGuid())]),
        };
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains("Este paciente no pertenece a las dietas que atiendes.", cut.Markup));
        Assert.DoesNotContain("Yudivián Almeida", cut.Markup);

        // Tampoco gestiona su consentimiento para la IA, como en la API (#478).
        Assert.Empty(cut.FindAll("#consentimiento-ia"));
        Assert.DoesNotContain("Consentimiento para el soporte de IA", cut.Markup);
    }

    [Fact]
    public void El_nutricionista_que_atiende_al_paciente_gestiona_su_consentimiento()
    {
        // #478: lo atiende porque está autorizado en una de sus dietas; la API le deja registrarlo y revocarlo.
        ComoNutricionista();
        var api = new AdministracionApiFalsa();
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Sin registrar", cut.Markup));
        EsperarMenus(cut);

        cut.Find("#consentimiento-ia").Click();

        cut.WaitForAssertion(() => Assert.Contains("Consentimiento para la IA registrado.", cut.Markup));
        Assert.Equal(1, api.RegistrosDeConsentimiento);
    }

    [Fact]
    public void Un_error_de_la_api_se_muestra()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa { Error = new(HttpStatusCode.NotFound, "El paciente no existe.") };
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains("El paciente no existe.", cut.Markup));
    }

    [Fact]
    public void Inscribir_sin_elegir_dieta_muestra_un_error()
    {
        ComoAdmin();
        Servicios(new AdministracionApiFalsa());

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        EsperarMenus(cut);

        cut.FindAll("button").Single(b => b.TextContent == "Inscribir en dieta").Click();

        cut.WaitForAssertion(() => Assert.Contains("Selecciona una dieta.", cut.Markup));
    }

    [Fact]
    public void Un_error_al_inscribir_se_muestra_junto_al_detalle()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa
        {
            DetalleDelPaciente = new(
                AdministracionApiFalsa.PacienteId,
                "Yudivián Almeida",
                45,
                new(AdministracionApiFalsa.SalaId, "Sala 101"),
                []),
        };
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        EsperarMenus(cut);

        api.ErrorAlInscribir = new(HttpStatusCode.Conflict, "No se pudo inscribir.");
        cut.Find("#dieta").Change(CatalogoApiFalsa.DietaId.ToString());
        cut.FindAll("button").Single(b => b.TextContent == "Inscribir en dieta").Click();

        cut.WaitForAssertion(() => Assert.Contains("No se pudo inscribir.", cut.Markup));
        Assert.Contains("Yudivián Almeida", cut.Markup);
    }

    [Fact]
    public void Sin_dietas_en_el_catalogo_no_muestra_el_selector()
    {
        ComoAdmin();
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa());
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa { Dietas = [] });
        Services.AddSingleton<IMenusApi>(new MenusApiFalsa());
        Services.AddSingleton<IValoracionesApi>(new ValoracionesApiFalsa());

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains("No hay dietas registradas.", cut.Markup));
        Assert.Empty(cut.FindAll("#dieta"));
    }

    [Fact]
    public void Un_nutricionista_sin_entidad_id_no_puede_abrir_el_paciente()
    {
        AddAuthorization().SetAuthorized("nutri@centro.test").SetRoles(RolesDeUsuario.Nutricionista);
        Servicios(new AdministracionApiFalsa());

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains("La sesión no identifica al nutricionista.", cut.Markup));
    }

    [Fact]
    public void Volver_navega_al_listado_de_pacientes()
    {
        ComoAdmin();
        Servicios(new AdministracionApiFalsa());
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Volver a pacientes", cut.Markup));
        EsperarMenus(cut);

        cut.ClicHastaNavegar("Volver a pacientes", nav, "/admin/pacientes");
    }

    /// <summary>
    /// Espera a que la sección de menús asignados (#390) termine de cargar: al hacerlo vuelve a pintar la página, y un
    /// clic anterior quedaría sobre un manejador que ya no existe.
    /// </summary>
    private static void EsperarMenus(IRenderedComponent<DetallePaciente> cut)
        => cut.WaitForAssertion(() =>
        {
            Assert.Contains("Menús asignados", cut.Markup);
            Assert.DoesNotContain("loading-state", cut.Markup);
        });

    private void Servicios(AdministracionApiFalsa api, MenusApiFalsa? menus = null, ValoracionesApiFalsa? valoraciones = null)
    {
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        Services.AddSingleton<IMenusApi>(menus ?? new MenusApiFalsa());
        Services.AddSingleton<IValoracionesApi>(valoraciones ?? new ValoracionesApiFalsa());
        // MenusDelPaciente (renderizado por DetallePaciente) depende de TimeProvider desde el #473.
        Services.AddSingleton(TimeProvider.System);
    }

    [Fact]
    public void Muestra_las_valoraciones_del_paciente_y_el_admin_no_las_registra()
    {
        ComoAdmin();
        var menus = new MenusApiFalsa { MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenusApiFalsa.OtroMenuId)] };
        var valoraciones = new ValoracionesApiFalsa
        {
            DelPaciente = [ValoracionesApiFalsa.Nueva(MenusApiFalsa.OtroMenuId, DateTime.UtcNow)],
        };
        Servicios(new AdministracionApiFalsa(), menus, valoraciones);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains("Lucía Pérez", cut.Find("#valoraciones-del-paciente").TextContent));
        Assert.Empty(cut.FindAll("#formulario-valoracion"));
    }

    [Fact]
    public void El_nutricionista_puede_valorar_el_menu_que_acaba_de_asignar()
    {
        ComoNutricionista();
        var menus = new MenusApiFalsa();
        Servicios(new AdministracionApiFalsa(), menus);
        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForElement("#menu-a-asignar");
        EsperarMenus(cut);

        cut.Find("#menu-a-asignar").Change(MenusApiFalsa.OtroMenuId.ToString());
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Asignar").Click();

        cut.WaitForAssertion(() => Assert.Contains("Menú asignado.", cut.Markup));
        cut.WaitForAssertion(() => Assert.Contains(
            cut.FindAll("#menu-a-valorar option"), o => o.GetAttribute("value") == MenusApiFalsa.OtroMenuId.ToString()));
    }

    [Fact]
    public void El_nutricionista_gestiona_los_menus_solo_de_las_dietas_que_atiende()
    {
        ComoNutricionista();
        var otraDieta = Guid.NewGuid();
        var api = new AdministracionApiFalsa
        {
            DetalleDelPaciente = new(AdministracionApiFalsa.PacienteId, "Yudivián Almeida", 45, new(AdministracionApiFalsa.SalaId, "Sala 101"),
                [new(CatalogoApiFalsa.DietaId, "Dieta basal"), new(otraDieta, "Dieta ajena")]),
        };
        var menus = new MenusApiFalsa();
        Servicios(api, menus);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForElement("#menu-a-asignar");
        Assert.Contains("Menús asignados", cut.Markup);
        Assert.Equal([CatalogoApiFalsa.DietaId], menus.DietasConsultadas);
    }

    [Fact]
    public void El_admin_ve_los_menus_asignados_sin_poder_asignar()
    {
        ComoAdmin();
        var menus = new MenusApiFalsa { MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenusApiFalsa.OtroMenuId)] };
        Servicios(new AdministracionApiFalsa(), menus);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Contains("Guiso", cut.Markup));
        Assert.Empty(cut.FindAll("#menu-a-asignar"));
        Assert.Empty(menus.DietasConsultadas);
    }

    [Fact]
    public void Muestra_el_consentimiento_sin_registrar_y_permite_otorgarlo()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa();
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Sin registrar", cut.Markup));
        EsperarMenus(cut);

        Assert.Equal("Registrar consentimiento", cut.Find("#consentimiento-ia").TextContent.Trim());
        cut.Find("#consentimiento-ia").Click();

        cut.WaitForAssertion(() => Assert.Contains("Consentimiento para la IA registrado.", cut.Markup));
        Assert.Equal(1, api.RegistrosDeConsentimiento);
        Assert.Contains("Otorgado", cut.Markup);
        Assert.Equal("Revocar consentimiento", cut.Find("#consentimiento-ia").TextContent.Trim());
    }

    [Fact]
    public void Muestra_el_consentimiento_otorgado_y_permite_revocarlo()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa
        {
            DetalleDelPaciente = new(
                AdministracionApiFalsa.PacienteId,
                "Yudivián Almeida",
                45,
                new(AdministracionApiFalsa.SalaId, "Sala 101"),
                [new(CatalogoApiFalsa.DietaId, "Dieta basal")],
                new ConsentimientoIAPaciente(true, DateTime.UtcNow, Guid.NewGuid(), "nutri@centro.test")),
        };
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Otorgado", cut.Markup));
        EsperarMenus(cut);

        cut.Find("#consentimiento-ia").Click();

        cut.WaitForAssertion(() => Assert.Contains("Consentimiento para la IA revocado.", cut.Markup));
        Assert.Equal(1, api.RevocacionesDeConsentimiento);
        Assert.Contains("No otorgado", cut.Markup);
    }

    [Fact]
    public void Un_error_al_registrar_el_consentimiento_se_muestra()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa
        {
            ErrorAlRegistrarConsentimiento = new(HttpStatusCode.InternalServerError, "No se pudo registrar."),
        };
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));
        cut.WaitForAssertion(() => Assert.Contains("Registrar consentimiento", cut.Markup));
        EsperarMenus(cut);

        cut.Find("#consentimiento-ia").Click();

        cut.WaitForAssertion(() => Assert.Contains("No se pudo registrar.", cut.Markup));
        Assert.Equal(1, api.RegistrosDeConsentimiento);
    }

    private void ComoAdmin()
        => AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);

    private void ComoNutricionista()
        => AddAuthorization().SetAuthorized("nutri@centro.test")
            .SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims(new Claim("entidad_id", AdministracionApiFalsa.NutricionistaId.ToString()));

    [Fact]
    public void Mientras_carga_usa_el_estado_de_carga_compartido()
    {
        ComoAdmin();
        var api = new AdministracionApiFalsa { PausaAlObtenerPaciente = new TaskCompletionSource() };
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        Assert.Contains("loading-state", cut.Markup);
        api.PausaAlObtenerPaciente.SetResult();
    }

    public static TheoryData<ConsentimientoIAPaciente?, string, string> EstadosDelConsentimiento => new()
    {
        { null, "Sin registrar (equivale a no autorizado)", "Registrar consentimiento" },
        { new(false, null, null, null), "Sin registrar (equivale a no autorizado)", "Registrar consentimiento" },
        { new(false, new DateTime(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc), Guid.NewGuid(), null), "No otorgado", "Registrar consentimiento" },
        { new(true, new DateTime(2026, 11, 3, 12, 0, 0, DateTimeKind.Utc), Guid.NewGuid(), null), "Otorgado", "Revocar consentimiento" },
    };

    [Theory]
    [MemberData(nameof(EstadosDelConsentimiento))]
    public void La_tarjeta_muestra_cada_estado_del_consentimiento_sin_registrador_conocido(
        ConsentimientoIAPaciente? consentimiento, string estado, string accion)
    {
        var api = new AdministracionApiFalsa();
        api.DetalleDelPaciente = api.DetalleDelPaciente with { ConsentimientoIA = consentimiento };
        ComoAdmin();
        Servicios(api);

        var cut = Render<DetallePaciente>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.PacienteId));

        cut.WaitForAssertion(() => Assert.Equal(accion, cut.Find("#consentimiento-ia").TextContent.Trim()));
        Assert.Contains(estado, cut.Markup);
        Assert.DoesNotContain("registrado por", cut.Markup);
    }
}
