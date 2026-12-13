using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Utilidades HTTP compartidas por las pruebas de los clientes del catálogo.</summary>
internal static class ClienteDeCatalogoDePrueba
{
    public static T Crear<T>(HandlerFalso handler) where T : ClienteDeCatalogo
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        return (T)Activator.CreateInstance(typeof(T), http)!;
    }

    public static HttpResponseMessage Json(HttpRequestMessage _, string json)
        => new(HttpStatusCode.OK) { Content = JsonContent.Create(JsonDocument.Parse(json).RootElement) };
}

internal sealed class HandlerFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    public HttpRequestMessage? Recibida { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Recibida = request;
        return Task.FromResult(responder(request));
    }
}
