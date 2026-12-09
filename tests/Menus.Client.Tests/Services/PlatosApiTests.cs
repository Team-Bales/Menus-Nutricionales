using System.Net;
using System.Text;
using Menus.Client.Catalogo;
using Menus.Client.Services;
using static Menus.Client.Tests.Services.ClienteDeCatalogoDePrueba;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="PlatosApi"/> (platos) contra un <see cref="HttpMessageHandler"/> falso (issue #529, antes en CatalogoApiTests).</summary>
public sealed class PlatosApiTests
{

    [Fact]
    public async Task CrearPlatoAsync_envia_la_clasificacion_y_los_ingredientes()
    {
        var creado = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"id":"{{creado}}"}""");
        });
        var ingredientes = new List<IngredienteFormulario> { new() { AlimentoId = Guid.NewGuid(), Cantidad = 2m } };

        var id = await Crear<PlatosApi>(handler).CrearPlatoAsync(new ClasificacionFormulario { Nombre = "Avena con leche" }, ingredientes);

        Assert.Equal(creado, id);
        Assert.Contains("ingredientes", cuerpo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ListarPlatosAsync_arma_la_ruta_paginada_con_el_filtro_de_tipo()
    {
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":1,"size":10}"""));
        var tipo = Guid.NewGuid();

        await Crear<PlatosApi>(handler).ListarPlatosAsync(null, tipo, null, 1, 10);

        var query = handler.Recibida!.RequestUri!.Query;
        Assert.Contains($"tipo={tipo}", query);
        Assert.DoesNotContain("grupo=", query);
        Assert.DoesNotContain("nivel=", query);
    }

    [Fact]
    public async Task ObtenerPlatoAsync_pide_la_ruta_del_plato()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{id}}","nombre":"Avena con leche","grupoNutricionalId":"{{Guid.Empty}}","tipoPreparacionId":"{{Guid.Empty}}","nivelCaloricoId":"{{Guid.Empty}}","nutricionistaId":"{{Guid.Empty}}","ingredientes":[]}"""));

        var plato = await Crear<PlatosApi>(handler).ObtenerPlatoAsync(id);

        Assert.Equal($"/api/platos/{id}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal(id, plato.Id);
    }

    [Fact]
    public async Task ActualizarPlatoAsync_envia_put_solo_con_la_clasificacion()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear<PlatosApi>(handler).ActualizarPlatoAsync(id, new ClasificacionFormulario { Nombre = "Avena con leche" });

        Assert.Equal(HttpMethod.Put, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{id}", handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task EliminarPlatoAsync_envia_delete_sin_cuerpo()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear<PlatosApi>(handler).EliminarPlatoAsync(id);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{id}", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Null(handler.Recibida.Content);
    }

    [Fact]
    public async Task AgregarIngredienteAsync_envia_post_a_la_ruta_del_plato()
    {
        var platoId = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear<PlatosApi>(handler).AgregarIngredienteAsync(platoId, new IngredienteFormulario { AlimentoId = Guid.NewGuid(), Cantidad = 1m });

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{platoId}/ingredientes", handler.Recibida.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task QuitarIngredienteAsync_envia_delete_a_la_ruta_del_alimento()
    {
        var platoId = Guid.NewGuid();
        var alimentoId = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear<PlatosApi>(handler).QuitarIngredienteAsync(platoId, alimentoId);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{platoId}/ingredientes/{alimentoId}", handler.Recibida.RequestUri!.AbsolutePath);
    }

}
