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

    [Theory]
    [InlineData(RolesDeUsuario.Admin)]
    [InlineData(RolesDeUsuario.Nutricionista)]
    [InlineData(RolesDeUsuario.Paciente)]
    public void El_inicio_no_repite_los_enlaces_del_menu_lateral(string rol)
    {
        var cut = RenderComo("usuario@centro.test", rol);

        Assert.Empty(cut.FindAll("a.quick-card"));
        Assert.Empty(cut.FindAll(".quick-grid"));
        Assert.DoesNotContain("Accesos", cut.Markup);
    }

    [Theory]
    [InlineData(RolesDeUsuario.Admin, "Administrador")]
    [InlineData(RolesDeUsuario.Nutricionista, "Nutricionista")]
    [InlineData(RolesDeUsuario.Paciente, "Paciente")]
    public void La_cabecera_saluda_y_dice_el_rol_sin_nombre_de_usuario(string rol, string etiqueta)
    {
        var cut = RenderComo("ana@centro.test", rol);

        var cabecera = cut.Find(".dashboard-hero-copy").TextContent;
        Assert.Contains("Hola.", cabecera);
        Assert.DoesNotContain("ana@centro.test", cabecera);
        Assert.DoesNotContain("Hola, .", cabecera);
        Assert.Empty(cut.FindAll(".dashboard-hero-copy strong"));
        Assert.Contains(etiqueta, cabecera);
        Assert.DoesNotContain("Gestión de la generación automática", cabecera);
    }

    /// <summary>
    /// El token no trae el nombre de la persona, así que la identidad llega sin nombre: la cabecera no puede
    /// dejar un saludo roto («Hola, .»).
    /// </summary>
    [Theory]
    [InlineData(RolesDeUsuario.Admin)]
    [InlineData(RolesDeUsuario.Nutricionista)]
    [InlineData(RolesDeUsuario.Paciente)]
    public void La_cabecera_no_deja_un_saludo_roto_si_la_identidad_no_trae_nombre(string rol)
    {
        AddAuthorization().SetAuthorized(string.Empty).SetRoles(rol);
        Servicios(new CatalogoApiFalsa(), new InicioApiFalsa());

        var cut = Render<Home>();

        var cabecera = cut.Find(".dashboard-hero-copy").TextContent;
        Assert.DoesNotContain("Hola, .", cabecera);
        Assert.Contains("Hola.", cabecera);
    }

    [Fact]
    public void Un_usuario_sin_rol_conocido_ve_una_cabecera_generica()
    {
        var cut = RenderComo("alguien@centro.test", "Otro");

        var cabecera = cut.Find(".dashboard-hero-copy").TextContent;
        Assert.Contains("Panel de trabajo", cabecera);
        Assert.Contains("Gestión de menús nutricionales.", cabecera);
        Assert.DoesNotContain("alguien@centro.test", cabecera);
    }

    [Fact]
    public void El_paciente_tiene_acciones_directas_hacia_su_atencion()
    {
        var cut = RenderComo("paciente@centro.test", RolesDeUsuario.Paciente);

        var panel = cut.Find("section[aria-labelledby=portada-atencion]");
        var enlaces = panel.QuerySelectorAll("a").Select(a => (a.TextContent.Trim(), a.GetAttribute("href"))).ToList();
        Assert.Contains(("Ver mis menús", "mi-atencion#menus-asignados"), enlaces);
        Assert.Contains(("Mis valoraciones y revalorización", "mi-atencion#valoraciones"), enlaces);
    }

    [Fact]
    public void Los_enlaces_del_paciente_no_se_repiten_ni_prometen_una_accion_que_no_dan()
    {
        var cut = RenderComo("paciente@centro.test", RolesDeUsuario.Paciente);

        var panel = cut.Find("section[aria-labelledby=portada-atencion]");
        var destinos = panel.QuerySelectorAll("a").Select(a => a.GetAttribute("href")).ToList();
        Assert.Equal(destinos.Count, destinos.Distinct().Count());
        Assert.DoesNotContain("Solicitar revalorización", panel.TextContent);
    }

    [Theory]
    [InlineData(RolesDeUsuario.Admin)]
    [InlineData(RolesDeUsuario.Nutricionista)]
    public void El_personal_no_ve_la_seccion_de_atencion_del_paciente(string rol)
    {
        var cut = RenderComo("usuario@centro.test", rol);

        Assert.Empty(cut.FindAll("section[aria-labelledby=portada-atencion]"));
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
    public void El_paciente_ve_sus_metricas_con_el_nombre_del_resultado()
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
