using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Menus.Client.Catalogo;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="AlimentosApi"/> (alimentos) contra un <see cref="HttpMessageHandler"/> falso (issue #529, antes en CatalogoApiTests).</summary>
public sealed class AlimentosApiTests
{
    private static AlimentosApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task ListarAlimentosAsync_arma_la_ruta_paginada_con_los_filtros_presentes()
    {
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":2,"size":5}"""));
        var grupo = Guid.NewGuid();
        var nivel = Guid.NewGuid();

        await Crear(handler).ListarAlimentosAsync(grupo, null, nivel, 2, 5);

        var query = handler.Recibida!.RequestUri!.Query;
        Assert.Contains("page=2", query);
        Assert.Contains("size=5", query);
        Assert.Contains($"grupo={grupo}", query);
        Assert.Contains($"nivel={nivel}", query);
        Assert.DoesNotContain("tipo=", query);
    }


    [Fact]
    public async Task ListarTodosLosAlimentosAsync_junta_todas_las_paginas()
    {
        var idsPagina1 = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToList();
        var idsPagina2 = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToList();
        var peticiones = 0;
        var handler = new HandlerFalso(req =>
        {
            peticiones++;
            var esPrimera = req.RequestUri!.Query.Contains("page=1");
            var data = string.Join(',', (esPrimera ? idsPagina1 : idsPagina2).Select(AlimentoJson));
            return Json(req, $$"""{"data":[{{data}}],"total":110,"page":{{(esPrimera ? 1 : 2)}},"size":100}""");
        });

        var alimentos = await Crear(handler).ListarTodosLosAlimentosAsync();

        Assert.Equal(2, peticiones);
        Assert.Equal(110, alimentos.Count);
        Assert.Equal(idsPagina1.Concat(idsPagina2), alimentos.Select(a => a.Id));
    }


    [Fact]
    public async Task CrearAlimentoAsync_envia_post_con_el_formulario_y_devuelve_el_id()
    {
        var creado = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{creado}}"}"""));
        var formulario = new ClasificacionFormulario { Nombre = "Avena", GrupoNutricionalId = Guid.NewGuid() };

        var id = await Crear(handler).CrearAlimentoAsync(formulario);

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal("/api/alimentos", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Equal(creado, id);
    }


    [Fact]
    public async Task ActualizarAlimentoAsync_envia_put_solo_con_la_clasificacion()
    {
        var id = Guid.NewGuid();
        HttpRequestMessage? recibida = null;
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            recibida = req;
            cuerpo = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).ActualizarAlimentoAsync(id, new ClasificacionFormulario { Nombre = "Avena" });

        Assert.Equal(HttpMethod.Put, recibida!.Method);
        Assert.Equal($"/api/alimentos/{id}", recibida.RequestUri!.AbsolutePath);
        Assert.DoesNotContain("nombre", cuerpo, StringComparison.OrdinalIgnoreCase);
    }


    [Fact]
    public async Task EliminarAlimentoAsync_envia_delete_sin_cuerpo()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).EliminarAlimentoAsync(id);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Null(handler.Recibida.Content);
    }


    [Fact]
    public async Task LanzarSiErrorAsync_usa_el_detail_de_ProblemDetails_cuando_lo_hay()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"detail":"El alimento está en uso."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
        Assert.Equal("El alimento está en uso.", error.Message);
    }


    [Fact]
    public async Task LanzarSiErrorAsync_usa_un_mensaje_generico_si_el_cuerpo_no_es_ProblemDetails()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("<html>falla</html>", Encoding.UTF8, "text/html")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.InternalServerError, error.StatusCode);
        Assert.Equal("La API respondió 500.", error.Message);
    }


    [Fact]
    public async Task LanzarSiErrorAsync_usa_un_mensaje_generico_si_no_hay_cuerpo()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal("La API respondió 404.", error.Message);
    }


    [Fact]
    public async Task ObtenerAsync_lanza_si_la_respuesta_exitosa_viene_vacia()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null", Encoding.UTF8, "application/json") });

        await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerAlimentoAsync(Guid.NewGuid()));
    }


    [Fact]
    public async Task EnviarAsync_lanza_si_la_respuesta_exitosa_viene_vacia()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json")
        });

        await Assert.ThrowsAsync<ApiException>(() => Crear(handler).CrearAlimentoAsync(new ClasificacionFormulario()));
    }


    [Fact]
    public async Task LanzarSiErrorAsync_conserva_el_mensaje_generico_si_detail_esta_vacio()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""{"detail":" "}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal("La API respondió 400.", error.Message);
    }


    [Fact]
    public async Task LanzarSiErrorAsync_conserva_el_mensaje_generico_si_no_hay_detail()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).EliminarAlimentoAsync(Guid.NewGuid()));

        Assert.Equal("La API respondió 400.", error.Message);
    }


    private static HttpResponseMessage Json(HttpRequestMessage _, string json)
        => new(HttpStatusCode.OK) { Content = JsonContent.Create(JsonDocument.Parse(json).RootElement) };

    private sealed class HandlerFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpRequestMessage? Recibida { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Recibida = request;
            return Task.FromResult(responder(request));
        }
    }

    private static string AlimentoJson(Guid id)
        => $$"""{"id":"{{id}}","nombre":"Avena","grupoNutricionalId":"{{Guid.Empty}}","tipoPreparacionId":"{{Guid.Empty}}","nivelCaloricoId":"{{Guid.Empty}}","nutricionistaId":"{{Guid.Empty}}"}""";
}
