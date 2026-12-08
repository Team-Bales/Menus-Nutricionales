using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Menus.Client.Catalogo;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="NomencladoresApi"/> (nomencladores) contra un <see cref="HttpMessageHandler"/> falso (issue #529, antes en CatalogoApiTests).</summary>
public sealed class NomencladoresApiTests
{
    private static NomencladoresApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task ListarGruposAsync_pide_la_ruta_de_nomencladores_y_deserializa_la_lista()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, """[{"id":"$ID","nombre":"Cereales"}]""".Replace("$ID", id.ToString())));

        var grupos = await Crear(handler).ListarGruposAsync();

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal("/api/nomencladores/grupos-nutricionales", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Equal([new Nomenclador(id, "Cereales")], grupos);
    }


    [Fact]
    public async Task ListarTiposPreparacionAsync_pide_la_ruta_de_nomencladores()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Crear(handler).ListarTiposPreparacionAsync();

        Assert.Equal("/api/nomencladores/tipos-preparacion", handler.Recibida!.RequestUri!.AbsolutePath);
    }


    [Fact]
    public async Task ListarNivelesCaloricosAsync_pide_la_ruta_de_nomencladores()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Crear(handler).ListarNivelesCaloricosAsync();

        Assert.Equal("/api/nomencladores/niveles-caloricos", handler.Recibida!.RequestUri!.AbsolutePath);
    }


    [Fact]
    public async Task ListarRestriccionesAsync_pide_la_ruta_de_nomencladores()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Crear(handler).ListarRestriccionesAsync();

        Assert.Equal("/api/nomencladores/restricciones-alimentarias", handler.Recibida!.RequestUri!.AbsolutePath);
    }


    [Fact]
    public async Task ListarProgramas_y_especialidades_piden_sus_rutas_de_nomencladores()
    {
        var rutas = new List<string>();
        var handler = new HandlerFalso(req =>
        {
            rutas.Add(req.RequestUri!.AbsolutePath);
            return Json(req, "[]");
        });
        var api = Crear(handler);

        await api.ListarProgramasAsync();
        await api.ListarEspecialidadesAsync();

        Assert.Equal(
            ["/api/nomencladores/programas-atencion", "/api/nomencladores/especialidades"],
            rutas);
    }


    [Fact]
    public async Task CrearNomencladorAsync_envia_post_a_la_ruta_del_tipo_elegido()
    {
        var creado = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{creado}}"}"""));

        var id = await Crear(handler).CrearNomencladorAsync(
            TipoDeNomenclador.ProgramasAtencion,
            new NomencladorFormulario { Nombre = "Atención primaria" });

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal("/api/nomencladores/programas-atencion", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Equal(creado, id);
    }

    [Theory]
    [InlineData(TipoDeNomenclador.GruposNutricionales, "/api/nomencladores/grupos-nutricionales")]
    [InlineData(TipoDeNomenclador.RestriccionesAlimentarias, "/api/nomencladores/restricciones-alimentarias")]
    [InlineData(TipoDeNomenclador.Especialidades, "/api/nomencladores/especialidades")]
    public async Task CrearNomencladorAsync_resuelve_todas_las_rutas_administrables(
        TipoDeNomenclador tipo,
        string rutaEsperada)
    {
        var handler = new HandlerFalso(req => Json(req, $$"""{"id":"{{Guid.NewGuid()}}"}"""));

        await Crear(handler).CrearNomencladorAsync(tipo, new NomencladorFormulario { Nombre = "Nombre" });

        Assert.Equal(rutaEsperada, handler.Recibida!.RequestUri!.AbsolutePath);
    }


    [Fact]
    public async Task CrearNomencladorAsync_rechaza_un_tipo_no_administrable()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Crear(handler).CrearNomencladorAsync(
            (TipoDeNomenclador)999,
            new NomencladorFormulario { Nombre = "Nombre" }));
    }


    [Fact]
    public async Task EliminarNomencladorAsync_envia_delete_a_la_ruta_del_elemento()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear(handler).EliminarNomencladorAsync(TipoDeNomenclador.Especialidades, id);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/nomencladores/especialidades/{id}", handler.Recibida.RequestUri!.AbsolutePath);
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
