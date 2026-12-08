using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Menus.Client.Catalogo;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="FichasNutricionalesApi"/> (fichas nutricionales) contra un <see cref="HttpMessageHandler"/> falso (issue #529, antes en CatalogoApiTests).</summary>
public sealed class FichasNutricionalesApiTests
{
    private static FichasNutricionalesApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task ObtenerFichaAlimentoAsync_pide_la_ruta_del_alimento_y_devuelve_null_en_404()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var ficha = await Crear(handler).ObtenerFichaAlimentoAsync(id);

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal($"/api/alimentos/{id}/ficha", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Null(ficha);
    }


    [Fact]
    public async Task ObtenerFichaAlimentoAsync_deserializa_la_ficha_del_alimento()
    {
        var id = Guid.NewGuid();
        var alimentoId = Guid.NewGuid();
        var json = """
            {
                "itemId": "{{ID}}",
                "porcionReferencia": {"cantidad": 100, "unidad": "g"},
                "macronutrientes": {"energia": 200, "proteinas": 10},
                "micronutrientes": {"hierro": 2},
                "alergenos": ["gluten"],
                "modoPreparacion": {"horno": 180},
                "ingredientes": [{"alimentoId": "{{IID}}", "nombre": "Avena", "aporte": {"carbohidratos": 50}}],
                "actualizadoEn": "2026-01-01T00:00:00Z"
            }
            """.Replace("{{ID}}", alimentoId.ToString()).Replace("{{IID}}", Guid.NewGuid().ToString());
        var handler = new HandlerFalso(req => Json(req, json));

        var ficha = await Crear(handler).ObtenerFichaAlimentoAsync(id);

        Assert.Equal($"/api/alimentos/{id}/ficha", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.NotNull(ficha);
        Assert.Equal(alimentoId, ficha!.ItemId);
        Assert.Equal(100, ficha.PorcionReferencia!.Cantidad);
        Assert.Equal("g", ficha.PorcionReferencia.Unidad);
        Assert.Equal(200, ficha.Macronutrientes!["energia"]!.GetValue<double>());
        Assert.Equal("gluten", Assert.Single(ficha.Alergenos));
        Assert.Equal(180, ficha.ModoPreparacion!["horno"]!.GetValue<double>());
        Assert.Single(ficha.Ingredientes);
    }


    [Fact]
    public async Task ObtenerFichaPlatoAsync_pide_la_ruta_del_plato_y_devuelve_null_en_404()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var ficha = await Crear(handler).ObtenerFichaPlatoAsync(id);

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{id}/ficha", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Null(ficha);
    }


    [Fact]
    public async Task ObtenerFichaPlatoAsync_deserializa_la_ficha_del_plato()
    {
        var id = Guid.NewGuid();
        var platoId = Guid.NewGuid();
        var json = """
            {
                "itemId": "{{ID}}",
                "porcionReferencia": {"cantidad": 350, "unidad": "ración"},
                "macronutrientes": {"energia": 450},
                "micronutrientes": {},
                "alergenos": null,
                "modoPreparacion": {"pasos": "cocinar"},
                "ingredientes": null,
                "actualizadoEn": "2026-01-01T00:00:00Z"
            }
            """.Replace("{{ID}}", platoId.ToString());
        var handler = new HandlerFalso(req => Json(req, json));

        var ficha = await Crear(handler).ObtenerFichaPlatoAsync(id);

        Assert.Equal($"/api/platos/{id}/ficha", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.NotNull(ficha);
        Assert.Equal(platoId, ficha!.ItemId);
        Assert.Equal(350, ficha.PorcionReferencia!.Cantidad);
        Assert.Null(ficha.Alergenos);
        Assert.Null(ficha.Ingredientes);
        Assert.Empty(ficha.Micronutrientes);
    }


    [Fact]
    public async Task ObtenerFichaAlimentoAsync_propaga_errores_que_no_son_404()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("""{"detail":"Error interno."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaAlimentoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.InternalServerError, error.StatusCode);
        Assert.Equal("Error interno.", error.Message);
    }


    [Fact]
    public async Task ObtenerFichaPlatoAsync_propaga_errores_que_no_son_404()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"MongoDB no responde."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaPlatoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("MongoDB no responde.", error.Message);
    }


    [Fact]
    public async Task GuardarFichaAlimentoAsync_envia_put_con_cuerpo_camelCase_y_devuelve_la_ficha_guardada()
    {
        var id = Guid.NewGuid();
        var guardadaId = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"itemId":"{{guardadaId}}","porcionReferencia":{"cantidad":100,"unidad":"g"},"macronutrientes":{"energia":200},"micronutrientes":{},"alergenos":["gluten"],"modoPreparacion":{"horno":180},"ingredientes":null}""");
        });

        var ficha = new FichaNutricional(
            id,
            new PorcionReferencia(100, "g"),
            new JsonObject { ["energia"] = 200 },
            new JsonObject(),
            ["gluten"],
            new JsonObject { ["horno"] = 180 },
            null);

        var resultado = await Crear(handler).GuardarFichaAlimentoAsync(id, ficha);

        Assert.Equal(HttpMethod.Put, handler.Recibida!.Method);
        Assert.Equal($"/api/alimentos/{id}/ficha", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.NotNull(cuerpo);
        Assert.Contains("porcionReferencia", cuerpo);
        Assert.Contains("macronutrientes", cuerpo);
        Assert.Contains("micronutrientes", cuerpo);
        Assert.Contains("alergenos", cuerpo);
        Assert.Contains("modoPreparacion", cuerpo);
        Assert.NotNull(resultado);
        Assert.Equal(guardadaId, resultado.ItemId);
    }


    [Fact]
    public async Task GuardarFichaPlatoAsync_envia_put_con_cuerpo_camelCase_y_devuelve_la_ficha_guardada()
    {
        var id = Guid.NewGuid();
        var ingredienteId = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            var json = """
                {
                    "itemId": "{{ID}}",
                    "porcionReferencia": {"cantidad": 100, "unidad": "g"},
                    "macronutrientes": {"energia": 200},
                    "micronutrientes": {},
                    "alergenos": ["gluten"],
                    "modoPreparacion": {"horno": 180},
                    "ingredientes": [{"alimentoId": "{{IID}}", "aporte": {"carbohidratos": 50}}]
                }
                """.Replace("{{ID}}", id.ToString()).Replace("{{IID}}", ingredienteId.ToString());
            return Json(req, json);
        });

        var ficha = new FichaNutricional(
            id,
            new PorcionReferencia(100, "g"),
            new JsonObject { ["energia"] = 200 },
            new JsonObject(),
            ["gluten"],
            new JsonObject { ["horno"] = 180 },
            [new IngredienteDeFicha(ingredienteId, "Avena", new JsonObject { ["carbohidratos"] = 50 })]);

        var resultado = await Crear(handler).GuardarFichaPlatoAsync(id, ficha);

        Assert.Equal(HttpMethod.Put, handler.Recibida!.Method);
        Assert.Equal($"/api/platos/{id}/ficha", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.NotNull(cuerpo);
        Assert.Contains("ingredientes", cuerpo);
        Assert.Contains(ingredienteId.ToString(), cuerpo);
        Assert.NotNull(resultado);
        Assert.Single(resultado.Ingredientes);
    }


    [Fact]
    public async Task GuardarFichaAlimentoAsync_envia_ingredientes_nulos_cuando_la_ficha_no_los_tiene()
    {
        var id = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, """{"itemId":"00000000-0000-0000-0000-000000000000"}""");
        });

        var ficha = new FichaNutricional(
            id, null, null, null, null, null, null);

        await Crear(handler).GuardarFichaAlimentoAsync(id, ficha);

        Assert.NotNull(cuerpo);
        // Ingredientes nulo se envía como null, no se omite.
        Assert.Contains("\"ingredientes\":null", cuerpo);
    }


    [Fact]
    public async Task GuardarFichaAsync_devuelve_422_con_errores_por_campo()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = new StringContent("""{"detail":"Ficha inválida.","errores":{"macronutrientes":["La energía es obligatoria."]}}""", Encoding.UTF8, "application/problem+json")
        });

        var ficha = new FichaNutricional(id, null, null, null, null, null, null);

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).GuardarFichaAlimentoAsync(id, ficha));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, error.StatusCode);
        Assert.Equal("Ficha inválida.", error.Message);
        Assert.Contains("macronutrientes", error.Errores.Keys);
        Assert.Contains("La energía es obligatoria.", error.Errores["macronutrientes"]);
    }


    [Fact]
    public async Task GuardarFichaPlatoAsync_propaga_503_mongo_no_configurado()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"La ficha nutricional no está disponible: MongoDB no está configurado."}""", Encoding.UTF8, "application/problem+json")
        });

        var ficha = new FichaNutricional(id, null, null, null, null, null, null);

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).GuardarFichaPlatoAsync(id, ficha));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("La ficha nutricional no está disponible: MongoDB no está configurado.", error.Message);
    }


    [Fact]
    public async Task ObtenerFichaAlimentoAsync_propaga_503_mongo_no_configurado()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"La ficha nutricional no está disponible: MongoDB no está configurado."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaAlimentoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("La ficha nutricional no está disponible: MongoDB no está configurado.", error.Message);
    }


    [Fact]
    public async Task ObtenerFichaPlatoAsync_propaga_503_mongo_no_configurado()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"La ficha nutricional no está disponible: MongoDB no está configurado."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaPlatoAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("La ficha nutricional no está disponible: MongoDB no está configurado.", error.Message);
    }


    [Fact]
    public async Task GuardarFichaAlimentoAsync_propaga_503_mongo_no_configurado()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Content = new StringContent("""{"detail":"La ficha nutricional no está disponible: MongoDB no está configurado."}""", Encoding.UTF8, "application/problem+json")
        });

        var ficha = new FichaNutricional(id, null, null, null, null, null, null);

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).GuardarFichaAlimentoAsync(id, ficha));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("La ficha nutricional no está disponible: MongoDB no está configurado.", error.Message);
    }


    [Fact]
    public async Task ObtenerFichaAlimentoAsync_con_respuesta_vacia_lanza_ApiException()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null", Encoding.UTF8, "application/json") });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerFichaAlimentoAsync(Guid.NewGuid()));

        Assert.Equal("La API devolvió una respuesta vacía.", error.Message);
    }


    [Fact]
    public async Task GuardarFichaAlimentoAsync_con_respuesta_vacia_lanza_ApiException()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null", Encoding.UTF8, "application/json") });
        var ficha = new FichaNutricional(Guid.NewGuid(), null, null, null, null, null, null);

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).GuardarFichaAlimentoAsync(ficha.ItemId, ficha));

        Assert.Equal("La API devolvió una respuesta vacía.", error.Message);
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
}
