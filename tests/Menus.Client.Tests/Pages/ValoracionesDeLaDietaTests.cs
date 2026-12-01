using System.Net;
using Bunit;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de las valoraciones en el detalle de la dieta (#391).</summary>
public sealed class ValoracionesDeLaDietaTests : BunitContext
{
    [Fact]
    public void Lista_las_valoraciones_de_la_mas_reciente_a_la_mas_antigua_con_paciente_resultado_y_nutricionista()
    {
        var api = Servicios();
        api.DeLaDieta =
        [
            ValoracionesApiFalsa.Nueva(Guid.NewGuid(), new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc), ValoracionesApiFalsa.Mala, "Marta Ruiz"),
            ValoracionesApiFalsa.Nueva(Guid.NewGuid(), new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc)),
        ];

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("#valoraciones-de-la-dieta tbody tr").Count));
        var filas = cut.FindAll("#valoraciones-de-la-dieta tbody tr");
        var celdas = filas[0].QuerySelectorAll("td").Select(c => c.TextContent.Trim()).ToList();
        Assert.StartsWith("20/11/2026", celdas[0]);
        Assert.Equal(["Yudivián Almeida", "Buena (4)", "Lucía Pérez"], celdas[1..]);
        Assert.Contains("Mala (2)", filas[1].TextContent);
        Assert.Contains("Marta Ruiz", filas[1].TextContent);
    }

    [Fact]
    public void Sin_valoraciones_muestra_el_estado_vacio()
    {
        Servicios();

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Contains("Sin valoraciones registradas.", cut.Find("#valoraciones-de-la-dieta").TextContent));
        Assert.Empty(cut.FindAll("#valoraciones-de-la-dieta table"));
    }

    [Fact]
    public void Un_error_de_la_api_se_muestra()
    {
        var api = Servicios();
        api.ErrorAlListar = new ApiException(HttpStatusCode.Forbidden, "No puedes ver esta dieta.");

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal("No puedes ver esta dieta.", cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Sin_servidor_muestra_el_mensaje_de_conexion()
    {
        var api = Servicios();
        api.ErrorAlListar = new TaskCanceledException("tiempo agotado");

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Volver_a_pintar_con_la_misma_dieta_no_repite_la_consulta()
    {
        var api = Servicios();
        var cut = Render();
        cut.WaitForAssertion(() => Assert.Contains("Sin valoraciones registradas.", cut.Markup));

        cut.Render(ps => ps.Add(p => p.DietaId, CatalogoApiFalsa.DietaId));

        Assert.Equal(1, api.ListadosDeLaDieta);
    }

    private ValoracionesApiFalsa Servicios()
    {
        var api = new ValoracionesApiFalsa();
        Services.AddSingleton<IValoracionesApi>(api);
        return api;
    }

    private IRenderedComponent<ValoracionesDeLaDieta> Render()
        => Render<ValoracionesDeLaDieta>(ps => ps.Add(p => p.DietaId, CatalogoApiFalsa.DietaId));
}
