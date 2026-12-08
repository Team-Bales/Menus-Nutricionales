using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Menus.Client.Catalogo;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="RestriccionesApi"/> (restricciones alimentarias) contra un <see cref="HttpMessageHandler"/> falso (issue #529, antes en CatalogoApiTests).</summary>
public sealed class RestriccionesApiTests
{
    private static RestriccionesApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task ObtenerRestriccionAsync_trae_la_restriccion_con_sus_grupos_excluidos()
    {
        var id = Guid.NewGuid();
        var grupo = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req,
            $$"""{"id":"{{id}}","nombre":"Sin gluten","gruposExcluidos":[{"id":"{{grupo}}","nombre":"Cereales"}]}"""));

        var restriccion = await Crear(handler).ObtenerRestriccionAsync(id);

        Assert.Equal($"/api/nomencladores/restricciones-alimentarias/{id}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal("Sin gluten", restriccion.Nombre);
        Assert.Equal([new Nomenclador(grupo, "Cereales")], restriccion.GruposExcluidos);
    }


    [Fact]
    public async Task ExcluirGrupoAsync_envia_el_grupo_a_la_restriccion()
    {
        var restriccion = Guid.NewGuid();
        var grupo = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).ExcluirGrupoAsync(restriccion, grupo);

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/nomencladores/restricciones-alimentarias/{restriccion}/grupos-excluidos", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal(grupo, json.RootElement.GetProperty("grupoNutricionalId").GetGuid());
    }


    [Fact]
    public async Task QuitarExclusionAsync_envia_delete_con_el_grupo_en_la_ruta()
    {
        var restriccion = Guid.NewGuid();
        var grupo = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).QuitarExclusionAsync(restriccion, grupo);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal(
            $"/api/nomencladores/restricciones-alimentarias/{restriccion}/grupos-excluidos/{grupo}",
            handler.Recibida.RequestUri!.AbsolutePath);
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
