using System.Net;
using System.Text;
using Menus.Client.Prensa;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas del contrato HTTP de los comunicados (#513).</summary>
public sealed class ComunicadosApiTests
{
    private readonly List<(HttpMethod Metodo, string Ruta, string? Cuerpo)> _peticiones = [];

    private ComunicadosApi Crear(HttpStatusCode estado = HttpStatusCode.OK, string cuerpo = "[]")
    {
        var handler = new HandlerFalso(async peticion =>
        {
            var enviado = peticion.Content is null ? null : await peticion.Content.ReadAsStringAsync();
            _peticiones.Add((peticion.Method, peticion.RequestUri!.AbsolutePath, enviado));
            return new HttpResponseMessage(estado) { Content = new StringContent(cuerpo, Encoding.UTF8, "application/json") };
        });
        return new ComunicadosApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });
    }

    [Fact]
    public async Task Las_listas_se_piden_a_su_ruta_y_se_leen()
    {
        var id = Guid.NewGuid();
        var api = Crear(cuerpo: $$"""[{"id":"{{id}}","titulo":"T","texto":"X","destinatario":"Todos","fechaPublicacion":"2026-12-05T10:00:00Z","fechaRetiro":null,"publicadoPor":null}]""");

        var vigentes = await api.VigentesAsync();
        var todos = await api.TodosAsync();

        Assert.Equal(id, Assert.Single(vigentes).Id);
        Assert.Equal("T", Assert.Single(todos).Titulo);
        Assert.Equal(["/api/comunicados", "/api/comunicados/todos"], _peticiones.Select(p => p.Ruta));
        Assert.All(_peticiones, p => Assert.Equal(HttpMethod.Get, p.Metodo));
    }

    [Fact]
    public async Task Una_lista_null_se_trata_como_vacia()
        => Assert.Empty(await Crear(cuerpo: "null").VigentesAsync());

    [Fact]
    public async Task Publicar_editar_y_retirar_usan_su_verbo_y_su_ruta()
    {
        var id = Guid.NewGuid();
        var api = Crear(HttpStatusCode.NoContent, "");
        var formulario = new ComunicadoFormulario { Titulo = "T", Texto = "X", Destinatario = "Personal" };

        await api.PublicarAsync(formulario);
        await api.EditarAsync(id, formulario);
        await api.RetirarAsync(id);

        Assert.Equal(
            [(HttpMethod.Post, "/api/comunicados"), (HttpMethod.Put, $"/api/comunicados/{id}"), (HttpMethod.Delete, $"/api/comunicados/{id}")],
            _peticiones.Select(p => (p.Metodo, p.Ruta)));
        Assert.Equal("""{"titulo":"T","texto":"X","destinatario":"Personal"}""", _peticiones[0].Cuerpo);
        Assert.Null(_peticiones[2].Cuerpo);
    }

    [Fact]
    public async Task Un_error_de_la_api_lanza_ApiException_al_leer_y_al_escribir()
    {
        var api = Crear(HttpStatusCode.Conflict, """{"detail":"El comunicado ya está retirado."}""");

        var alLeer = await Assert.ThrowsAsync<ApiException>(() => api.VigentesAsync());
        var alEscribir = await Assert.ThrowsAsync<ApiException>(() => api.RetirarAsync(Guid.NewGuid()));

        Assert.Equal("El comunicado ya está retirado.", alLeer.Message);
        Assert.Equal(HttpStatusCode.Conflict, alEscribir.StatusCode);
    }

    private sealed class HandlerFalso(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request);
    }
}
