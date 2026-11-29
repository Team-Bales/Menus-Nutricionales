using System.Net;
using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Reportes;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas bUnit de las seis páginas de reportes (#91): datos, filtros, orden y exportación.</summary>
public sealed class ReportesPagesTests : BunitContext
{
    private ReportesApiFalsa _reportes = null!;

    private void Configurar(
        string rol = RolesDeUsuario.Admin,
        string? entidadId = null,
        CatalogoApiFalsa? catalogo = null)
    {
        var autenticacion = AddAuthorization().SetAuthorized("usuario@centro.test").SetRoles(rol);
        if (entidadId is not null)
        {
            autenticacion.SetClaims(new Claim(ClaimsDeSesion.EntidadId, entidadId));
        }

        Services.AddSingleton<ICatalogoApi>(catalogo ?? new CatalogoApiFalsa());
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa());
        Services.AddSingleton<IMenusApi>(new MenusApiFalsa());
        _reportes = new ReportesApiFalsa();
        Services.AddSingleton<IReportesApi>(_reportes);
    }

    [Fact]
    public void El_reporte_de_menus_muestra_la_tabla_y_el_grafico_con_el_orden_inicial()
    {
        Configurar();

        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ana Pérez", cut.Markup);
            Assert.Contains("Alimentos declarados por menú", cut.Markup);
        });
        Assert.Equal(CatalogoApiFalsa.DietaId, _reportes.UltimaConsultaMenus!.Value.DietaId);
        Assert.Equal(new OrdenDeReporte("fechaCreacion", "desc"), _reportes.UltimaConsultaMenus.Value.Orden);
    }

    [Fact]
    public void Pulsar_una_cabecera_ordena_por_esa_columna_y_alterna_la_direccion()
    {
        Configurar();
        var cut = Render<ReportesMenusAutomaticos>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Creador")).Click();
        cut.WaitForAssertion(() => Assert.Equal(new OrdenDeReporte("creador", "asc"), _reportes.UltimaConsultaMenus!.Value.Orden));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Creador")).Click();
        cut.WaitForAssertion(() => Assert.Equal(new OrdenDeReporte("creador", "desc"), _reportes.UltimaConsultaMenus!.Value.Orden));
    }

    [Fact]
    public void El_boton_exportar_pdf_abre_el_dialogo_de_impresion()
    {
        Configurar();
        JSInterop.SetupVoid("window.print");
        var cut = Render<ReportesMenusAutomaticos>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Exportar PDF")).Click();

        cut.WaitForAssertion(() =>
            Assert.Contains(JSInterop.Invocations, invocacion => invocacion.Identifier == "window.print"));
    }

    [Fact]
    public void El_reporte_de_alimentos_usa_el_top_elegido()
    {
        Configurar();
        var cut = Render<ReportesAlimentosMasUsados>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.Equal(10, _reportes.UltimaConsultaAlimentos!.Value.Top);

        cut.Find("#top").Change("5");

        cut.WaitForAssertion(() => Assert.Equal(5, _reportes.UltimaConsultaAlimentos!.Value.Top));
        Assert.Contains("Menús finales que lo contienen", cut.Markup);
    }

    [Fact]
    public void Un_nutricionista_ve_sus_dictamenes_sin_selector_de_revisor()
    {
        Configurar(RolesDeUsuario.Nutricionista, ReportesApiFalsa.RevisorId.ToString());

        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Contains("Cumple", cut.Markup));
        Assert.Equal(ReportesApiFalsa.RevisorId, _reportes.UltimaConsultaDictamenes!.Value.RevisorId);
        Assert.Empty(cut.FindAll("#revisor"));
        Assert.Contains("Resultado de los dictámenes", cut.Markup);
    }

    [Fact]
    public void El_admin_elige_el_revisor_de_los_dictamenes()
    {
        Configurar();

        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("#revisor")));
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, _reportes.UltimaConsultaDictamenes!.Value.RevisorId);
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Assert.NotNull(cut.Find("#revisor"));
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, _reportes.UltimaConsultaDictamenes!.Value.RevisorId);
    }

    [Fact]
    public void El_reporte_de_desempeno_carga_los_menus_de_la_dieta()
    {
        Configurar();

        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.Equal(ReportesApiFalsa.MenuId, _reportes.UltimaConsultaDesempeno!.Value.MenuId);
        Assert.Contains("Menú del", cut.Markup);
        Assert.Contains("Tasa de aceptación por ítem", cut.Markup);
    }

    [Fact]
    public void La_comparacion_pide_al_menos_dos_dietas()
    {
        Configurar();

        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Contains("Se necesitan al menos dos dietas", cut.Markup));
    }

    [Fact]
    public void La_comparacion_ordena_cada_tabla_por_su_columna()
    {
        var catalogo = new CatalogoApiFalsa();
        catalogo.Dietas.Add(new(Guid.NewGuid(), "Dieta blanda", CatalogoApiFalsa.Programa, 1, 0));
        Configurar(catalogo: catalogo);

        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Contains("Distribución por grupo nutricional", cut.Markup));
        cut.FindAll("button").First(boton => boton.TextContent.Contains("Porcentaje")).Click();

        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("porcentaje", "asc"), _reportes.UltimaComparacion!.Value.Grupos));
    }

    [Fact]
    public void La_correlacion_aplica_el_minimo_de_consumos_y_el_periodo()
    {
        Configurar();
        var cut = Render<ReportesCorrelacionNutricional>();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        Assert.Equal(1, _reportes.UltimaCorrelacion!.Value.Minimo);

        cut.Find("#desde").Change("2026-11-01");
        cut.Find("#minimo").Change("2");
        cut.FindAll("button").Single(boton => boton.TextContent == "Generar").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, _reportes.UltimaCorrelacion!.Value.Minimo);
            Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), _reportes.UltimaCorrelacion.Value.Desde!.Value);
        });
    }

    [Fact]
    public void Un_error_de_la_api_se_muestra_en_la_pagina()
    {
        Configurar();
        _reportes.Error = new ApiException(HttpStatusCode.NotFound, "La dieta no existe.");

        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Contains("La dieta no existe.", cut.Markup));
    }
}
