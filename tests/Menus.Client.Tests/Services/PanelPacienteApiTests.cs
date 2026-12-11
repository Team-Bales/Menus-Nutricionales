using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Menus.Client.PanelPaciente;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas del contrato HTTP del panel de paciente (#88).</summary>
public sealed class PanelPacienteApiTests
{
    [Fact]
    public async Task Las_tres_consultas_usan_las_rutas_del_paciente_autenticado()
    {
        var paciente = Guid.NewGuid();
        var rutas = new List<string>();
        var handler = new HandlerFalso(req =>
        {
            rutas.Add(req.RequestUri!.AbsolutePath);
            return Json(req, "[]");
        });
        var api = new PanelPacienteApi(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

        await api.ListarMenusAsync(paciente);
        await api.ListarConsumosAsync(paciente);
        await api.ListarValoracionesAsync(paciente);

        Assert.Equal(
            [$"/api/pacientes/{paciente}/menus", $"/api/pacientes/{paciente}/consumos", $"/api/pacientes/{paciente}/valoraciones"],
            rutas);
    }

    private static PanelPacienteApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task ListarValoracionesAsync_lee_si_cada_una_tiene_una_revalorizacion_pendiente()
    {
        // Así responde GET api/pacientes/{id}/valoraciones desde el #497
        var conPendiente = Guid.NewGuid();
        var sinPendiente = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""
            [
              { "id": "{{conPendiente}}", "menuId": "{{Guid.NewGuid()}}", "pacienteId": "{{Guid.NewGuid()}}",
                "nutricionistaId": "{{Guid.NewGuid()}}", "resultado": { "id": "{{Guid.NewGuid()}}", "nombre": "Buena", "valor": 4 },
                "fechaValoracion": "2026-12-01T10:00:00Z", "nombreNutricionista": "Ana", "nombrePaciente": "Gabriela",
                "revalorizacionPendiente": true },
              { "id": "{{sinPendiente}}", "menuId": "{{Guid.NewGuid()}}", "pacienteId": "{{Guid.NewGuid()}}",
                "nutricionistaId": "{{Guid.NewGuid()}}", "resultado": { "id": "{{Guid.NewGuid()}}", "nombre": "Normal", "valor": 3 },
                "fechaValoracion": "2026-11-30T10:00:00Z", "nombreNutricionista": "Ana", "nombrePaciente": "Gabriela",
                "revalorizacionPendiente": false }
            ]
            """));

        var valoraciones = await Crear(handler).ListarValoracionesAsync(Guid.NewGuid());

        Assert.Equal([(conPendiente, true), (sinPendiente, false)], valoraciones.Select(v => (v.Id, v.RevalorizacionPendiente)));
    }

    [Fact]
    public async Task Una_respuesta_null_se_trata_como_lista_vacia()
    {
        var handler = new HandlerFalso(req => Json(req, "null"));

        var menus = await Crear(handler).ListarMenusAsync(Guid.NewGuid());

        Assert.Empty(menus);
    }

    [Fact]
    public async Task RegistrarConsumoAsync_envia_la_fecha_y_la_aceptacion_al_servicio_del_paciente()
    {
        var paciente = Guid.NewGuid();
        var menu = Guid.NewGuid();
        var item = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).RegistrarConsumoAsync(menu, paciente, new ConsumoDelPacienteFormulario
        {
            Fecha = new DateOnly(2026, 11, 29),
            Items = [new() { ItemId = item, Nombre = "Pollo", Aceptacion = false }],
        });

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/menus/{menu}/asignaciones/{paciente}/servicios", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("2026-11-29", json.RootElement.GetProperty("fecha").GetString());
        var consumo = Assert.Single(json.RootElement.GetProperty("consumos").EnumerateArray());
        Assert.Equal(item, consumo.GetProperty("itemId").GetGuid());
        Assert.False(consumo.GetProperty("aceptacion").GetBoolean());
        Assert.False(consumo.TryGetProperty("nombre", out _));
    }

    [Fact]
    public async Task SolicitarRevalorizacionAsync_envia_la_valoracion_y_el_nutricionista()
    {
        var valoracion = Guid.NewGuid();
        var nutricionista = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create(new { id = Guid.NewGuid() }) };
        });

        await Crear(handler).SolicitarRevalorizacionAsync(valoracion, nutricionista);

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal("/api/revalorizaciones", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal(valoracion, json.RootElement.GetProperty("valoracionRevisadaId").GetGuid());
        Assert.Equal(nutricionista, json.RootElement.GetProperty("nutricionistaId").GetGuid());
    }

    [Fact]
    public async Task ListarNutricionistasElegiblesAsync_pide_get_nutricionistas_y_deserializa_id_y_nombre()
    {
        var nutricionista1 = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var nutricionista2 = Guid.Parse("00000000-0000-0000-0000-000000000002");
        string? ruta = null;
        var handler = new HandlerFalso(req =>
        {
            ruta = req.RequestUri!.AbsolutePath;
            return Json(req, """
                [
                    { "id": "00000000-0000-0000-0000-000000000001", "nombre": "Ana Ruiz" },
                    { "id": "00000000-0000-0000-0000-000000000002", "nombre": "Luis Díaz" }
                ]
                """);
        });

        var elegibles = await Crear(handler).ListarNutricionistasElegiblesAsync();

        Assert.Equal("/api/revalorizaciones/nutricionistas", ruta);
        var lista = Assert.IsType<List<NutricionistaElegible>>(elegibles);
        Assert.Equal(2, lista.Count);
        Assert.Equal(nutricionista1, lista[0].Id);
        Assert.Equal("Ana Ruiz", lista[0].Nombre);
        Assert.Equal(nutricionista2, lista[1].Id);
        Assert.Equal("Luis Díaz", lista[1].Nombre);
    }

    [Fact]
    public async Task Un_409_al_registrar_llega_como_ApiException_con_su_detalle()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"status":409,"detail":"Ya se le sirvió ese día."}"""),
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).RegistrarConsumoAsync(Guid.NewGuid(), Guid.NewGuid(), new ConsumoDelPacienteFormulario()));

        Assert.Equal("Ya se le sirvió ese día.", error.Message);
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
