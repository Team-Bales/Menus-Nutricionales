using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de <see cref="CatalogoAlimentos"/>: filtros, paginación y navegación (issue #65).</summary>
public sealed class CatalogoAlimentosTests : BunitContext
{
    /// <summary>
    /// Las páginas del catálogo exigen un rol; las pruebas entran como el nutricionista que describió los ítems del
    /// falso (RS-02).
    /// </summary>
    public CatalogoAlimentosTests()
    {
        AddAuthorization().SetAuthorized("nutricionista@centro.test").SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims([new Claim(ClaimsDeSesion.EntidadId, CatalogoApiFalsa.Descriptor.ToString())]);
    }

    private static AngleSharp.Dom.IElement Boton(IRenderedComponent<CatalogoAlimentos> cut, string texto)
        => cut.FindAll("button").Single(b => b.TextContent.Trim() == texto);

    [Fact]
    public void Filtrar_pide_la_pagina_con_los_filtros_elegidos()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find("#tipo").Change(CatalogoApiFalsa.Tipo.ToString());
        cut.Find("button.btn-outline-primary.flex-grow-1").Click();

        cut.WaitForAssertion(() =>
        {
            var (grupo, tipo, _, page, _) = api.UltimaConsultaAlimentos!.Value;
            Assert.Equal(CatalogoApiFalsa.Grupo, grupo);
            Assert.Equal(CatalogoApiFalsa.Tipo, tipo);
            Assert.Equal(1, page);
        });
    }

    [Fact]
    public void Limpiar_filtros_los_resetea_y_recarga_la_primera_pagina()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find("button[title='Limpiar filtros']").Click();

        cut.WaitForAssertion(() =>
        {
            var (grupo, tipo, nivel, page, _) = api.UltimaConsultaAlimentos!.Value;
            Assert.Null(grupo);
            Assert.Null(tipo);
            Assert.Null(nivel);
            Assert.Equal(1, page);
        });
    }

    [Fact]
    public void Paginacion_anterior_y_siguiente_cambian_de_pagina()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();
        // La consulta sale antes de que la página termine de cargar: hasta entonces no están los botones (#366).
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, api.UltimaConsultaAlimentos!.Value.Page);
            Assert.DoesNotContain("Cargando", cut.Markup);
        });

        cut.FindAll("button").Single(b => b.TextContent == "Anterior").Click();
        cut.WaitForAssertion(() => Assert.Equal(1, api.UltimaConsultaAlimentos!.Value.Page));
    }

    [Fact]
    public void Al_borrar_el_unico_alimento_de_la_ultima_pagina_retrocede_a_la_anterior()
    {
        // Repro de la revisión: 21 alimentos, página 3 con uno solo; al borrarlo, la API no recorta la página.
        var api = new CatalogoApiFalsa { PaginarAlimentos = true, EliminarDelListado = true };
        api.Alimentos = [.. Enumerable.Range(1, 21).Select(i => new Alimento(
            Guid.NewGuid(), $"Alimento {i}", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo,
            CatalogoApiFalsa.Nivel, CatalogoApiFalsa.Descriptor))];
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Alimento 1", cut.Markup));

        Boton(cut, "Siguiente").Click();
        cut.WaitForAssertion(() => Assert.Contains("Alimento 11", cut.Markup));
        Boton(cut, "Siguiente").Click();
        cut.WaitForAssertion(() => Assert.Contains("Alimento 21", cut.Markup));
        Assert.Single(cut.FindAll("tbody tr"));

        cut.Find("button.btn-outline-danger").Click();
        Boton(cut, "Sí, eliminar").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, api.UltimaConsultaAlimentos!.Value.Page);
            Assert.Contains("Página 2 de 2", cut.Markup);
            Assert.Contains("Alimento 20", cut.Markup);
            Assert.DoesNotContain("Alimento 21", cut.Markup);
        });
        Assert.Equal(10, cut.FindAll("tbody tr").Count);
    }

    [Fact]
    public void La_confirmacion_aparece_en_la_fila_siguiente_al_alimento_que_se_elimina()
    {
        // En una página larga, un aviso arriba quedaría fuera de la vista de quien pulsó en las últimas filas.
        var api = new CatalogoApiFalsa();
        api.Alimentos.Add(new(Guid.NewGuid(), "Arroz", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, CatalogoApiFalsa.Descriptor));
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Arroz", cut.Markup));

        cut.FindAll("button.btn-outline-danger")[1].Click();

        var filas = cut.FindAll("tbody tr");
        Assert.Equal(3, filas.Count);
        Assert.Equal("Arroz", filas[1].Children[0].TextContent.Trim());
        Assert.NotNull(filas[2].QuerySelector("#confirmar-eliminar"));
        Assert.Contains("«Arroz»", filas[2].TextContent);
    }

    [Fact]
    public void Un_doble_clic_en_si_eliminar_lo_elimina_una_vez()
    {
        // El botón se deshabilita, pero un segundo clic puede llegar antes de que el navegador lo repinte.
        var api = new CatalogoApiFalsa { PausaAlEliminar = new TaskCompletionSource() };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        cut.Find("button.btn-outline-danger").Click();

        Boton(cut, "Sí, eliminar").Click();
        cut.WaitForAssertion(() => Assert.True(Boton(cut, "Sí, eliminar").HasAttribute("disabled")));
        Boton(cut, "Sí, eliminar").Click();
        api.PausaAlEliminar.SetResult();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#confirmar-eliminar")));
        Assert.Equal(1, api.Eliminaciones);
    }

    [Fact]
    public void Eliminar_pide_confirmacion_y_solo_borra_al_confirmar()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();

        Assert.Contains("¿Eliminar el alimento «Avena»?", cut.Find("#confirmar-eliminar").TextContent);
        Assert.Null(api.UltimoEliminado);

        Boton(cut, "Sí, eliminar").Click();

        cut.WaitForAssertion(() => Assert.Equal(CatalogoApiFalsa.AlimentoId, api.UltimoEliminado));
        Assert.Empty(cut.FindAll("#confirmar-eliminar"));
    }

    [Fact]
    public void Conservarlo_cierra_la_confirmacion_sin_borrar()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();
        Boton(cut, "No, conservarlo").Click();

        Assert.Empty(cut.FindAll("#confirmar-eliminar"));
        Assert.Null(api.UltimoEliminado);
    }

    [Fact]
    public void Un_error_al_eliminar_se_muestra_y_cierra_la_confirmacion()
    {
        var api = new CatalogoApiFalsa { ErrorAlEliminar = ErrorDePrueba.Conflicto("El alimento es ingrediente de algún plato.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();
        Boton(cut, "Sí, eliminar").Click();

        cut.WaitForAssertion(() => Assert.Contains("El alimento es ingrediente de algún plato.", cut.Markup));
        Assert.Empty(cut.FindAll("#confirmar-eliminar"));
    }

    [Fact]
    public void Editar_y_eliminar_solo_aparecen_en_los_alimentos_que_describio_el_nutricionista()
    {
        // RS-02 (ADR-012): la API rechaza editar o eliminar un alimento ajeno, así que no se ofrece.
        var api = new CatalogoApiFalsa();
        api.Alimentos.Add(new(Guid.NewGuid(), "Arroz", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, Guid.NewGuid()));
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Arroz", cut.Markup));

        var botones = cut.FindAll("tbody tr").ToDictionary(
            fila => fila.QuerySelector("td")!.TextContent.Trim(),
            fila => fila.QuerySelectorAll("button").Select(b => b.TextContent.Trim()).ToArray());
        Assert.Equal(["Ver", "Editar", "Eliminar"], botones["Avena"]);
        Assert.Equal(["Ver"], botones["Arroz"]);
    }

    [Fact]
    public void Nuevo_y_editar_navegan_a_las_rutas_correctas()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.Find("button.btn-primary").Click();
        cut.WaitForAssertion(() => Assert.EndsWith("/catalogo/alimentos/nuevo", nav.Uri));

        cut.Find("button.btn-outline-primary.me-2").Click();
        cut.WaitForAssertion(() => Assert.EndsWith($"/catalogo/alimentos/{CatalogoApiFalsa.AlimentoId}/editar", nav.Uri));
    }

    [Fact]
    public void Un_error_al_cargar_los_nomencladores_no_impide_ver_la_pagina_de_alimentos()
    {
        // CargarPagina corre después y resetea _error, así que la página sigue siendo usable aunque
        // los selectores de filtro queden vacíos.
        var api = new CatalogoApiFalsa { ErrorAlCargarNomencladores = ErrorDePrueba.Conflicto("No se pudieron cargar los nomencladores.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();

        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.DoesNotContain("No se pudieron cargar los nomencladores.", cut.Markup);
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_cargar_los_alimentos()
    {
        var api = new CatalogoApiFalsa { ErrorAlCargarAlimento = ErrorDePrueba.Conflicto("No se pudieron cargar los alimentos.") };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar los alimentos.", cut.Markup));
    }

    [Fact]
    public void Sin_resultados_muestra_la_fila_vacia()
    {
        var api = new CatalogoApiFalsa { Alimentos = [] };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<CatalogoAlimentos>();

        cut.WaitForAssertion(() => Assert.Contains("No hay alimentos con esos filtros.", cut.Markup));
    }

    [Fact]
    public void Ver_navega_al_detalle_del_alimento()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<CatalogoAlimentos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));

        cut.FindAll("button").First(b => b.TextContent.Trim() == "Ver").Click();

        cut.WaitForAssertion(() => Assert.EndsWith($"/catalogo/alimentos/{CatalogoApiFalsa.AlimentoId}", nav.Uri));
    }
}
