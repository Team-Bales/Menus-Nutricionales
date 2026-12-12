using System.Net;
using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Administracion;
using Menus.Client.GestionDeMenus;
using Menus.Client.Pages;
using Menus.Client.Reportes;
using Menus.Client.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Pruebas bUnit de las páginas de reportes (#91): datos, filtros, orden, estados vacíos, errores y exportación.
/// </summary>
public sealed class ReportesPagesTests : BunitContext
{
    private CatalogoApiFalsa _catalogo = null!;
    private AdministracionApiFalsa _administracion = null!;
    private MenusApiFalsa _menus = null!;
    private ReportesApiFalsa _reportes = null!;

    private void Configurar(string rol = RolesDeUsuario.Admin, string? entidadId = null)
    {
        var autenticacion = AddAuthorization().SetAuthorized("usuario@centro.test").SetRoles(rol);
        if (entidadId is not null)
        {
            autenticacion.SetClaims(new Claim(ClaimsDeSesion.EntidadId, entidadId));
        }

        _catalogo = new CatalogoApiFalsa();
        _administracion = new AdministracionApiFalsa();

        // El selector de revisores de C3 solo ofrece jefes de nutrición (#472).
        _administracion.Nutricionistas = [new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, true)];
        _menus = new MenusApiFalsa();
        _reportes = new ReportesApiFalsa();
        Services.AgregarCatalogo(_catalogo);
        Services.AddSingleton<IAdministracionApi>(_administracion);
        Services.AddSingleton<IMenusApi>(_menus);
        Services.AddSingleton<IReportesApi>(_reportes);
    }

    private static void AgregarSegundaDieta(CatalogoApiFalsa catalogo)
        => catalogo.Dietas.Add(new(Guid.Parse("12121212-1212-1212-1212-121212121212"), "Dieta blanda",
            CatalogoApiFalsa.Programa, 2, 0));

    // ------------------------------------------------------------
    // Portada
    // ------------------------------------------------------------

    [Fact]
    public void La_portada_enlaza_los_seis_reportes()
    {
        var cut = Render<PaginaDeReportes>();

        foreach (var ruta in new[]
        {
            "reportes/menus-automaticos", "reportes/alimentos-mas-usados", "reportes/dictamenes",
            "reportes/desempeno-menu", "reportes/comparacion-dietas", "reportes/correlacion-nutricional",
        })
        {
            Assert.Contains(ruta, cut.Markup);
        }
    }

    // ------------------------------------------------------------
    // Reporte 1: menús automáticos
    // ------------------------------------------------------------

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
        Assert.Equal(new OrdenDeReporte("fechaCreacion", "desc"), _reportes.UltimaConsultaMenus!.Value.Orden);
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
    public void Cambiar_de_dieta_vuelve_a_pedir_el_reporte()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        var cut = Render<ReportesMenusAutomaticos>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        cut.Find("#dieta").Change(_catalogo.Dietas[1].Id.ToString());

        cut.WaitForAssertion(() =>
            Assert.Equal(_catalogo.Dietas[1].Id, _reportes.UltimaConsultaMenus!.Value.DietaId));
    }

    [Fact]
    public void El_reporte_de_menus_muestra_el_estado_vacio()
    {
        Configurar();
        _reportes.Menus.Clear();
        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("La dieta no tiene menús automáticos.", cut.Markup);
            Assert.Contains("No hay datos para graficar.", cut.Markup);
        });
    }

    [Fact]
    public void El_reporte_de_menus_muestra_el_error_de_la_api()
    {
        Configurar();
        _reportes.Error = new ApiException(HttpStatusCode.NotFound, "La dieta no existe.");
        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Contains("La dieta no existe.", cut.Markup));
    }

    [Fact]
    public void El_reporte_de_menus_muestra_el_error_de_conexion()
    {
        Configurar();
        _reportes.Error = new HttpRequestException("sin red");
        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Sin_dietas_el_reporte_de_menus_avisa()
    {
        Configurar();
        _catalogo.Dietas.Clear();
        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Contains("No hay dietas registradas.", cut.Markup));
    }

    [Fact]
    public void Un_error_al_cargar_las_dietas_se_muestra()
    {
        Configurar();
        _catalogo.ErrorAlCargarDieta = new ApiException(HttpStatusCode.InternalServerError, "Catálogo caído.");
        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Contains("Catálogo caído.", cut.Markup));
    }

    [Fact]
    public void Un_error_de_conexion_al_cargar_las_dietas_se_muestra()
    {
        Configurar();
        _catalogo.ErrorDeConexion = new HttpRequestException("sin red");
        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Elegir_una_dieta_vacia_en_menus_no_vuelve_a_pedir_el_reporte()
    {
        Configurar();
        var cut = Render<ReportesMenusAutomaticos>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        var antes = _reportes.UltimaConsultaMenus;

        cut.Find("#dieta").Change(string.Empty);

        cut.WaitForAssertion(() => Assert.Equal(antes, _reportes.UltimaConsultaMenus));
    }

    // ------------------------------------------------------------
    // Reporte 2: alimentos más usados
    // ------------------------------------------------------------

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

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    public void Un_top_que_no_es_un_numero_avisa_y_no_consulta(string top)
    {
        // #516: antes se volvía a consultar con el valor anterior sin avisar.
        Configurar();
        var cut = Render<ReportesAlimentosMasUsados>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        var consultas = _reportes.ConsultasDeAlimentos;

        cut.Find("#top").Change(top);

        cut.WaitForAssertion(() => Assert.Contains("La cantidad tiene que ser un número entero.", cut.Markup));
        Assert.Equal(consultas, _reportes.ConsultasDeAlimentos);

        cut.Find("#top").Change("5");

        cut.WaitForAssertion(() => Assert.Equal(5, _reportes.UltimaConsultaAlimentos!.Value.Top));
        Assert.DoesNotContain("La cantidad tiene que ser un número entero.", cut.Markup);
    }

    [Fact]
    public void El_top_se_limita_al_rango_permitido()
    {
        Configurar();
        var cut = Render<ReportesAlimentosMasUsados>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("#top").Change("0");
        cut.WaitForAssertion(() => Assert.Equal(1, _reportes.UltimaConsultaAlimentos!.Value.Top));

        cut.Find("#top").Change("50");
        cut.WaitForAssertion(() => Assert.Equal(20, _reportes.UltimaConsultaAlimentos!.Value.Top));
    }

    [Fact]
    public void El_reporte_de_alimentos_ordena_por_la_columna_pulsada()
    {
        Configurar();
        var cut = Render<ReportesAlimentosMasUsados>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Nivel calórico")).Click();

        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("nivelCalorico", "asc"), _reportes.UltimaConsultaAlimentos!.Value.Orden));
    }

    [Fact]
    public void El_reporte_de_alimentos_muestra_el_estado_vacio()
    {
        Configurar();
        _reportes.Alimentos.Clear();
        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() =>
            Assert.Contains("La dieta no tiene menús finales con alimentos.", cut.Markup));
    }

    [Fact]
    public void El_reporte_de_alimentos_muestra_el_error_de_la_api()
    {
        Configurar();
        _reportes.Error = new ApiException(HttpStatusCode.NotFound, "La dieta no existe.");
        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() => Assert.Contains("La dieta no existe.", cut.Markup));
    }

    [Fact]
    public void El_reporte_de_alimentos_muestra_el_error_de_conexion()
    {
        Configurar();
        _reportes.Error = new HttpRequestException("sin red");
        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Sin_dietas_el_reporte_de_alimentos_avisa()
    {
        Configurar();
        _catalogo.Dietas.Clear();
        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() => Assert.Contains("No hay dietas registradas.", cut.Markup));
    }

    [Fact]
    public void El_error_del_catalogo_afecta_al_reporte_de_alimentos()
    {
        Configurar();
        _catalogo.ErrorAlCargarDieta = new ApiException(HttpStatusCode.InternalServerError, "Catálogo caído.");
        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() => Assert.Contains("Catálogo caído.", cut.Markup));
    }

    [Fact]
    public void El_error_de_conexion_del_catalogo_afecta_al_reporte_de_alimentos()
    {
        Configurar();
        _catalogo.ErrorDeConexion = new HttpRequestException("sin red");
        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Elegir_una_dieta_vacia_en_alimentos_no_vuelve_a_pedir_el_reporte()
    {
        Configurar();
        var cut = Render<ReportesAlimentosMasUsados>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        var antes = _reportes.UltimaConsultaAlimentos;

        cut.Find("#dieta").Change(string.Empty);

        cut.WaitForAssertion(() => Assert.Equal(antes, _reportes.UltimaConsultaAlimentos));
    }

    // ------------------------------------------------------------
    // Reporte 3: dictámenes
    // ------------------------------------------------------------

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

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(cut.Find("#revisor"));
            Assert.Equal(AdministracionApiFalsa.NutricionistaId, _reportes.UltimaConsultaDictamenes!.Value.RevisorId);
            Assert.Contains("Ana Pérez", cut.Markup);
        });
    }

    [Fact]
    public void Un_nutricionista_sin_entidad_no_puede_ver_sus_dictamenes()
    {
        Configurar(RolesDeUsuario.Nutricionista);
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() =>
            Assert.Contains("La sesión no tiene un nutricionista asociado.", cut.Markup));
    }

    [Fact]
    public void Sin_nutricionistas_el_admin_no_puede_elegir_revisor()
    {
        Configurar();
        _administracion.Nutricionistas.Clear();
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Contains("No hay jefes de nutrición registrados.", cut.Markup));
    }

    [Fact]
    public void El_admin_ve_el_error_al_listar_los_nutricionistas()
    {
        Configurar();
        _administracion.Error = new ApiException(HttpStatusCode.InternalServerError, "Sin nutricionistas.");
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Contains("Sin nutricionistas.", cut.Markup));
    }

    [Fact]
    public void El_admin_ve_el_error_de_conexion_al_listar_los_nutricionistas()
    {
        Configurar();
        _administracion.ErrorDeConexionAlListarNutricionistas = new HttpRequestException("sin red");
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void El_admin_cambia_de_revisor_y_recarga()
    {
        Configurar();
        var otro = Guid.Parse("abababab-abab-abab-abab-abababababab");
        _administracion.Nutricionistas.Add(new(otro, "Luis García", CatalogoApiFalsa.Especialidad, true));
        var cut = Render<ReportesDictamenes>();

        // La carga inicial repinta la página: se espera a que termine y, si aun así el manejador del selector quedó
        // obsoleto entre buscarlo y cambiarlo (UnknownEventHandlerId), se repite el cambio.
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        cut.WaitForAssertion(() => cut.Find("#revisor").Change(otro.ToString()));

        cut.WaitForAssertion(
            () => Assert.Equal(otro, _reportes.UltimaConsultaDictamenes!.Value.RevisorId),
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void El_reporte_de_dictamenes_ordena_al_pulsar_una_cabecera()
    {
        Configurar(RolesDeUsuario.Nutricionista, ReportesApiFalsa.RevisorId.ToString());
        var cut = Render<ReportesDictamenes>();
        cut.WaitForAssertion(() => Assert.Contains("Cumple", cut.Markup));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Creador")).Click();

        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("creador", "asc"), _reportes.UltimaConsultaDictamenes!.Value.Orden));
    }

    [Fact]
    public void El_reporte_de_dictamenes_muestra_el_estado_vacio_y_la_torta_sin_datos()
    {
        Configurar(RolesDeUsuario.Nutricionista, ReportesApiFalsa.RevisorId.ToString());
        _reportes.Dictamenes.Clear();
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("El revisor no tiene dictámenes registrados.", cut.Markup);
            Assert.Contains("No hay datos para graficar.", cut.Markup);
        });
    }

    [Fact]
    public void La_torta_de_dictamenes_cuenta_aprobados_y_rechazados()
    {
        Configurar(RolesDeUsuario.Nutricionista, ReportesApiFalsa.RevisorId.ToString());
        _reportes.Dictamenes.Add(new(ReportesApiFalsa.MenuId, "Dieta basal", "Ana Pérez",
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, false, null, null));
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Aprobados", cut.Markup);
            Assert.Contains("Rechazados", cut.Markup);
            Assert.Contains("50 %", cut.Markup);
            Assert.Contains("Rechazado", cut.Markup);
        });
    }

    [Fact]
    public void El_reporte_de_dictamenes_muestra_el_error_de_la_api()
    {
        Configurar(RolesDeUsuario.Nutricionista, ReportesApiFalsa.RevisorId.ToString());
        _reportes.Error = new ApiException(HttpStatusCode.NotFound, "El revisor no existe.");
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Contains("El revisor no existe.", cut.Markup));
    }

    [Fact]
    public void El_reporte_de_dictamenes_muestra_el_error_de_conexion()
    {
        Configurar(RolesDeUsuario.Nutricionista, ReportesApiFalsa.RevisorId.ToString());
        _reportes.Error = new HttpRequestException("sin red");
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Elegir_un_revisor_vacio_no_vuelve_a_pedir_el_reporte()
    {
        Configurar();
        var cut = Render<ReportesDictamenes>();
        cut.WaitForAssertion(() => Assert.Contains("Cumple", cut.Markup));
        var antes = _reportes.UltimaConsultaDictamenes;

        cut.Find("#revisor").Change(string.Empty);

        cut.WaitForAssertion(() => Assert.Equal(antes, _reportes.UltimaConsultaDictamenes));
    }

    // ------------------------------------------------------------
    // Reporte 4: desempeño ante un menú
    // ------------------------------------------------------------

    [Fact]
    public void El_reporte_de_desempeno_carga_los_menus_de_la_dieta()
    {
        Configurar();

        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.Equal(ReportesApiFalsa.MenuId, _reportes.UltimaConsultaDesempeno!.Value.MenuId);
        Assert.Equal(CatalogoApiFalsa.DietaId, _reportes.UltimaConsultaMenusConConsumos);
        Assert.Contains("Menú del", cut.Markup);
        Assert.Contains("Tasa de aceptación por ítem", cut.Markup);
    }

    [Fact]
    public void Cambiar_de_dieta_recarga_los_menus_y_el_reporte()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        var cut = Render<ReportesDesempenoMenu>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("#dieta").Change(_catalogo.Dietas[1].Id.ToString());

        cut.WaitForAssertion(() => Assert.Equal(_catalogo.Dietas[1].Id, _reportes.UltimaConsultaMenusConConsumos));
    }

    [Fact]
    public void Cambiar_de_menu_recarga_el_reporte()
    {
        Configurar();
        var otroMenu = Guid.NewGuid();
        _reportes.MenusConConsumos =
        [
            new(ReportesApiFalsa.MenuId, new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero), "Final", 5),
            new(otroMenu, new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero), "Pendiente", 3),
        ];
        var cut = Render<ReportesDesempenoMenu>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("#menu").Change(otroMenu.ToString());

        cut.WaitForAssertion(() =>
            Assert.Equal(otroMenu, _reportes.UltimaConsultaDesempeno!.Value.MenuId));
    }

    [Fact]
    public void El_error_al_cargar_las_dietas_se_muestra_en_desempeno()
    {
        Configurar();
        _catalogo.ErrorAlCargarDieta = new ApiException(HttpStatusCode.InternalServerError, "Catálogo caído.");
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("Catálogo caído.", cut.Markup));
    }

    [Fact]
    public void El_error_de_conexion_al_cargar_las_dietas_se_muestra_en_desempeno()
    {
        Configurar();
        _catalogo.ErrorDeConexion = new HttpRequestException("sin red");
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Elegir_una_dieta_vacia_en_desempeno_no_busca_menus()
    {
        Configurar();
        var cut = Render<ReportesDesempenoMenu>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        var antes = _reportes.UltimaConsultaMenusConConsumos;

        cut.Find("#dieta").Change(string.Empty);

        cut.WaitForAssertion(() => Assert.Equal(antes, _reportes.UltimaConsultaMenusConConsumos));
    }

    [Fact]
    public void Elegir_un_menu_vacio_no_vuelve_a_pedir_el_desempeno()
    {
        Configurar();
        var cut = Render<ReportesDesempenoMenu>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        var antes = _reportes.UltimaConsultaDesempeno;

        cut.Find("#menu").Change(string.Empty);

        cut.WaitForAssertion(() => Assert.Equal(antes, _reportes.UltimaConsultaDesempeno));
    }

    // Un nutricionista solo puede listar los menús de las dietas que atiende (RF-07, #410): el reporte solo le ofrece esas.

    private static readonly Guid DietaAjena = Guid.Parse("abcdabcd-abcd-abcd-abcd-abcdabcdabcd");

    /// <summary>Pone primero en el catálogo una dieta en la que el nutricionista de la sesión no está autorizado.</summary>
    private void AnteponerUnaDietaAjena()
        => _catalogo.Dietas = [new(DietaAjena, "Dieta ajena", CatalogoApiFalsa.Programa, 1, 0), .. _catalogo.Dietas];

    private static IEnumerable<string> OpcionesDeDieta(IRenderedComponent<ReportesDesempenoMenu> cut)
        => cut.FindAll("#dieta option").Select(o => o.TextContent.Trim());

    [Fact]
    public void El_nutricionista_solo_elige_entre_sus_dietas_autorizadas_en_el_reporte_de_desempeno()
    {
        Configurar(RolesDeUsuario.Nutricionista, AdministracionApiFalsa.NutricionistaId.ToString());
        AnteponerUnaDietaAjena();

        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.Equal(["Dieta basal"], OpcionesDeDieta(cut));
        Assert.Equal(CatalogoApiFalsa.DietaId, _reportes.UltimaConsultaMenusConConsumos);
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, _administracion.NutricionistaConsultado);
    }

    [Fact]
    public void El_admin_elige_entre_todas_las_dietas_en_el_reporte_de_desempeno()
    {
        Configurar();
        AnteponerUnaDietaAjena();

        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Equal(["Dieta ajena", "Dieta basal"], OpcionesDeDieta(cut)));
        Assert.Null(_administracion.NutricionistaConsultado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Un_nutricionista_sin_dietas_autorizadas_lo_dice_y_no_consulta_menus(bool conFicha)
    {
        Configurar(RolesDeUsuario.Nutricionista, conFicha ? AdministracionApiFalsa.NutricionistaId.ToString() : null);
        _administracion.Detalle = _administracion.Detalle with { DietasAutorizadas = [] };

        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Equal("No estás autorizado en ninguna dieta.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.DoesNotContain("La dieta no tiene menús.", cut.Markup);
        Assert.Null(_reportes.UltimaConsultaMenusConConsumos);
    }

    [Fact]
    public void Si_falla_la_consulta_de_las_dietas_autorizadas_se_muestra_el_error()
    {
        Configurar(RolesDeUsuario.Nutricionista, AdministracionApiFalsa.NutricionistaId.ToString());
        _administracion.Error = new ApiException(HttpStatusCode.Forbidden, "No puedes ver esa ficha.");

        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Equal("No puedes ver esa ficha.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Null(_reportes.UltimaConsultaMenusConConsumos);
    }

    [Fact]
    public void Sin_menus_el_reporte_de_desempeno_avisa()
    {
        Configurar();
        _reportes.MenusConConsumos.Clear();
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("La dieta no tiene menús.", cut.Markup));
        Assert.Contains("Genera un menú para la dieta antes de consultar su desempeño.", cut.Markup);
    }

    [Fact]
    public void El_error_al_listar_los_menus_se_muestra()
    {
        Configurar();
        _reportes.ErrorAlListarMenus = new ApiException(HttpStatusCode.NotFound, "La dieta no existe.");
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("La dieta no existe.", cut.Markup));
        // Con un error no se sabe si la dieta tiene menús: no se afirma que no los tiene.
        Assert.DoesNotContain("La dieta no tiene menús.", cut.Markup);
    }

    [Fact]
    public void El_error_de_conexion_al_listar_los_menus_se_muestra()
    {
        Configurar();
        _reportes.ErrorAlListarMenus = new HttpRequestException("sin red");
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void El_reporte_de_desempeno_ordena_al_pulsar_una_cabecera()
    {
        Configurar();
        var cut = Render<ReportesDesempenoMenu>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Aceptaciones")).Click();

        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("aceptaciones", "asc"), _reportes.UltimaConsultaDesempeno!.Value.Orden));
    }

    [Fact]
    public void El_reporte_de_desempeno_muestra_el_estado_vacio()
    {
        Configurar();
        _reportes.Desempeno.Clear();
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("El menú no tiene consumos registrados.", cut.Markup));
    }

    [Fact]
    public void Una_tasa_de_aceptacion_nula_se_muestra_como_guion()
    {
        Configurar();
        _reportes.Desempeno =
        [
            new(ReportesApiFalsa.AlimentoId, "Avena", "Alimento", "Medio", 0, 0, 0, null),
        ];
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("—", cut.Markup));
    }

    [Fact]
    public void El_reporte_de_desempeno_muestra_el_error_de_la_api()
    {
        Configurar();
        _reportes.Error = new ApiException(HttpStatusCode.NotFound, "El menú no existe.");
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("El menú no existe.", cut.Markup));
    }

    [Fact]
    public void El_reporte_de_desempeno_muestra_el_error_de_conexion()
    {
        Configurar();
        _reportes.Error = new HttpRequestException("sin red");
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Sin_dietas_el_reporte_de_desempeno_avisa()
    {
        Configurar();
        _catalogo.Dietas.Clear();
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("No hay dietas registradas.", cut.Markup));
    }

    // ------------------------------------------------------------
    // RF-07: el nutricionista solo ve los reportes de las dietas que atiende (#476)
    // ------------------------------------------------------------

    private static IEnumerable<string> OpcionesDeDieta<TComponent>(IRenderedComponent<TComponent> cut, string idSelect)
        where TComponent : IComponent
        => cut.FindAll($"{idSelect} option").Select(o => o.TextContent.Trim());

    [Fact]
    public void El_nutricionista_solo_elige_entre_sus_dietas_autorizadas_en_el_reporte_de_menus_automaticos()
    {
        Configurar(RolesDeUsuario.Nutricionista, AdministracionApiFalsa.NutricionistaId.ToString());
        AnteponerUnaDietaAjena();

        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Assert.Equal(["Dieta basal"], OpcionesDeDieta(cut, "#dieta"));
        Assert.Equal(CatalogoApiFalsa.DietaId, _reportes.UltimaConsultaMenus!.Value.DietaId);
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, _administracion.NutricionistaConsultado);
    }

    [Fact]
    public void El_admin_elige_entre_todas_las_dietas_en_el_reporte_de_menus_automaticos()
    {
        Configurar();
        AnteponerUnaDietaAjena();

        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Equal(["Dieta ajena", "Dieta basal"], OpcionesDeDieta(cut, "#dieta")));
        Assert.Null(_administracion.NutricionistaConsultado);
    }

    [Fact]
    public void Un_nutricionista_sin_dietas_autorizadas_no_consulta_el_reporte_de_menus_automaticos()
    {
        Configurar(RolesDeUsuario.Nutricionista, AdministracionApiFalsa.NutricionistaId.ToString());
        _administracion.Detalle = _administracion.Detalle with { DietasAutorizadas = [] };

        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Equal("No estás autorizado en ninguna dieta.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Null(_reportes.UltimaConsultaMenus);
    }

    [Fact]
    public void El_nutricionista_solo_elige_entre_sus_dietas_autorizadas_en_el_reporte_de_alimentos()
    {
        Configurar(RolesDeUsuario.Nutricionista, AdministracionApiFalsa.NutricionistaId.ToString());
        AnteponerUnaDietaAjena();

        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.Equal(["Dieta basal"], OpcionesDeDieta(cut, "#dieta"));
        Assert.Equal(CatalogoApiFalsa.DietaId, _reportes.UltimaConsultaAlimentos!.Value.DietaId);
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, _administracion.NutricionistaConsultado);
    }

    [Fact]
    public void El_admin_elige_entre_todas_las_dietas_en_el_reporte_de_alimentos()
    {
        Configurar();
        AnteponerUnaDietaAjena();

        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() => Assert.Equal(["Dieta ajena", "Dieta basal"], OpcionesDeDieta(cut, "#dieta")));
        Assert.Null(_administracion.NutricionistaConsultado);
    }

    [Fact]
    public void Un_nutricionista_sin_dietas_autorizadas_no_consulta_el_reporte_de_alimentos()
    {
        Configurar(RolesDeUsuario.Nutricionista, AdministracionApiFalsa.NutricionistaId.ToString());
        _administracion.Detalle = _administracion.Detalle with { DietasAutorizadas = [] };

        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() => Assert.Equal("No estás autorizado en ninguna dieta.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Null(_reportes.UltimaConsultaAlimentos);
    }

    [Fact]
    public void El_nutricionista_solo_elige_entre_sus_dietas_autorizadas_en_la_comparacion_de_dietas()
    {
        Configurar(RolesDeUsuario.Nutricionista, AdministracionApiFalsa.NutricionistaId.ToString());
        AnteponerUnaDietaAjena();

        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Equal("Se necesitan al menos dos dietas en las que estás autorizado para comparar.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Null(_reportes.UltimaComparacion);
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, _administracion.NutricionistaConsultado);
    }

    [Fact]
    public void El_admin_elige_entre_todas_las_dietas_en_la_comparacion_de_dietas()
    {
        Configurar();
        AnteponerUnaDietaAjena();

        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Contains("Criterios de equilibrio", cut.Markup));
        Assert.Equal(2, _reportes.UltimaComparacion!.Value.Dietas.Count);
        Assert.Null(_administracion.NutricionistaConsultado);
    }

    [Fact]
    public void Sin_el_identificador_del_nutricionista_el_reporte_de_menus_automaticos_no_ofrece_dietas()
    {
        Configurar(RolesDeUsuario.Nutricionista);

        var cut = Render<ReportesMenusAutomaticos>();

        cut.WaitForAssertion(() => Assert.Equal("No estás autorizado en ninguna dieta.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Null(_reportes.UltimaConsultaMenus);
        Assert.Null(_administracion.NutricionistaConsultado);
    }

    [Fact]
    public void Sin_el_identificador_del_nutricionista_el_reporte_de_alimentos_no_ofrece_dietas()
    {
        Configurar(RolesDeUsuario.Nutricionista);

        var cut = Render<ReportesAlimentosMasUsados>();

        cut.WaitForAssertion(() => Assert.Equal("No estás autorizado en ninguna dieta.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Null(_reportes.UltimaConsultaAlimentos);
        Assert.Null(_administracion.NutricionistaConsultado);
    }

    [Fact]
    public void Sin_el_identificador_del_nutricionista_la_comparacion_no_ofrece_dietas()
    {
        Configurar(RolesDeUsuario.Nutricionista);

        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Equal(
            "Se necesitan al menos dos dietas en las que estás autorizado para comparar.",
            cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Null(_reportes.UltimaComparacion);
        Assert.Null(_administracion.NutricionistaConsultado);
    }

    [Fact]
    public void La_comparacion_sin_dietas_registradas_lo_dice()
    {
        Configurar();
        _catalogo.Dietas.Clear();

        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Contains("Se necesitan al menos dos dietas registradas para comparar.", cut.Markup));
        Assert.Null(_reportes.UltimaComparacion);
    }

    // ------------------------------------------------------------
    // Reporte 5: comparación entre dietas
    // ------------------------------------------------------------

    [Fact]
    public void La_comparacion_pide_al_menos_dos_dietas()
    {
        Configurar();

        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Contains("Se necesitan al menos dos dietas", cut.Markup));
    }

    [Fact]
    public void La_comparacion_muestra_los_graficos_y_las_tres_tablas()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Grupos: Dieta basal", cut.Markup);
            Assert.Contains("Niveles: Dieta basal", cut.Markup);
            Assert.DoesNotContain("Dieta basal (", cut.Markup);
            Assert.Contains("Distribución por grupo nutricional", cut.Markup);
            Assert.Contains("Distribución por nivel calórico", cut.Markup);
            Assert.Contains("Criterios de equilibrio", cut.Markup);
            Assert.Contains("Cereales", cut.Markup);
            Assert.Contains("Sí", cut.Markup);
            Assert.Contains("—", cut.Markup);
        });
    }

    [Fact]
    public void La_comparacion_ordena_cada_tabla_por_su_columna()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        var cut = Render<ReportesComparacionDietas>();
        cut.WaitForAssertion(() => Assert.Contains("Distribución por grupo nutricional", cut.Markup));

        cut.FindAll("button").First(boton => boton.TextContent.Contains("Porcentaje")).Click();
        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("porcentaje", "asc"), _reportes.UltimaComparacion!.Value.Grupos));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Nivel calórico")).Click();
        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("nivelCalorico", "asc"), _reportes.UltimaComparacion!.Value.Niveles));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Cantidad")).Click();
        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("cantidadCumple", "asc"), _reportes.UltimaComparacion!.Value.Criterios));
    }

    [Fact]
    public void La_comparacion_envia_los_menus_finales_y_las_dietas_elegidas()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        var cut = Render<ReportesComparacionDietas>();
        cut.WaitForAssertion(() => Assert.Contains("Criterios de equilibrio", cut.Markup));

        cut.Find("#solo-finales").Change(true);
        cut.FindAll("button").Single(boton => boton.TextContent == "Comparar").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.True(_reportes.UltimaComparacion!.Value.SoloFinales);
            Assert.Equal(2, _reportes.UltimaComparacion!.Value.Dietas.Count);
        });
    }

    [Fact]
    public void Destildar_una_dieta_impide_comparar()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        var cut = Render<ReportesComparacionDietas>();
        cut.WaitForAssertion(() => Assert.Contains("Criterios de equilibrio", cut.Markup));

        cut.Find($"#dieta-{_catalogo.Dietas[1].Id}").Change(false);
        cut.FindAll("button").Single(boton => boton.TextContent == "Comparar").Click();

        cut.WaitForAssertion(() => Assert.Contains("Elige al menos dos dietas para comparar.", cut.Markup));
        Assert.DoesNotContain("Distribución por grupo nutricional", cut.Markup);

        cut.Find($"#dieta-{_catalogo.Dietas[1].Id}").Change(true);
        cut.FindAll("button").Single(boton => boton.TextContent == "Comparar").Click();

        cut.WaitForAssertion(() => Assert.Contains("Distribución por grupo nutricional", cut.Markup));
    }

    [Fact]
    public void La_comparacion_muestra_los_textos_de_los_criterios_y_el_no()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        _reportes.Comparacion = new(
            [],
            [],
            [
                new(CatalogoApiFalsa.DietaId, "Dieta basal", ReportesApiFalsa.MenuId, "Final", 3, 4, false,
                    false, "Fritos", false, "Cereales", false, "Frutos secos"),
            ]);
        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Fritos", cut.Markup);
            Assert.Contains("Cereales", cut.Markup);
            Assert.Contains("Frutos secos", cut.Markup);
            Assert.Contains("No", cut.Markup);
        });
    }

    [Fact]
    public void La_comparacion_muestra_el_estado_vacio_de_cada_tabla()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        _reportes.Comparacion = new([], [], []);
        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Las dietas no tienen ítems clasificados.", cut.Markup);
            Assert.Contains("Las dietas no tienen menús para evaluar.", cut.Markup);
        });
    }

    [Fact]
    public void La_comparacion_muestra_el_error_de_la_api()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        _reportes.Error = new ApiException(HttpStatusCode.NotFound, "Alguna dieta no existe.");
        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Contains("Alguna dieta no existe.", cut.Markup));
    }

    [Fact]
    public void La_comparacion_muestra_el_error_de_conexion()
    {
        Configurar();
        AgregarSegundaDieta(_catalogo);
        _reportes.Error = new HttpRequestException("sin red");
        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Un_error_al_cargar_las_dietas_afecta_a_la_comparacion()
    {
        Configurar();
        _catalogo.ErrorAlCargarDieta = new ApiException(HttpStatusCode.InternalServerError, "Catálogo caído.");
        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Contains("Catálogo caído.", cut.Markup));
    }

    [Fact]
    public void El_error_de_conexion_del_catalogo_afecta_a_la_comparacion()
    {
        Configurar();
        _catalogo.ErrorDeConexion = new HttpRequestException("sin red");
        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    // ------------------------------------------------------------
    // Reporte 6: correlación nutricional
    // ------------------------------------------------------------

    [Fact]
    public void La_correlacion_aplica_el_minimo_de_consumos_y_el_periodo()
    {
        Configurar();
        var cut = Render<ReportesCorrelacionNutricional>();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        Assert.Equal(1, _reportes.UltimaCorrelacion!.Value.Minimo);
        Assert.Null(_reportes.UltimaCorrelacion!.Value.Desde);
        Assert.Null(_reportes.UltimaCorrelacion!.Value.Hasta);

        cut.Find("#desde").Change("2026-11-01");
        cut.Find("#hasta").Change("2026-11-30");
        cut.Find("#minimo").Change("2");
        cut.FindAll("button").Single(boton => boton.TextContent == "Generar").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, _reportes.UltimaCorrelacion!.Value.Minimo);
            Assert.Equal(new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), _reportes.UltimaCorrelacion!.Value.Desde!.Value);
            // «Hasta» es un día incluido; la API recibe el límite exclusivo: el día siguiente a medianoche (#471).
            Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), _reportes.UltimaCorrelacion!.Value.Hasta!.Value);
        });
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    public void Un_minimo_de_consumos_que_no_es_un_numero_avisa_y_no_consulta(string minimo)
    {
        // #516: antes «Generar» consultaba con el mínimo anterior sin avisar.
        Configurar();
        var cut = Render<ReportesCorrelacionNutricional>();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        var consultas = _reportes.ConsultasDeCorrelacion;

        cut.Find("#minimo").Change(minimo);
        cut.FindAll("button").Single(boton => boton.TextContent == "Generar").Click();

        cut.WaitForAssertion(() => Assert.Contains("El mínimo de consumos tiene que ser un número entero.", cut.Markup));
        Assert.Equal(consultas, _reportes.ConsultasDeCorrelacion);

        cut.Find("#minimo").Change("2");
        cut.FindAll("button").Single(boton => boton.TextContent == "Generar").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, _reportes.UltimaCorrelacion!.Value.Minimo));
        Assert.DoesNotContain("El mínimo de consumos tiene que ser un número entero.", cut.Markup);
    }

    [Fact]
    public void El_minimo_de_consumos_nunca_baja_de_uno()
    {
        Configurar();
        var cut = Render<ReportesCorrelacionNutricional>();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.Find("#minimo").Change("0");
        cut.FindAll("button").Single(boton => boton.TextContent == "Generar").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, _reportes.UltimaCorrelacion!.Value.Minimo));
    }

    [Fact]
    public void La_correlacion_ordena_cada_tabla()
    {
        Configurar();
        var cut = Render<ReportesCorrelacionNutricional>();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Coeficiente")).Click();
        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("coeficienteSpearman", "asc"), _reportes.UltimaCorrelacion!.Value.Correlaciones));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Consumos")).Click();
        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("consumos", "asc"), _reportes.UltimaCorrelacion!.Value.Rechazos));

        cut.FindAll("button").Single(boton => boton.TextContent.Contains("Promedio de la sala")).Click();
        cut.WaitForAssertion(() =>
            Assert.Equal(new OrdenDeReporte("promedioSala", "asc"), _reportes.UltimaCorrelacion!.Value.Revalorizaciones));
    }

    [Fact]
    public void Los_valores_calculados_nulos_se_muestran_como_guion()
    {
        Configurar();
        _reportes.Correlacion = new(
            [new(CatalogoApiFalsa.DietaId, "Dieta basal", 4, null)],
            [new(ReportesApiFalsa.AlimentoId, "Avena", "Alimento", "Ana Pérez", 5, 2, 0.4m, "Dieta basal")],
            [new(Guid.NewGuid(), Guid.NewGuid(), "Luis Gómez", "Sala 101", "Dieta basal", 4, null, null)]);
        var cut = Render<ReportesCorrelacionNutricional>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Dieta basal", cut.Markup);
            Assert.Contains("—", cut.Markup);
        });
    }

    [Fact]
    public void Con_desde_igual_a_hasta_la_correlacion_consulta_ese_dia()
    {
        Configurar();
        var cut = Render<ReportesCorrelacionNutricional>();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.Find("#desde").Change("2026-11-15");
        cut.Find("#hasta").Change("2026-11-15");
        cut.FindAll("button").Single(boton => boton.TextContent == "Generar").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(new DateTimeOffset(2026, 11, 15, 0, 0, 0, TimeSpan.Zero), _reportes.UltimaCorrelacion!.Value.Desde!.Value);
            Assert.Equal(new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero), _reportes.UltimaCorrelacion!.Value.Hasta!.Value);
        });
    }

    [Fact]
    public void Si_hasta_es_el_ultimo_dia_representable_no_se_envia_limite()
    {
        Configurar();
        var cut = Render<ReportesCorrelacionNutricional>();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.Find("#hasta").Change("9999-12-31");
        cut.FindAll("button").Single(boton => boton.TextContent == "Generar").Click();

        cut.WaitForAssertion(() => Assert.Null(_reportes.UltimaCorrelacion!.Value.Hasta));
    }

    [Fact]
    public void La_pagina_aclara_que_el_periodo_solo_afecta_a_la_correlacion_por_dieta()
    {
        Configurar();
        var cut = Render<ReportesCorrelacionNutricional>();

        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        Assert.Contains("Hasta (incluido)", cut.Markup);
        Assert.Contains("El período solo filtra la correlación por dieta", cut.Markup);
        Assert.Contains("los ítems más rechazados y las revalorizaciones usan todos los datos", cut.Markup);
    }

    [Fact]
    public void La_correlacion_muestra_el_estado_vacio_de_las_tres_secciones()
    {
        Configurar();
        _reportes.Correlacion = new([], [], []);
        var cut = Render<ReportesCorrelacionNutricional>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("No hay menús valorados en el período.", cut.Markup);
            Assert.Contains("No hay ítems con rechazos.", cut.Markup);
            Assert.DoesNotContain("rechazos en el período", cut.Markup);
            Assert.Contains("No hay revalorizaciones.", cut.Markup);
            Assert.DoesNotContain("revalorizaciones en el período", cut.Markup);
            Assert.Contains("No hay datos para graficar.", cut.Markup);
        });
    }

    [Fact]
    public void La_correlacion_muestra_el_error_de_la_api()
    {
        Configurar();
        _reportes.Error = new ApiException(HttpStatusCode.UnprocessableEntity, "El período no es válido.");
        var cut = Render<ReportesCorrelacionNutricional>();

        cut.WaitForAssertion(() => Assert.Contains("El período no es válido.", cut.Markup));
    }

    [Fact]
    public void La_correlacion_muestra_el_error_de_conexion()
    {
        Configurar();
        _reportes.Error = new HttpRequestException("sin red");
        var cut = Render<ReportesCorrelacionNutricional>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    // ------------------------------------------------------------
    // Correcciones menores (#472)
    // ------------------------------------------------------------

    [Fact]
    public void El_admin_solo_puede_elegir_entre_los_jefes_de_nutricion()
    {
        Configurar();
        _administracion.Nutricionistas.Add(new(Guid.NewGuid(), "Luis García", CatalogoApiFalsa.Especialidad, false));
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Equal(["Ana Pérez"], cut.FindAll("#revisor option").Select(o => o.TextContent)));
    }

    [Fact]
    public void Sin_jefes_de_nutricion_el_admin_no_puede_elegir_revisor()
    {
        Configurar();
        _administracion.Nutricionistas = [new(Guid.NewGuid(), "Luis García", CatalogoApiFalsa.Especialidad, false)];
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Contains("No hay jefes de nutrición registrados.", cut.Markup));
        Assert.Null(_reportes.UltimaConsultaDictamenes);
    }

    [Fact]
    public void El_selector_de_revisores_no_se_corta_en_cien()
    {
        Configurar();
        _administracion.PaginarNutricionistasComoLaApi = true;
        _administracion.Nutricionistas.AddRange(Enumerable.Range(1, 149).Select(i =>
            new Nutricionista(Guid.NewGuid(), $"Nutricionista {i:000}", CatalogoApiFalsa.Especialidad, i == 140)));
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Equal(
            ["Ana Pérez", "Nutricionista 140"],
            cut.FindAll("#revisor option").Select(o => o.TextContent)));
    }

    [Fact]
    public void La_tabla_de_dictamenes_muestra_el_menu_de_reemplazo()
    {
        Configurar();
        var reemplazo = Guid.Parse("1234abcd-0000-0000-0000-000000000000");
        _reportes.Dictamenes =
        [
            new(ReportesApiFalsa.MenuId, "Dieta basal", "Ana Pérez", new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero), false, "Falta fruta", reemplazo),
            new(Guid.NewGuid(), "Dieta basal", "Ana Pérez", new DateTimeOffset(2026, 11, 22, 10, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 11, 23, 9, 0, 0, TimeSpan.Zero), true, "Cumple", null),
        ];
        var cut = Render<ReportesDictamenes>();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("tbody tr").Count));
        Assert.Contains("Reemplazo", cut.Find("thead").TextContent);
        var celdaConReemplazo = cut.FindAll("tbody tr")[0].QuerySelectorAll("td")[6];
        var celdaSinReemplazo = cut.FindAll("tbody tr")[1].QuerySelectorAll("td")[6];
        Assert.Equal("1234abcd", celdaConReemplazo.TextContent.Trim());
        Assert.Equal(reemplazo.ToString(), celdaConReemplazo.QuerySelector("span")!.GetAttribute("title"));
        Assert.Equal("—", celdaSinReemplazo.TextContent.Trim());
    }

    [Fact]
    public void La_columna_de_reemplazo_se_ordena_por_menuReemplazoId()
    {
        Configurar();
        var cut = Render<ReportesDictamenes>();
        cut.WaitForAssertion(() => Assert.Contains("Cumple", cut.Markup));

        cut.WaitForAssertion(() => cut.FindAll("thead button").Single(b => b.TextContent.Contains("Reemplazo")).Click());

        cut.WaitForAssertion(() => Assert.Equal("menuReemplazoId", _reportes.UltimaConsultaDictamenes!.Value.Orden.Columna));
    }

    [Fact]
    public void El_selector_de_menus_del_desempeno_no_se_corta_en_cien()
    {
        Configurar();
        _reportes.MenusConConsumos = [.. Enumerable.Range(0, 150).Select(i => new MenuConConsumos(
            Guid.NewGuid(), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddHours(i), "Final", 5))];
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Equal(150, cut.FindAll("#menu option").Count));
    }

    [Fact]
    public void Preselecciona_el_menu_mas_reciente_con_consumos_mayor_a_cero()
    {
        Configurar();
        var menuConConsumos = Guid.NewGuid();
        var menuSinConsumos = Guid.NewGuid();
        _reportes.MenusConConsumos =
        [
            new(menuSinConsumos, new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero), "Final", 0),   // más reciente, sin consumos
            new(menuConConsumos, new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero), "Final", 5),  // más antiguo, con consumos
        ];
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Equal(menuConConsumos, _reportes.UltimaConsultaDesempeno!.Value.MenuId));
    }

    [Fact]
    public void Si_ningun_menu_tiene_consumos_preselecciona_el_mas_reciente()
    {
        Configurar();
        var menu1 = Guid.NewGuid();
        var menu2 = Guid.NewGuid();
        _reportes.MenusConConsumos =
        [
            new(menu1, new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero), "Final", 0),
            new(menu2, new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero), "Final", 0),
        ];
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Equal(menu1, _reportes.UltimaConsultaDesempeno!.Value.MenuId));
    }

    [Fact]
    public void Los_menus_sin_consumos_muestran_sufijo_sin_consumos_en_el_selector()
    {
        Configurar();
        var menuConConsumos = Guid.NewGuid();
        var menuSinConsumos = Guid.NewGuid();
        _reportes.MenusConConsumos =
        [
            new(menuConConsumos, new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero), "Final", 5),
            new(menuSinConsumos, new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero), "Pendiente", 0),
        ];
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() =>
        {
            var opciones = cut.FindAll("#menu option");
            var optCon = opciones.Single(o => o.GetAttribute("value") == menuConConsumos.ToString());
            var optSin = opciones.Single(o => o.GetAttribute("value") == menuSinConsumos.ToString());
            Assert.DoesNotContain("(sin consumos)", optCon.TextContent);
            Assert.Contains("(sin consumos)", optSin.TextContent);
        });
    }

    [Fact]
    public void Un_item_sin_consumos_no_se_dibuja_como_cero_en_el_grafico()
    {
        Configurar();
        _reportes.Desempeno =
        [
            new(ReportesApiFalsa.AlimentoId, "Avena", "Alimento", "Medio", 4, 3, 1, 0.75m),
            new(Guid.NewGuid(), "Leche", "Alimento", "Bajo", 0, 0, 0, null),
            new(Guid.NewGuid(), "Pan", "Alimento", "Alto", 2, 0, 2, 0m),
        ];
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("Leche", cut.FindAll("tbody tr td:first-child").Select(celda => celda.TextContent)));
        var grafico = cut.Find("figure").TextContent;
        Assert.Contains("Avena", grafico);
        Assert.Contains("Pan", grafico);
        Assert.DoesNotContain("Leche", grafico);
        Assert.Contains("1 ítem(s) sin consumos no se grafican.", cut.Markup);
    }

    [Fact]
    public void Con_todos_los_items_con_consumos_no_hay_nota_de_items_sin_graficar()
    {
        Configurar();
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.DoesNotContain("sin consumos no se grafican", cut.Markup);
    }

    [Fact]
    public void El_desempeno_muestra_la_tasa_agregada_por_nivel_calorico_y_del_menu()
    {
        Configurar();
        _reportes.Desempeno =
        [
            new(ReportesApiFalsa.AlimentoId, "Avena", "Alimento", "Bajo", 4, 3, 1, 0.75m),
            new(Guid.NewGuid(), "Pan", "Alimento", "Bajo", 2, 0, 2, 0m),
            new(Guid.NewGuid(), "Arroz", "Alimento", "Medio", 5, 5, 0, 1m),
        ];
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("#tasa-por-nivel tbody tr").Count));
        var filas = cut.FindAll("#tasa-por-nivel tbody tr")
            .Select(fila => fila.QuerySelectorAll("td").Select(celda => celda.TextContent.Trim()).ToArray())
            .ToArray();
        Assert.Equal(["Bajo", "6", "3", $"{0.5m:P0}"], filas[0]);
        Assert.Equal(["Medio", "5", "5", $"{1m:P0}"], filas[1]);
        Assert.Equal(["Alto", "0", "0", "—"], filas[2]);
        Assert.Equal(["Menú completo", "11", "8", $"{8m / 11:P0}"], filas[3]);
    }

    [Fact]
    public void La_tasa_por_nivel_va_en_su_tarjeta_con_el_titulo_encima_de_la_tabla()
    {
        Configurar();
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#tasa-por-nivel")));
        var tarjeta = cut.Find("#tasa-por-nivel").Closest("figure.grafico");
        Assert.NotNull(tarjeta);
        var titulo = tarjeta!.QuerySelector("figcaption");
        Assert.Equal("Tasa de aceptación por nivel calórico", titulo?.TextContent.Trim());
        Assert.Same(titulo, tarjeta.FirstElementChild);
        Assert.Empty(cut.FindAll("#tasa-por-nivel caption"));
    }

    [Fact]
    public void Sin_consumos_en_el_menu_no_se_muestra_la_tasa_por_nivel()
    {
        Configurar();
        _reportes.Desempeno.Clear();
        var cut = Render<ReportesDesempenoMenu>();

        cut.WaitForAssertion(() => Assert.Contains("El menú no tiene consumos registrados.", cut.Markup));
        Assert.Empty(cut.FindAll("#tasa-por-nivel"));
    }

    [Fact]
    public void Dos_dietas_con_el_mismo_nombre_no_se_mezclan_en_la_comparacion()
    {
        Configurar();
        var gemela = Guid.Parse("12121212-1212-1212-1212-121212121212");
        _catalogo.Dietas.Add(new(gemela, "Dieta basal", CatalogoApiFalsa.Programa, 2, 0));
        _reportes.Comparacion = new(
            [
                new(CatalogoApiFalsa.DietaId, "Dieta basal", "Cereales", 3, 75m),
                new(gemela, "Dieta basal", "Frutas", 1, 100m),
            ],
            [
                new(CatalogoApiFalsa.DietaId, "Dieta basal", "Medio", 3, 75m),
                new(gemela, "Dieta basal", "Alto", 1, 100m),
            ],
            [new(gemela, "Dieta basal", ReportesApiFalsa.MenuId, "Final", 3, 3, true, true, null, true, null, true, null)]);
        var cut = Render<ReportesComparacionDietas>();

        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll("figure").Count));
        var titulos = cut.FindAll("figcaption").Select(t => t.TextContent).ToArray();
        Assert.Equal(
            ["Grupos: Dieta basal (66666666)", "Grupos: Dieta basal (12121212)", "Niveles: Dieta basal (66666666)", "Niveles: Dieta basal (12121212)"],
            titulos);
        var graficoDeLaGemela = cut.FindAll("figure")[1].TextContent;
        Assert.Contains("Frutas", graficoDeLaGemela);
        Assert.DoesNotContain("Cereales", graficoDeLaGemela);
        var dietasEnLasTablas = cut.FindAll("tbody tr").Select(fila => fila.QuerySelector("td")!.TextContent.Trim()).ToArray();
        Assert.Equal(
            ["Dieta basal (66666666)", "Dieta basal (12121212)", "Dieta basal (66666666)", "Dieta basal (12121212)", "Dieta basal (12121212)"],
            dietasEnLasTablas);
    }
}
