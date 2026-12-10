using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas del contrato HTTP de la cola de pendientes (#512).</summary>
public sealed class PendientesApiTests
{
    private static PendientesApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task La_cola_se_pide_a_la_ruta_de_pendientes_y_se_lee_en_camel_case()
    {
        var id = Guid.NewGuid();
        var paciente = Guid.NewGuid();
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(JsonDocument.Parse(
                $$"""{"total":3,"elementos":[{"tipo":"revalorizacion","id":"{{id}}","referenciaId":"{{paciente}}","titulo":"Revalorización solicitada por Ana","detalle":null,"fecha":"2026-12-05T10:00:00Z"}]}""").RootElement),
        });

        var cola = await Crear(handler).PendientesAsync();

        Assert.Equal("/api/inicio/pendientes", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal(HttpMethod.Get, handler.Recibida.Method);
        Assert.Equal(3, cola.Total);
        var pendiente = Assert.Single(cola.Elementos);
        Assert.Equal("revalorizacion", pendiente.Tipo);
        Assert.Equal(id, pendiente.Id);
        Assert.Equal(paciente, pendiente.ReferenciaId);
        Assert.Equal("Revalorización solicitada por Ana", pendiente.Titulo);
        Assert.Equal(DateTimeKind.Utc, pendiente.Fecha.Kind);
    }

    [Fact]
    public async Task Una_respuesta_null_se_trata_como_una_cola_vacia()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(JsonDocument.Parse("null").RootElement),
        });

        var cola = await Crear(handler).PendientesAsync();

        Assert.Equal(0, cola.Total);
        Assert.Empty(cola.Elementos);
    }

    [Fact]
    public async Task Un_error_de_la_api_lanza_ApiException_con_su_mensaje()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("""{"detail":"Tu rol no tiene cola de pendientes."}""", System.Text.Encoding.UTF8, "application/problem+json"),
        });

        var ex = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).PendientesAsync());

        Assert.Equal(HttpStatusCode.Forbidden, ex.StatusCode);
        Assert.Equal("Tu rol no tiene cola de pendientes.", ex.Message);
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
