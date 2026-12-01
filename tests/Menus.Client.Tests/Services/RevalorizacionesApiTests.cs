using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="RevalorizacionesApi"/> contra un <see cref="HttpMessageHandler"/> falso (#392).</summary>
public sealed class RevalorizacionesApiTests
{
    private static readonly Guid Nutricionista = Guid.NewGuid();
    private static readonly Guid Revalorizacion = Guid.NewGuid();
    private static readonly Guid Revisada = Guid.NewGuid();
    private static readonly Guid Resultado = Guid.NewGuid();

    private static RevalorizacionesApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task ListarPendientesAsync_pide_las_del_nutricionista()
    {
        var handler = new HandlerFalso(_ => Json(
            $$"""[{"id":"{{Revalorizacion}}","fechaSolicitud":"2026-11-28T14:00:00Z","nutricionistaId":"{{Nutricionista}}","valoracionRevisadaId":"{{Revisada}}","valoracionGeneradaId":null}]"""));

        var pendientes = await Crear(handler).ListarPendientesAsync(Nutricionista);

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal($"/api/nutricionistas/{Nutricionista}/revalorizaciones/pendientes", handler.Recibida.RequestUri!.AbsolutePath);
        var pendiente = Assert.Single(pendientes);
        Assert.Equal(Revalorizacion, pendiente.Id);
        Assert.Equal(Revisada, pendiente.ValoracionRevisadaId);
        Assert.Equal(Nutricionista, pendiente.NutricionistaId);
        Assert.Null(pendiente.ValoracionGeneradaId);
        Assert.Equal(new DateTime(2026, 11, 28, 14, 0, 0, DateTimeKind.Utc), pendiente.FechaSolicitud.ToUniversalTime());
    }

    [Fact]
    public async Task RegistrarResultadoAsync_envia_el_resultado_y_devuelve_la_valoracion_creada()
    {
        var creada = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json($$"""{"id":"{{creada}}"}""", HttpStatusCode.Created);
        });

        var id = await Crear(handler).RegistrarResultadoAsync(Revalorizacion, Resultado);

        Assert.Equal(creada, id);
        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/revalorizaciones/{Revalorizacion}/resultado", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal(Resultado, json.RootElement.GetProperty("resultadoNutricionalId").GetGuid());
    }

    [Fact]
    public async Task Un_409_al_registrar_llega_como_ApiException_con_su_detalle()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent(
                """{"status":409,"detail":"La revalorización ya tiene resultado."}""", Encoding.UTF8, "application/problem+json"),
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).RegistrarResultadoAsync(Revalorizacion, Resultado));

        Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
        Assert.Equal("La revalorización ya tiene resultado.", error.Message);
    }

    [Fact]
    public async Task Una_respuesta_exitosa_vacia_lanza_ApiException()
    {
        var vacia = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json"),
        });

        await Assert.ThrowsAsync<ApiException>(() => Crear(vacia).ListarPendientesAsync(Nutricionista));
        await Assert.ThrowsAsync<ApiException>(() => Crear(vacia).RegistrarResultadoAsync(Revalorizacion, Resultado));
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode estado = HttpStatusCode.OK)
        => new(estado) { Content = JsonContent.Create(JsonDocument.Parse(json).RootElement) };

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
