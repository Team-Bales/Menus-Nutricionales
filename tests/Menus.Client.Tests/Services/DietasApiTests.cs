using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Menus.Client.Catalogo;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="DietasApi"/> (dietas) contra un <see cref="HttpMessageHandler"/> falso (issue #529, antes en CatalogoApiTests).</summary>
public sealed class DietasApiTests
{
    private static DietasApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task ListarDietasAsync_arma_la_ruta_paginada_con_el_programa()
    {
        var programa = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":2,"size":5}"""));

        await Crear(handler).ListarDietasAsync(programa, 2, 5);

        var query = handler.Recibida!.RequestUri!.Query;
        Assert.Equal("/api/dietas", handler.Recibida.RequestUri.AbsolutePath);
        Assert.Contains($"programa={programa}", query);
        Assert.Contains("page=2", query);
        Assert.Contains("size=5", query);
    }


    [Fact]
    public async Task ListarDietasAsync_no_incluye_programa_si_no_se_filtra()
    {
        var handler = new HandlerFalso(req => Json(req, """{"data":[],"total":0,"page":1,"size":10}"""));

        await Crear(handler).ListarDietasAsync(null, 1, 10);

        Assert.DoesNotContain("programa=", handler.Recibida!.RequestUri!.Query);
    }


    [Fact]
    public async Task ObtenerDietaAsync_pide_la_ruta_y_deserializa_las_relaciones()
    {
        var dietaId = Guid.NewGuid();
        var grupoId = Guid.NewGuid();
        var restriccionId = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req,
            $$"""{"id":"{{dietaId}}","nombre":"Basal","programaAtencionId":"{{Guid.Empty}}","grupos":[{"grupoNutricionalId":"{{grupoId}}","tipo":1}],"restricciones":["{{restriccionId}}"]}"""));

        var dieta = await Crear(handler).ObtenerDietaAsync(dietaId);

        Assert.Equal($"/api/dietas/{dietaId}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal("Basal", dieta.Nombre);
        Assert.Equal(new GrupoCubierto(grupoId, TipoCobertura.Restringido), Assert.Single(dieta.Grupos));
        Assert.Equal([restriccionId], dieta.Restricciones);
    }


    [Fact]
    public async Task ObtenerDisponibilidadCaloricaAsync_pide_la_ruta_de_la_dieta_y_deserializa_los_niveles_en_su_orden()
    {
        var dietaId = Guid.NewGuid();
        var bajo = Guid.NewGuid();
        var alto = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req,
            $$"""{"dietaId":"{{dietaId}}","porNivel":[{"nivelCaloricoId":"{{bajo}}","nivelCaloricoNombre":"Bajo","itemsDelBanco":12,"itemsEnMenusFinales":3},{"nivelCaloricoId":"{{alto}}","nivelCaloricoNombre":"Alto","itemsDelBanco":5,"itemsEnMenusFinales":0}]}"""));

        var disponibilidad = await Crear(handler).ObtenerDisponibilidadCaloricaAsync(dietaId);

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}/disponibilidad-calorica", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Equal(dietaId, disponibilidad.DietaId);
        Assert.Equal(
            [new DisponibilidadPorNivel(bajo, "Bajo", 12, 3), new DisponibilidadPorNivel(alto, "Alto", 5, 0)],
            disponibilidad.PorNivel);
    }


    [Fact]
    public async Task ObtenerDisponibilidadCaloricaAsync_de_una_dieta_que_no_existe_lanza_el_404_con_su_mensaje()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent("""{"detail":"La dieta no existe."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerDisponibilidadCaloricaAsync(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);
        Assert.Equal("La dieta no existe.", error.Message);
    }


    [Fact]
    public async Task AgregarGrupoDietaAsync_envia_el_tipo_de_cobertura_a_la_ruta_de_la_dieta()
    {
        var dietaId = Guid.NewGuid();
        var grupoId = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).AgregarGrupoDietaAsync(dietaId, new GrupoCubiertoFormulario
        {
            GrupoNutricionalId = grupoId,
            Tipo = TipoCobertura.Restringido,
        });

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}/grupos", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Contains(grupoId.ToString(), cuerpo);
        Assert.Contains("1", cuerpo);
    }


    [Fact]
    public async Task CrearDietaAsync_envia_nombre_programa_grupos_y_restricciones_y_devuelve_el_id()
    {
        var creada = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var grupo = Guid.NewGuid();
        var restriccion = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"id":"{{creada}}"}""");
        });

        var id = await Crear(handler).CrearDietaAsync(new DietaFormulario
        {
            Nombre = "Dieta renal",
            ProgramaAtencionId = programa,
            Grupos = [new() { GrupoNutricionalId = grupo, Tipo = TipoCobertura.Requerido }],
            Restricciones = [restriccion],
        });

        Assert.Equal(creada, id);
        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal("/api/dietas", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("Dieta renal", json.RootElement.GetProperty("nombre").GetString());
        Assert.Equal(programa, json.RootElement.GetProperty("programaAtencionId").GetGuid());
        var grupos = json.RootElement.GetProperty("grupos");
        Assert.Equal(grupo, grupos[0].GetProperty("grupoNutricionalId").GetGuid());
        Assert.Equal((int)TipoCobertura.Requerido, grupos[0].GetProperty("tipo").GetInt32());
        Assert.Equal(restriccion, json.RootElement.GetProperty("restricciones")[0].GetGuid());
    }


    [Fact]
    public async Task ActualizarDietaAsync_envia_put_con_el_nombre_y_el_programa()
    {
        var dietaId = Guid.NewGuid();
        var programa = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).ActualizarDietaAsync(dietaId, new DatosDeDietaFormulario { Nombre = "Dieta blanda", ProgramaAtencionId = programa });

        Assert.Equal(HttpMethod.Put, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("Dieta blanda", json.RootElement.GetProperty("nombre").GetString());
        Assert.Equal(programa, json.RootElement.GetProperty("programaAtencionId").GetGuid());
    }


    [Fact]
    public async Task EliminarDietaAsync_envia_delete_a_la_ruta_de_la_dieta()
    {
        var dietaId = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).EliminarDietaAsync(dietaId);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}", handler.Recibida.RequestUri!.AbsolutePath);
    }


    [Fact]
    public async Task AgregarRestriccionDietaAsync_envia_post_a_la_ruta_de_la_dieta()
    {
        var dietaId = Guid.NewGuid();
        var restriccionId = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).AgregarRestriccionDietaAsync(dietaId, restriccionId);

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{dietaId}/restricciones", handler.Recibida.RequestUri!.AbsolutePath);
    }


    [Fact]
    public async Task Quitar_relaciones_de_dieta_envia_delete_a_las_rutas_correctas()
    {
        var rutas = new List<string>();
        var handler = new HandlerFalso(req =>
        {
            rutas.Add(req.RequestUri!.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var dietaId = Guid.NewGuid();
        var grupoId = Guid.NewGuid();
        var restriccionId = Guid.NewGuid();
        var api = Crear(handler);

        await api.QuitarGrupoDietaAsync(dietaId, grupoId);
        await api.QuitarRestriccionDietaAsync(dietaId, restriccionId);

        Assert.Equal(
            [$"/api/dietas/{dietaId}/grupos/{grupoId}", $"/api/dietas/{dietaId}/restricciones/{restriccionId}"],
            rutas);
    }


    [Fact]
    public async Task ListarTodasLasDietasAsync_junta_todas_las_paginas()
    {
        var idsPagina1 = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToList();
        var idsPagina2 = Enumerable.Range(0, 10).Select(_ => Guid.NewGuid()).ToList();
        var peticiones = 0;
        var handler = new HandlerFalso(req =>
        {
            peticiones++;
            var esPrimera = req.RequestUri!.Query.Contains("page=1");
            var data = string.Join(',', (esPrimera ? idsPagina1 : idsPagina2).Select(DietaJson));
            return Json(req, $$"""{"data":[{{data}}],"total":110,"page":{{(esPrimera ? 1 : 2)}},"size":100}""");
        });

        var dietas = await Crear(handler).ListarTodasLasDietasAsync();

        Assert.Equal(2, peticiones);
        Assert.Equal(idsPagina1.Concat(idsPagina2), dietas.Select(d => d.Id));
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

    private static string DietaJson(Guid id)
        => $$"""{"id":"{{id}}","nombre":"Dieta basal","programaAtencionId":"{{Guid.Empty}}","cantidadDeGrupos":0,"cantidadDeRestricciones":0}""";
}
