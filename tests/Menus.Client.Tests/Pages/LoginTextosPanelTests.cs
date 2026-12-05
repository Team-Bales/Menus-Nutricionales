using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Pages;
using Menus.Client.Services;
using Menus.Client.Tests.Services;
using Menus.Client.Tests.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de los textos del panel izquierdo de <see cref="Login"/> (issue #464).</summary>
public sealed class LoginTextosPanelTests : BunitContext
{
    private static readonly string[] TextosAntiguos =
    [
        "Nutrición clínica",
        "decisiones claras",
        "Un único lugar para el catálogo de alimentos, las dietas y el equipo nutricional.",
        "Catálogo centralizado",
        "Dietas trazables",
        "Equipo autorizado",
    ];

    private static readonly string[] TextosOriginales =
    [
        "Automatiza menús, <em>valida con rigor</em>",
        "Un sistema integral para generar, validar y auditar la alimentación clínica de cada paciente.",
        "Generación automática o manual supervisada",
        "Dietas con restricciones y control calórico",
        "Registro de consumo y resultados nutricionales",
        "Explicaciones de la valoración clínica",
    ];

    private IRenderedComponent<Login> RenderLogin(string entorno = "Production")
    {
        Servicios(entorno);
        return Render<Login>();
    }

    private void Servicios(string entorno)
    {
        Services.AddSingleton<IAutenticacionApi>(new AutenticacionApiFalsa());
        Services.AddSingleton<ISesionAutenticada>(new SesionAutenticadaFalsa());
        Services.AddSingleton<IWebAssemblyHostEnvironment>(
            new EntornoFalso(entorno));
    }

    [Fact]
    public void Muestra_el_antetítulo_original_del_panel_de_marca()
    {
        var cut = RenderLogin();

        var eyebrow = cut.Find(".login-brand-center .eyebrow");
        Assert.Equal("Plataforma hospitalaria", eyebrow.TextContent.Trim());
    }

    [Fact]
    public void Muestra_el_título_original_del_panel_de_marca()
    {
        var cut = RenderLogin();

        var titulo = cut.Find(".login-brand-title");
        // TextContent incluye el texto del <em> sin la etiqueta
        Assert.Equal("Automatiza menús, valida con rigor", titulo.TextContent.Trim());
    }

    [Fact]
    public void El_título_tiene_énfasis_en_dos_colores_con_etiqueta_em()
    {
        var cut = RenderLogin();

        var titulo = cut.Find(".login-brand-title");
        // Verifica que existe un <em> dentro del título con el texto de énfasis
        var em = titulo.QuerySelector("em");
        Assert.NotNull(em);
        Assert.Equal("valida con rigor", em.TextContent.Trim());
    }

    [Fact]
    public void Muestra_la_descripción_original_del_panel_de_marca()
    {
        var cut = RenderLogin();

        var parrafos = cut.FindAll(".login-brand-center p");
        Assert.Contains("Un sistema integral para generar, validar y auditar la alimentación clínica de cada paciente.",
            parrafos.Select(p => p.TextContent.Trim()));
    }

    [Fact]
    public void Muestra_cuatro_puntos_destacados_originales_con_icono()
    {
        var cut = RenderLogin();

        var puntos = cut.FindAll(".login-features li");
        Assert.Equal(4, puntos.Count);

        foreach (var punto in puntos)
        {
            Assert.NotNull(punto.QuerySelector(".feature-check svg.icon"));
        }

        var textos = puntos.Select(p => p.TextContent.Trim()).ToList();
        Assert.All(TextosOriginales.Skip(2), t => Assert.Contains(t, textos));
    }

    [Fact]
    public void No_afirma_que_la_ia_valora_al_paciente_sino_que_explica_la_valoracion()
    {
        var cut = RenderLogin();

        // La IA no valora: solo explica y sugiere sobre datos ya calculados (contrato IA §1, §5.4)
        Assert.DoesNotContain("Valoración con asistencia de IA", cut.Markup);

        // El texto correcto indica que la app explica la valoración
        Assert.Contains("Explicaciones de la valoración", cut.Markup);
    }

    [Fact]
    public void No_quedan_los_textos_genéricos_del_panel_anterior()
    {
        var cut = RenderLogin();

        foreach (var antiguo in TextosAntiguos)
        {
            Assert.DoesNotContain(antiguo, cut.Markup);
        }
    }

    [Fact]
    public void Todo_el_panel_esta_en_espanol_sin_frases_en_otro_idioma()
    {
        var cut = RenderLogin();

        Assert.False(cut.Markup.Contains("menu", StringComparison.OrdinalIgnoreCase));
        Assert.False(cut.Markup.Contains("nutrition", StringComparison.OrdinalIgnoreCase));
        Assert.False(cut.Markup.Contains("clinical", StringComparison.OrdinalIgnoreCase));
        Assert.False(cut.Markup.Contains("hello", StringComparison.OrdinalIgnoreCase));
        Assert.False(cut.Markup.Contains("welcome", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void El_panel_de_marca_sigue_presente_en_escritorio()
    {
        var cut = RenderLogin();

        Assert.NotNull(cut.Find(".login-brand"));
        Assert.NotNull(cut.Find(".login-panel"));
    }

    [Fact]
    public void El_formulario_de_ingreso_no_cambia()
    {
        var cut = RenderLogin();

        Assert.NotNull(cut.Find("#email"));
        Assert.NotNull(cut.Find("#password"));
        Assert.Equal("Entrar", cut.Find("button[type=submit]").TextContent.Trim());
        Assert.NotNull(cut.Find("label[for=email]"));
        Assert.NotNull(cut.Find("label[for=password]"));
    }

    [Theory]
    [InlineData("Production", false)]
    [InlineData("Development", true)]
    public void La_nota_de_credenciales_de_ejemplo_solo_se_muestra_en_desarrollo(string entorno, bool seMuestra)
    {
        var cut = RenderLogin(entorno);

        if (seMuestra)
        {
            Assert.Contains("datos de ejemplo", cut.Markup);
        }
        else
        {
            Assert.DoesNotContain("datos de ejemplo", cut.Markup);
        }
    }

    private sealed class EntornoFalso(string environment) : IWebAssemblyHostEnvironment
    {
        public string BaseAddress => "http://localhost/";
        public string Environment { get; } = environment;
    }
}
