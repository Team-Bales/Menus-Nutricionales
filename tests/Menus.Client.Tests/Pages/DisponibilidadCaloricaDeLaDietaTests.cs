using System.Net;
using Bunit;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de la disponibilidad calórica en el detalle de la dieta (R1, #395).</summary>
public sealed class DisponibilidadCaloricaDeLaDietaTests : BunitContext
{
    private readonly CatalogoApiFalsa _api = new();

    public DisponibilidadCaloricaDeLaDietaTests() => Services.AddSingleton<ICatalogoApi>(_api);

    [Fact]
    public void Muestra_los_tres_niveles_con_los_compatibles_y_la_distribucion_de_los_menus_finales()
    {
        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("#disponibilidad-calorica tbody tr").Count));
        Assert.Equal(
            ["Nivel calórico", "Compatibles en el banco", "En los menús finales"],
            cut.FindAll("#disponibilidad-calorica thead th").Select(c => c.TextContent.Trim()));
        Assert.Equal(
            [["Bajo", "20", "6 (60 %)"], ["Medio", "14", "3 (30 %)"], ["Alto", "7", "1 (10 %)"]],
            Filas(cut));
        Assert.Equal([CatalogoApiFalsa.DietaId], _api.ConsultasDeDisponibilidad);
    }

    [Fact]
    public void El_porcentaje_se_redondea_al_entero_mas_cercano()
    {
        _api.Disponibilidad = new(CatalogoApiFalsa.DietaId,
        [
            new(CatalogoApiFalsa.NivelBajo, "Bajo", 3, 1),
            new(CatalogoApiFalsa.NivelMedio, "Medio", 3, 2),
            new(CatalogoApiFalsa.NivelAlto, "Alto", 0, 0),
        ]);

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("#disponibilidad-calorica tbody tr").Count));
        Assert.Equal(["1 (33 %)", "2 (67 %)", "0 (0 %)"], Filas(cut).Select(f => f[2]));
    }

    [Fact]
    public void Sin_menus_finales_muestra_los_compatibles_y_el_estado_vacio_de_la_distribucion()
    {
        _api.Disponibilidad = new(CatalogoApiFalsa.DietaId,
        [
            new(CatalogoApiFalsa.NivelBajo, "Bajo", 20, 0),
            new(CatalogoApiFalsa.NivelMedio, "Medio", 14, 0),
            new(CatalogoApiFalsa.NivelAlto, "Alto", 7, 0),
        ]);

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("#disponibilidad-calorica tbody tr").Count));
        Assert.Equal([["Bajo", "20"], ["Medio", "14"], ["Alto", "7"]], Filas(cut));
        Assert.Contains(
            "Esta dieta todavía no tiene menús finales",
            cut.Find("#disponibilidad-calorica").TextContent);
    }

    [Fact]
    public void Mientras_carga_muestra_el_estado_de_carga()
    {
        _api.PausaAlCargarDisponibilidad = new TaskCompletionSource();

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Contains("Cargando disponibilidad calórica…", cut.Find("#disponibilidad-calorica").TextContent));
        Assert.Empty(cut.FindAll("#disponibilidad-calorica table"));

        _api.PausaAlCargarDisponibilidad.SetResult();

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("#disponibilidad-calorica tbody tr").Count));
        Assert.DoesNotContain("Cargando", cut.Find("#disponibilidad-calorica").TextContent);
    }

    [Fact]
    public void Un_error_de_la_api_se_muestra()
    {
        _api.ErrorAlCargarDisponibilidad = new ApiException(HttpStatusCode.NotFound, "La dieta no existe.");

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal("La dieta no existe.", cut.Find("#disponibilidad-calorica [role=alert]").TextContent.Trim()));
        Assert.Empty(cut.FindAll("#disponibilidad-calorica table"));
    }

    [Fact]
    public void Sin_servidor_muestra_el_mensaje_de_conexion()
    {
        _api.ErrorAlCargarDisponibilidad = new HttpRequestException("sin conexión");

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal(MensajesDeConexion.SinServidor, cut.Find("#disponibilidad-calorica [role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Una_version_nueva_vuelve_a_consultar_y_muestra_lo_nuevo()
    {
        var cut = Render();
        cut.WaitForAssertion(() => Assert.Equal("20", Filas(cut)[0][1]));
        _api.Disponibilidad = _api.Disponibilidad with
        {
            PorNivel = [.. _api.Disponibilidad.PorNivel.Select(n => n with { ItemsDelBanco = n.ItemsDelBanco - 5 })],
        };

        cut.Render(ps => ps.Add(p => p.DietaId, CatalogoApiFalsa.DietaId).Add(p => p.Version, 1));

        cut.WaitForAssertion(() => Assert.Equal(["15", "9", "2"], Filas(cut).Select(f => f[1])));
        Assert.Equal(2, _api.ConsultasDeDisponibilidad.Count);
    }

    [Fact]
    public void Volver_a_pintar_con_la_misma_dieta_y_version_no_repite_la_consulta()
    {
        var cut = Render();
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("#disponibilidad-calorica tbody tr").Count));

        cut.Render(ps => ps.Add(p => p.DietaId, CatalogoApiFalsa.DietaId).Add(p => p.Version, 0));

        Assert.Single(_api.ConsultasDeDisponibilidad);
    }

    [Fact]
    public void Si_falla_la_recarga_no_queda_la_tabla_anterior()
    {
        var cut = Render();
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("#disponibilidad-calorica tbody tr").Count));
        _api.ErrorAlCargarDisponibilidad = new ApiException(HttpStatusCode.InternalServerError, "Falló el cálculo.");

        cut.Render(ps => ps.Add(p => p.DietaId, CatalogoApiFalsa.DietaId).Add(p => p.Version, 1));

        cut.WaitForAssertion(() => Assert.Equal("Falló el cálculo.", cut.Find("#disponibilidad-calorica [role=alert]").TextContent.Trim()));
        Assert.Empty(cut.FindAll("#disponibilidad-calorica table"));
    }

    [Fact]
    public async Task Una_respuesta_vieja_no_pisa_a_la_nueva()
    {
        // La primera consulta queda colgada; la segunda (versión 1) responde antes con otros números.
        var primera = new TaskCompletionSource();
        _api.PausaAlCargarDisponibilidad = primera;
        var cut = Render();
        cut.WaitForAssertion(() => Assert.Single(_api.ConsultasDeDisponibilidad));

        _api.PausaAlCargarDisponibilidad = null;
        var original = _api.Disponibilidad;
        _api.Disponibilidad = original with
        {
            PorNivel = [.. original.PorNivel.Select(n => n with { ItemsDelBanco = 99 })],
        };
        cut.Render(ps => ps.Add(p => p.DietaId, CatalogoApiFalsa.DietaId).Add(p => p.Version, 1));
        cut.WaitForAssertion(() => Assert.Equal(["99", "99", "99"], Filas(cut).Select(f => f[1])));

        // Ahora responde la primera, con los datos de antes: no debe reemplazar a la segunda.
        _api.Disponibilidad = original;
        primera.SetResult();
        cut.WaitForAssertion(() => Assert.Equal(2, _api.DisponibilidadesEntregadas));

        // La continuación del componente va a la cola del renderizador: se vacía antes de mirar.
        for (var i = 0; i < 5; i++)
        {
            await cut.InvokeAsync(() => { });
        }

        Assert.Equal(["99", "99", "99"], Filas(cut).Select(f => f[1]));
    }

    private IRenderedComponent<DisponibilidadCaloricaDeLaDieta> Render()
        => Render<DisponibilidadCaloricaDeLaDieta>(ps => ps.Add(p => p.DietaId, CatalogoApiFalsa.DietaId));

    private static List<List<string>> Filas(IRenderedComponent<DisponibilidadCaloricaDeLaDieta> cut)
        => [.. cut.FindAll("#disponibilidad-calorica tbody tr")
            .Select(f => f.QuerySelectorAll("td").Select(c => c.TextContent.Trim()).ToList())];
}
