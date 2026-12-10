using System.Net;
using System.Text;
using Menus.Client.Catalogo;
using Menus.Client.Services;
using static Menus.Client.Tests.Services.ClienteDeCatalogoDePrueba;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="NomencladoresApi"/> (nomencladores) contra un <see cref="HttpMessageHandler"/> falso (issue #529, antes en CatalogoApiTests).</summary>
public sealed class NomencladoresApiTests
{

    [Fact]
    public async Task ListarGruposAsync_pide_la_ruta_de_nomencladores_y_deserializa_la_lista()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, """[{"id":"$ID","nombre":"Cereales"}]""".Replace("$ID", id.ToString())));

        var grupos = await Crear<NomencladoresApi>(handler).ListarGruposAsync();

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal("/api/nomencladores/grupos-nutricionales", handler.Recibida.RequestUri!.AbsolutePath);
        Assert.Equal([new Nomenclador(id, "Cereales")], grupos);
    }

    [Fact]
    public async Task ListarTiposPreparacionAsync_pide_la_ruta_de_nomencladores()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Crear<NomencladoresApi>(handler).ListarTiposPreparacionAsync();

        Assert.Equal("/api/nomencladores/tipos-preparacion", handler.Recibida!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ListarNivelesCaloricosAsync_pide_la_ruta_de_nomencladores()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Crear<NomencladoresApi>(handler).ListarNivelesCaloricosAsync();

        Assert.Equal("/api/nomencladores/niveles-caloricos", handler.Recibida!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ListarRestriccionesAsync_pide_la_ruta_de_nomencladores()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Crear<NomencladoresApi>(handler).ListarRestriccionesAsync();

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
        var api = Crear<NomencladoresApi>(handler);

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

        var id = await Crear<NomencladoresApi>(handler).CrearNomencladorAsync(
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

        await Crear<NomencladoresApi>(handler).CrearNomencladorAsync(tipo, new NomencladorFormulario { Nombre = "Nombre" });

        Assert.Equal(rutaEsperada, handler.Recibida!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task CrearNomencladorAsync_rechaza_un_tipo_no_administrable()
    {
        var handler = new HandlerFalso(req => Json(req, "[]"));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Crear<NomencladoresApi>(handler).CrearNomencladorAsync(
            (TipoDeNomenclador)999,
            new NomencladorFormulario { Nombre = "Nombre" }));
    }

    [Fact]
    public async Task EliminarNomencladorAsync_envia_delete_a_la_ruta_del_elemento()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        await Crear<NomencladoresApi>(handler).EliminarNomencladorAsync(TipoDeNomenclador.Especialidades, id);

        Assert.Equal(HttpMethod.Delete, handler.Recibida!.Method);
        Assert.Equal($"/api/nomencladores/especialidades/{id}", handler.Recibida.RequestUri!.AbsolutePath);
    }

}
