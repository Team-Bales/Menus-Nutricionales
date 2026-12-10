using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas del detalle y autorizaciones de un nutricionista del issue #76.</summary>
public sealed class DetalleNutricionistaTests : BunitContext
{
    public DetalleNutricionistaTests() => AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);

    [Fact]
    public void Muestra_las_dietas_autorizadas_y_permite_revocarlas()
    {
        var api = new AdministracionApiFalsa();
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.FindAll("button").Single(b => b.TextContent == "Revocar").Click();

        cut.WaitForAssertion(() => Assert.Equal((AdministracionApiFalsa.NutricionistaId, CatalogoApiFalsa.DietaId), api.UltimaRevocacion));
    }

    [Fact]
    public void Autorizar_envia_la_dieta_seleccionada()
    {
        var api = new AdministracionApiFalsa { Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, false, []) };
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Autorizar dieta", cut.Markup));

        cut.Find("#dieta").Change(CatalogoApiFalsa.DietaId.ToString());
        cut.FindAll("button").Single(b => b.TextContent == "Autorizar dieta").Click();

        cut.WaitForAssertion(() => Assert.Equal((AdministracionApiFalsa.NutricionistaId, CatalogoApiFalsa.DietaId), api.UltimaAutorizacion));
    }

    [Fact]
    public void Autorizar_sin_dieta_muestra_la_validacion()
    {
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa());
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        // Se repite el clic por si la página se repinta justo antes y el clic cae en un manejador viejo; sin dieta
        // elegida no se envía nada, así que repetirlo es inocuo.
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent == "Autorizar dieta").Click();
            Assert.Contains("Selecciona una dieta.", cut.Markup);
        });
    }

    [Fact]
    public void Designar_jefe_envia_la_operacion_y_refresca_el_detalle()
    {
        var api = new AdministracionApiFalsa();
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Designar jefe", cut.Markup));

        cut.FindAll("button").Single(b => b.TextContent == "Designar jefe").Click();

        cut.WaitForAssertion(() => Assert.Equal(AdministracionApiFalsa.NutricionistaId, api.UltimoJefe));
    }

    [Fact]
    public void El_admin_ve_el_enlace_para_editar()
    {
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa());
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Editar", cut.Markup));

        var enlace = cut.FindAll("a").Single(a => a.TextContent.Trim() == "Editar");

        Assert.Equal($"admin/nutricionistas/{AdministracionApiFalsa.NutricionistaId}/editar", enlace.GetAttribute("href"));
    }

    [Fact]
    public void Volver_navega_al_listado()
    {
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa());
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Volver a nutricionistas", cut.Markup));

        cut.ClicHastaNavegar("Volver a nutricionistas", nav, "/admin/nutricionistas");
    }

    [Fact]
    public void Jefe_sin_dietas_muestra_la_insignia_y_el_estado_vacio()
    {
        var api = new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, true, []),
        };
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Jefe de nutrición", cut.Markup);
            Assert.Contains("No tiene dietas autorizadas.", cut.Markup);
        });
    }

    [Fact]
    public void Retirar_jefatura_pide_confirmacion_y_recarga_el_detalle()
    {
        var api = new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, true, []),
        };
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Retirar jefatura", cut.Markup));

        cut.FindAll("button").Single(b => b.TextContent == "Retirar jefatura").Click();
        cut.WaitForAssertion(() => Assert.Contains("sus validaciones anteriores se conservarán", cut.Markup));
        cut.FindAll("button").Single(b => b.TextContent == "Sí, retirar jefatura").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(AdministracionApiFalsa.NutricionistaId, api.UltimoJefeRetirado);
            Assert.DoesNotContain("Jefe de nutrición", cut.Markup);
        });
    }

    [Fact]
    public async Task Un_doble_clic_al_retirar_jefatura_solo_envia_una_solicitud()
    {
        var pausa = new TaskCompletionSource();
        var api = new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, true, []),
            PausaAlRetirarJefe = pausa,
        };
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Retirar jefatura", cut.Markup));

        cut.FindAll("button").Single(b => b.TextContent == "Retirar jefatura").Click();
        var confirmar = cut.FindAll("button").Single(b => b.TextContent == "Sí, retirar jefatura");
        confirmar.Click();
        cut.WaitForAssertion(() => Assert.True(cut.FindAll("button").Single(b => b.TextContent == "Sí, retirar jefatura").HasAttribute("disabled")));

        await cut.InvokeAsync(() => confirmar.TriggerEventAsync("onclick", new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));
        Assert.Equal(1, api.RetirosDeJefatura);

        pausa.SetResult();
        cut.WaitForAssertion(() => Assert.DoesNotContain("Jefe de nutrición", cut.Markup));
        Assert.Equal(1, api.RetirosDeJefatura);
    }

    [Fact]
    public void Cancelar_retiro_de_jefatura_conserva_el_cargo_y_no_llama_a_la_api()
    {
        var api = new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, true, []),
        };
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Retirar jefatura", cut.Markup));

        cut.FindAll("button").Single(b => b.TextContent == "Retirar jefatura").Click();
        cut.FindAll("button").Single(b => b.TextContent == "No, conservarla").Click();

        Assert.Null(api.UltimoJefeRetirado);
        Assert.Contains("Jefe de nutrición", cut.Markup);
        Assert.DoesNotContain("Sí, retirar jefatura", cut.Markup);
    }

    [Fact]
    public void Error_al_retirar_jefatura_se_muestra_y_permite_reintentar()
    {
        var api = new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, true, []),
            ErrorAlRetirarJefe = ErrorDePrueba.Conflicto("No se pudo retirar la jefatura."),
        };
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));
        cut.WaitForAssertion(() => Assert.Contains("Retirar jefatura", cut.Markup));

        cut.FindAll("button").Single(b => b.TextContent == "Retirar jefatura").Click();
        cut.FindAll("button").Single(b => b.TextContent == "Sí, retirar jefatura").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("No se pudo retirar la jefatura.", cut.Markup);
            Assert.Contains("Sí, retirar jefatura", cut.Markup);
        });
    }

    [Fact]
    public void Error_al_cargar_se_muestra_de_forma_legible()
    {
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa { Error = ErrorDePrueba.Conflicto("No se pudo cargar el nutricionista.") });
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));

        cut.WaitForAssertion(() => Assert.Contains("No se pudo cargar el nutricionista.", cut.Markup));
    }

    [Fact]
    public void Dieta_y_especialidad_desconocidas_se_muestran_con_guion()
    {
        var api = new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", Guid.NewGuid(), false, [new(Guid.NewGuid())]),
        };
        Services.AddSingleton<IAdministracionApi>(api);
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetalleNutricionista>(ps => ps.Add(p => p.Id, AdministracionApiFalsa.NutricionistaId));

        cut.WaitForAssertion(() => Assert.Equal(2, cut.Markup.Split('—').Length - 1));
    }
}
