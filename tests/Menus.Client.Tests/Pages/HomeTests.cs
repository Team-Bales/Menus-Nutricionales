using System.Net;
using System.Reflection;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Inicio;
using Menus.Client.Pages;
using Menus.Client.Services;
using Menus.Client.Tests.Inicio;
using Menus.Client.Tests.Prensa;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Pruebas de la portada (<see cref="Home"/>) y de que no queden páginas de la plantilla de Blazor (#337).
/// </summary>
public sealed class HomeTests : BunitContext
{
    /// <summary>El inicio muestra las novedades (#513) y la barra superior lleva la campana de pendientes (#512): hacen falta su API y su cola.</summary>
    public HomeTests()
    {
        Services.AddSingleton<IComunicadosApi>(new ComunicadosApiFalsa());
        ServiciosDePendientes.Registrar(Services);
    }

    private static readonly string[] EnlacesDelCatalogo = ["catalogo/alimentos", "catalogo/platos", "catalogo/dietas"];

    private static readonly string[] EnlacesDeAdministracion = ["admin/nomencladores", "admin/nutricionistas", "admin/salas", "admin/comunicados"];

    private static readonly string[] EnlacesDeReportes =
    [
        "reportes/menus-automaticos",
        "reportes/alimentos-mas-usados",
        "reportes/dictamenes",
        "reportes/desempeno-menu",
        "reportes/comparacion-dietas",
        "reportes/correlacion-nutricional",
    ];

    private IRenderedComponent<Home> RenderComo(string correo, string rol)
    {
        AddAuthorization().SetAuthorized(correo).SetRoles(rol);
        Servicios(new CatalogoApiFalsa(), new InicioApiFalsa());
        return Render<Home>();
    }

    private void Servicios(CatalogoApiFalsa catalogo, IInicioApi inicio)
    {
        Services.AgregarCatalogo(catalogo);
        Services.AddSingleton(inicio);
    }

    private static IReadOnlyList<string> Enlaces(IRenderedComponent<Home> cut) =>
        cut.FindAll("a").Select(a => a.GetAttribute("href") ?? string.Empty).ToList();

    [Fact]
    public void Un_admin_ve_el_catalogo_la_administracion_y_el_perfil()
    {
        var enlaces = Enlaces(RenderComo("admin@centro.test", RolesDeUsuario.Admin));

        Assert.All(EnlacesDelCatalogo, e => Assert.Contains(e, enlaces));
        Assert.All(EnlacesDeAdministracion, e => Assert.Contains(e, enlaces));
        Assert.Contains("admin/pacientes", enlaces);
        Assert.DoesNotContain("menus", enlaces);
        Assert.DoesNotContain("revalorizaciones", enlaces);
        Assert.Contains("perfil", enlaces);
    }

    [Fact]
    public void Un_nutricionista_ve_el_catalogo_y_el_perfil_pero_no_la_administracion()
    {
        var enlaces = Enlaces(RenderComo("nutri@centro.test", RolesDeUsuario.Nutricionista));

        Assert.All(EnlacesDelCatalogo, e => Assert.Contains(e, enlaces));
        Assert.All(EnlacesDeAdministracion, e => Assert.DoesNotContain(e, enlaces));
        Assert.Contains("admin/pacientes", enlaces);
        Assert.Contains("menus", enlaces);
        Assert.Contains("revalorizaciones", enlaces);
        Assert.Contains("perfil", enlaces);
    }

    [Fact]
    public void Un_nutricionista_ve_los_reportes()
    {
        var enlaces = Enlaces(RenderComo("nutri@centro.test", RolesDeUsuario.Nutricionista));

        Assert.All(EnlacesDeReportes, e => Assert.Contains(e, enlaces));
    }

    [Fact]
    public void Un_paciente_solo_ve_su_perfil_con_el_mismo_destino_que_el_menu_lateral()
    {
        var enlaces = Enlaces(RenderComo("paciente@centro.test", RolesDeUsuario.Paciente));

        Assert.Equal(new[] { "mi-perfil" }, enlaces);
    }

    [Fact]
    public void Esta_en_espanol_y_sin_el_texto_de_la_plantilla()
    {
        var cut = RenderComo("admin@centro.test", RolesDeUsuario.Admin);

        Assert.Equal("Menús nutricionales", cut.Find("h1").TextContent);
        Assert.DoesNotContain("Hello, world", cut.Markup);
        Assert.DoesNotContain("Welcome to your new app", cut.Markup);
    }

    [Fact]
    public void No_quedan_las_rutas_de_ejemplo_de_la_plantilla()
    {
        var rutas = typeof(Home).Assembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes<RouteAttribute>())
            .Select(r => r.Template)
            .ToList();

        Assert.Contains("/", rutas);
        Assert.DoesNotContain("/counter", rutas);
        Assert.DoesNotContain("/weather", rutas);
    }

    [Fact]
    public void La_pagina_de_ruta_inexistente_esta_en_espanol()
    {
        var cut = Render<NotFound>();

        Assert.Equal("Página no encontrada", cut.Find("h1").TextContent);
        Assert.DoesNotContain("Sorry", cut.Markup);
    }

    // ---- Métricas por rol (#511): vienen de un único endpoint, y la API decide cuáles corresponden al rol ----

    private static ResumenDeInicio ResumenDeAdmin() => new(
    [
        new("alimentos", "Alimentos", 66m),
        new("platos", "Platos", 27m),
        new("dietas", "Dietas", 8m),
        new("nutricionistas", "Nutricionistas", 11m),
        new("salas", "Salas", 6m),
        new("pacientes", "Pacientes", 40m),
    ]);

    private static IReadOnlyList<(string Etiqueta, string Valor)> Tarjetas(IRenderedComponent<Home> cut)
        => [.. cut.FindAll(".stat-card").Select(t => (
            t.QuerySelector(".stat-label")!.TextContent.Trim(),
            t.QuerySelector(".stat-value")!.TextContent.Trim()))];

    [Fact]
    public void El_admin_ve_una_tarjeta_por_cada_metrica_que_recibe()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Servicios(new CatalogoApiFalsa(), new InicioApiFalsa { Resumen = ResumenDeAdmin() });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Equal(6, cut.FindAll(".stat-card").Count));
        Assert.Equal(
            [("Alimentos", "66"), ("Platos", "27"), ("Dietas", "8"), ("Nutricionistas", "11"), ("Salas", "6"), ("Pacientes", "40")],
            Tarjetas(cut));
    }

    [Fact]
    public void El_nutricionista_ve_sus_metricas_y_el_promedio_con_la_escala_y_coma_decimal()
    {
        AddAuthorization().SetAuthorized("nutri@centro.test").SetRoles(RolesDeUsuario.Nutricionista);
        Servicios(new CatalogoApiFalsa(), new InicioApiFalsa
        {
            Resumen = new(
            [
                new("revalorizaciones-pendientes", "Revalorizaciones pendientes", 4m),
                new("pacientes-atendidos", "Pacientes que atiendes", 12m),
                new("valoracion-promedio", "Valoración promedio", 3.8m),
                new("menus-por-dictaminar", "Menús por dictaminar", 2m),
            ]),
        });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Equal(4, cut.FindAll(".stat-card").Count));
        Assert.Equal(
            [
                ("Revalorizaciones pendientes", "4"),
                ("Pacientes que atiendes", "12"),
                ("Valoración promedio", "3,8 / 5"),
                ("Menús por dictaminar", "2"),
            ],
            Tarjetas(cut));
    }

    [Fact]
    public void Un_promedio_sin_datos_se_muestra_con_un_guion()
    {
        AddAuthorization().SetAuthorized("nutri@centro.test").SetRoles(RolesDeUsuario.Nutricionista);
        Servicios(new CatalogoApiFalsa(), new InicioApiFalsa
        {
            Resumen = new([new("valoracion-promedio", "Valoración promedio", null)]),
        });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Equal([("Valoración promedio", "—")], Tarjetas(cut)));
    }

    [Fact]
    public void El_paciente_ve_sus_metricas_con_el_nombre_del_resultado_y_un_solo_enlace()
    {
        AddAuthorization().SetAuthorized("paciente@centro.test").SetRoles(RolesDeUsuario.Paciente);
        var catalogo = new CatalogoApiFalsa();
        Servicios(catalogo, new InicioApiFalsa
        {
            Resumen = new(
            [
                new("ultima-valoracion", "Última valoración", 4m, "Buena"),
                new("menus-asignados", "Menús asignados", 2m),
                new("consumos-semana", "Consumos de la semana", 5m),
            ]),
        });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".stat-card").Count));
        Assert.Equal(
            [("Última valoración", "Buena"), ("Menús asignados", "2"), ("Consumos de la semana", "5")],
            Tarjetas(cut));
        Assert.Equal(new[] { "mi-perfil" }, Enlaces(cut));
        Assert.Empty(catalogo.TamanosDeConsultaDietas); // el paciente no pide el catálogo
    }

    [Fact]
    public void Cada_metrica_conocida_lleva_un_icono_del_sistema_de_diseno()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        string[] claves =
        [
            "alimentos", "platos", "dietas", "nutricionistas", "salas", "pacientes", "revalorizaciones-pendientes",
            "pacientes-atendidos", "valoracion-promedio", "menus-por-dictaminar", "ultima-valoracion", "menus-asignados",
            "consumos-semana", "otra-metrica-nueva",
        ];
        Servicios(new CatalogoApiFalsa(), new InicioApiFalsa { Resumen = new([.. claves.Select(c => new MetricaDeInicio(c, c, 1m))]) });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Equal(claves.Length, cut.FindAll(".stat-card").Count));
        Assert.All(cut.FindAll(".stat-card"), t => Assert.Single(t.QuerySelectorAll(".stat-icon svg.icon")));
    }

    [Fact]
    public void Se_pide_un_solo_resumen_aunque_el_rol_cambie_de_tarjetas()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        var inicio = new InicioApiFalsa { Resumen = ResumenDeAdmin() };
        Servicios(new CatalogoApiFalsa(), inicio);

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Equal(6, cut.FindAll(".stat-card").Count));
        Assert.Equal(1, inicio.Llamadas);
    }

    [Fact]
    public void Sin_dietas_no_se_muestra_la_seccion_de_dietas()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Servicios(new CatalogoApiFalsa { Dietas = [] }, new InicioApiFalsa { Resumen = ResumenDeAdmin() });

        var cut = Render<Home>();

        // Las tarjetas llegan con el resumen, que se pide antes que las dietas: se espera a ellas para comprobar la
        // sección con la carga ya terminada.
        cut.WaitForAssertion(() => Assert.Equal(6, cut.FindAll(".stat-card").Count));
        cut.WaitForAssertion(() => Assert.DoesNotContain("Cargando dietas…", cut.Markup));
        Assert.DoesNotContain("portada-dietas", cut.Markup);
    }

    [Fact]
    public void Las_primeras_dietas_se_muestran_como_tales_con_un_enlace_ver_todas()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Servicios(new CatalogoApiFalsa(), new InicioApiFalsa());

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        Assert.Contains("Dietas del catálogo", cut.Markup);
        Assert.Contains($"catalogo/dietas/{CatalogoApiFalsa.DietaId}", Enlaces(cut));
        Assert.Contains("Ver todas", cut.Markup);
        Assert.DoesNotContain("Dietas recientes", cut.Markup);
    }

    [Fact]
    public void La_lista_de_dietas_se_pide_de_a_cinco_y_los_totales_ya_no_se_piden_al_catalogo()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        var catalogo = new CatalogoApiFalsa();
        Servicios(catalogo, new InicioApiFalsa());

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        Assert.Equal(new[] { 5 }, catalogo.TamanosDeConsultaDietas);
        Assert.Null(catalogo.UltimaConsultaAlimentos);
        Assert.Null(catalogo.UltimaConsultaPlatos);
    }

    [Fact]
    public void Mientras_carga_muestra_el_estado_de_carga_compartido()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        var pausa = new TaskCompletionSource();
        Servicios(new CatalogoApiFalsa { PausaAlListarDietas = pausa }, new InicioApiFalsa());

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Contains("Cargando dietas…", cut.Markup));
        Assert.NotEmpty(cut.FindAll(".loading-state"));

        pausa.SetResult();

        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
        Assert.Empty(cut.FindAll(".loading-state"));
    }

    [Theory]
    [InlineData(RolesDeUsuario.Admin, 15)]
    [InlineData(RolesDeUsuario.Nutricionista, 13)]
    [InlineData(RolesDeUsuario.Paciente, 1)]
    public void Los_accesos_rapidos_son_tarjetas_con_icono_segun_el_rol(string rol, int tarjetas)
    {
        var cut = RenderComo("usuario@centro.test", rol);

        var accesos = cut.FindAll("a.quick-card");
        Assert.Equal(tarjetas, accesos.Count);
        Assert.All(accesos, a => Assert.Equal(2, a.QuerySelectorAll("svg.icon").Length));
    }

    [Fact]
    public void Un_error_del_resumen_usa_el_aviso_compartido_y_no_rompe_la_portada()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Servicios(new CatalogoApiFalsa(), new InicioApiFalsa
        {
            Error = new ApiException(HttpStatusCode.InternalServerError, "No se pudo cargar el resumen."),
        });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Equal("No se pudo cargar el resumen.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Contains("alert-danger", cut.Find("[role=alert]").ClassName);
        Assert.Empty(cut.FindAll(".stat-card"));
        Assert.Contains("perfil", Enlaces(cut));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup)); // el resto sigue visible
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Un_fallo_de_conexion_en_el_resumen_muestra_el_aviso_y_conserva_las_dietas(bool esSinConexion)
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Servicios(new CatalogoApiFalsa(), new InicioApiFalsa
        {
            Error = esSinConexion ? new HttpRequestException() : new TaskCanceledException(),
        });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));
    }

    [Fact]
    public void Un_error_del_catalogo_conserva_las_tarjetas_y_muestra_su_aviso()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Servicios(new CatalogoApiFalsa
        {
            ErrorAlCargarDieta = new ApiException(HttpStatusCode.InternalServerError, "No se pudo cargar el catálogo."),
        }, new InicioApiFalsa { Resumen = ResumenDeAdmin() });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Equal(6, cut.FindAll(".stat-card").Count));
        cut.WaitForAssertion(() => Assert.Contains("No se pudo cargar el catálogo.", cut.Markup));
        Assert.Contains("perfil", cut.Markup);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Un_fallo_de_conexion_en_las_dietas_muestra_el_aviso_y_conserva_las_tarjetas(bool esSinConexion)
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Servicios(new CatalogoApiFalsa
        {
            ErrorAlCargarDieta = esSinConexion ? new HttpRequestException() : new TaskCanceledException(),
        }, new InicioApiFalsa { Resumen = ResumenDeAdmin() });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Equal(6, cut.FindAll(".stat-card").Count));
        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
    }

    [Fact]
    public void Si_fallan_el_resumen_y_el_catalogo_se_conserva_el_primer_error()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Servicios(new CatalogoApiFalsa
        {
            ErrorAlCargarDieta = new ApiException(HttpStatusCode.InternalServerError, "Fallo del catálogo."),
        }, new InicioApiFalsa
        {
            Error = new ApiException(HttpStatusCode.InternalServerError, "Fallo del resumen."),
        });

        var cut = Render<Home>();

        cut.WaitForAssertion(() => Assert.Contains("Fallo del resumen.", cut.Markup));
        Assert.DoesNotContain("Fallo del catálogo.", cut.Markup);
    }
}
