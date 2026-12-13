using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas del contrato HTTP del resumen del inicio (#511).</summary>
public sealed class InicioApiTests
{
    private static InicioApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task El_resumen_se_pide_a_la_ruta_del_inicio_y_se_lee_en_camel_case()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(JsonDocument.Parse(
                """{"metricas":[{"clave":"salas","etiqueta":"Salas","valor":3,"texto":null},{"clave":"ultima-valoracion","etiqueta":"Última valoración","valor":4,"texto":"Buena"}]}""").RootElement),
        });

        var resumen = await Crear(handler).ResumenAsync();

        Assert.Equal("/api/inicio/resumen", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal(HttpMethod.Get, handler.Recibida.Method);
        Assert.Equal(2, resumen.Metricas.Count);
        Assert.Equal(new("salas", "Salas", 3m, null), resumen.Metricas[0]);
        Assert.Equal("Buena", resumen.Metricas[1].Texto);
    }

    [Fact]
    public async Task Una_respuesta_null_se_trata_como_un_resumen_sin_metricas()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(JsonDocument.Parse("null").RootElement),
        });

        var resumen = await Crear(handler).ResumenAsync();

        Assert.Empty(resumen.Metricas);
    }

    [Fact]
    public async Task Un_error_de_la_api_lanza_ApiException_con_su_mensaje()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("""{"detail":"Tu rol no tiene resumen de inicio."}""", System.Text.Encoding.UTF8, "application/problem+json"),
        });

        var ex = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ResumenAsync());

        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
        Assert.Equal("Tu rol no tiene resumen de inicio.", ex.Message);
    }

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
