using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de <see cref="CatalogoPlatos"/>: filtros, paginación, navegación y borrado (issue #65).</summary>
public sealed class CatalogoPlatosTests : BunitContext
{
    /// <summary>
    /// Las páginas del catálogo exigen un rol; las pruebas entran como el nutricionista que describió los ítems del
    /// falso (RS-02).
    /// </summary>
    public CatalogoPlatosTests()
    {
        AddAuthorization().SetAuthorized("nutricionista@centro.test").SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims([new Claim(ClaimsDeSesion.EntidadId, CatalogoApiFalsa.Descriptor.ToString())]);
    }

    private static AngleSharp.Dom.IElement Boton(IRenderedComponent<CatalogoPlatos> cut, string texto)
        => cut.FindAll("button").Single(b => b.TextContent.Trim() == texto);

    [Fact]
    public void Filtrar_pide_la_pagina_con_los_filtros_elegidos()
    {
        var api = new CatalogoApiFalsa();
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("#nivel").Change(CatalogoApiFalsa.Nivel.ToString());
        cut.Find("button.btn-outline-primary.flex-grow-1").Click();

        cut.WaitForAssertion(() =>
        {
            var (_, _, nivel, page, _) = api.UltimaConsultaPlatos!.Value;
            Assert.Equal(CatalogoApiFalsa.Nivel, nivel);
            Assert.Equal(1, page);
        });
    }

    [Fact]
    public void Limpiar_filtros_los_resetea_y_recarga_la_primera_pagina()
    {
        var api = new CatalogoApiFalsa();
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("#grupo").Change(CatalogoApiFalsa.Grupo.ToString());
        cut.Find(".card.shadow-sm.mb-4 button.btn-outline-secondary").Click();

        cut.WaitForAssertion(() =>
        {
            var (grupo, tipo, nivel, page, _) = api.UltimaConsultaPlatos!.Value;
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
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.FindAll("button").Single(b => b.TextContent == "Siguiente").Click();
        // La consulta sale antes de que la página termine de cargar: hasta entonces no están los botones (#366).
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, api.UltimaConsultaPlatos!.Value.Page);
            Assert.DoesNotContain("Cargando", cut.Markup);
        });

        cut.FindAll("button").Single(b => b.TextContent == "Anterior").Click();
        cut.WaitForAssertion(() => Assert.Equal(1, api.UltimaConsultaPlatos!.Value.Page));
    }

    [Fact]
    public void Un_error_al_cargar_los_nomencladores_no_impide_ver_la_pagina_de_platos()
    {
        var api = new CatalogoApiFalsa { ErrorAlCargarNomencladores = ErrorDePrueba.Conflicto("No se pudieron cargar los nomencladores.") };
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();

        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));
    }

    [Fact]
    public void Nuevo_detalle_y_editar_navegan_a_las_rutas_correctas()
    {
        Services.AgregarCatalogo(new CatalogoApiFalsa());
        var nav = Services.GetRequiredService<BunitNavigationManager>();

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("button.btn-primary").Click();
        cut.WaitForAssertion(() => Assert.EndsWith("/catalogo/platos/nuevo", nav.Uri));

        cut.Find("button.btn-outline-secondary.me-1").Click();
        cut.WaitForAssertion(() => Assert.EndsWith($"/catalogo/platos/{CatalogoApiFalsa.PlatoId}", nav.Uri));

        cut.Find("button.btn-outline-primary.me-1").Click();
        cut.WaitForAssertion(() => Assert.EndsWith($"/catalogo/platos/{CatalogoApiFalsa.PlatoId}/editar", nav.Uri));
    }

    [Fact]
    public void Al_borrar_el_unico_plato_de_la_ultima_pagina_retrocede_a_la_anterior()
    {
        // Repro de la revisión: 21 platos, página 3 con uno solo; al borrarlo, la API no recorta la página.
        var api = new CatalogoApiFalsa { PaginarPlatos = true, EliminarDelListado = true };
        api.Platos = [.. Enumerable.Range(1, 21).Select(i => new Plato(
            Guid.NewGuid(), $"Plato {i}", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo,
            CatalogoApiFalsa.Nivel, CatalogoApiFalsa.Descriptor, 1))];
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Plato 1", cut.Markup));

        Boton(cut, "Siguiente").Click();
        cut.WaitForAssertion(() => Assert.Contains("Plato 11", cut.Markup));
        Boton(cut, "Siguiente").Click();
        cut.WaitForAssertion(() => Assert.Contains("Plato 21", cut.Markup));
        Assert.Single(cut.FindAll("tbody tr"));

        cut.Find("button.btn-outline-danger").Click();
        Boton(cut, "Sí, eliminar").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, api.UltimaConsultaPlatos!.Value.Page);
            Assert.Contains("Página 2 de 2", cut.Markup);
            Assert.Contains("Plato 20", cut.Markup);
            Assert.DoesNotContain("Plato 21", cut.Markup);
        });
        Assert.Equal(10, cut.FindAll("tbody tr").Count);
    }

    [Fact]
    public void La_confirmacion_aparece_en_la_fila_siguiente_al_plato_que_se_elimina()
    {
        // En una página larga, un aviso arriba quedaría fuera de la vista de quien pulsó en las últimas filas.
        var api = new CatalogoApiFalsa();
        api.Platos.Add(new(Guid.NewGuid(), "Sopa", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, CatalogoApiFalsa.Descriptor, 1));
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Sopa", cut.Markup));

        cut.FindAll("button.btn-outline-danger")[1].Click();

        var filas = cut.FindAll("tbody tr");
        Assert.Equal(3, filas.Count);
        Assert.Equal("Sopa", filas[1].Children[0].TextContent.Trim());
        Assert.NotNull(filas[2].QuerySelector("#confirmar-eliminar"));
        Assert.Contains("«Sopa»", filas[2].TextContent);
    }

    [Fact]
    public void Un_doble_clic_en_si_eliminar_lo_elimina_una_vez()
    {
        // El botón se deshabilita, pero un segundo clic puede llegar antes de que el navegador lo repinte.
        var api = new CatalogoApiFalsa { PausaAlEliminar = new TaskCompletionSource() };
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));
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
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();

        Assert.Contains("¿Eliminar el plato «Avena con leche»?", cut.Find("#confirmar-eliminar").TextContent);
        Assert.Null(api.UltimoEliminado);

        Boton(cut, "Sí, eliminar").Click();

        // La API falsa registra el borrado antes de que la página cierre la confirmación: se espera el cierre.
        cut.WaitForAssertion(() => Assert.Equal(CatalogoApiFalsa.PlatoId, api.UltimoEliminado));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#confirmar-eliminar")));
    }

    [Fact]
    public void Conservarlo_cierra_la_confirmacion_sin_borrar()
    {
        var api = new CatalogoApiFalsa();
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();

        // La confirmación se renderiza tras el clic; se espera a que esté visible
        // (estado observable) antes de buscar el botón "No, conservarlo".
        cut.WaitForAssertion(() =>
        {
            var confirmar = cut.Find("#confirmar-eliminar");
            Assert.Contains("¿Eliminar el plato «Avena con leche»?", confirmar.TextContent);
            Assert.Contains(cut.FindAll("#confirmar-eliminar button"), b => b.TextContent.Trim() == "No, conservarlo");
        });

        Boton(cut, "No, conservarlo").Click();

        Assert.Empty(cut.FindAll("#confirmar-eliminar"));
        Assert.Null(api.UltimoEliminado);
    }

    [Fact]
    public void Editar_y_eliminar_solo_aparecen_en_los_platos_que_describio_el_nutricionista()
    {
        // RS-02 (ADR-012): la API rechaza editar o eliminar un plato ajeno, así que no se ofrece.
        var api = new CatalogoApiFalsa();
        api.Platos.Add(new(Guid.NewGuid(), "Sopa", CatalogoApiFalsa.Grupo, CatalogoApiFalsa.Tipo, CatalogoApiFalsa.Nivel, Guid.NewGuid(), 1));
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Sopa", cut.Markup));

        var botones = cut.FindAll("tbody tr").ToDictionary(
            fila => fila.QuerySelector("td")!.TextContent.Trim(),
            fila => fila.QuerySelectorAll("button").Select(b => b.TextContent.Trim()).ToArray());
        Assert.Equal(["Detalle", "Editar", "Eliminar"], botones["Avena con leche"]);
        Assert.Equal(["Detalle"], botones["Sopa"]);
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_eliminar()
    {
        var api = new CatalogoApiFalsa { ErrorAlEliminar = ErrorDePrueba.Conflicto("El plato está asignado a un menú.") };
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();
        cut.WaitForAssertion(() => Assert.Contains("Avena con leche", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();
        Boton(cut, "Sí, eliminar").Click();

        cut.WaitForAssertion(() => Assert.Contains("El plato está asignado a un menú.", cut.Markup));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#confirmar-eliminar")));
    }

    [Fact]
    public void Muestra_el_error_de_la_api_si_falla_al_cargar_los_platos()
    {
        var api = new CatalogoApiFalsa { ErrorAlCargarPlato = ErrorDePrueba.Conflicto("No se pudieron cargar los platos.") };
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar los platos.", cut.Markup));
    }

    [Fact]
    public void Sin_resultados_muestra_la_fila_vacia()
    {
        var api = new CatalogoApiFalsa { Platos = [] };
        Services.AgregarCatalogo(api);

        var cut = Render<CatalogoPlatos>();

        cut.WaitForAssertion(() => Assert.Contains("No hay platos con esos filtros.", cut.Markup));
    }
}
