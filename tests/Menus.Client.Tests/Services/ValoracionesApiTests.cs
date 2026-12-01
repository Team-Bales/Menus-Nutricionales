using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="ValoracionesApi"/> contra un <see cref="HttpMessageHandler"/> falso (#391).</summary>
public sealed class ValoracionesApiTests
{
    private static readonly Guid Menu = Guid.NewGuid();
    private static readonly Guid Paciente = Guid.NewGuid();
    private static readonly Guid Dieta = Guid.NewGuid();
    private static readonly Guid Resultado = Guid.NewGuid();

    private static ValoracionesApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    private static readonly Guid Nutricionista = Guid.NewGuid();

    private static string ValoracionJson(Guid id) =>
        $$"""{"id":"{{id}}","menuId":"{{Menu}}","pacienteId":"{{Paciente}}","nutricionistaId":"{{Nutricionista}}","resultado":{"id":"{{Resultado}}","nombre":"Buena","valor":4},"fechaValoracion":"2026-11-20T15:30:00Z","nombreNutricionista":"Lucía Pérez","nombrePaciente":"Ana Gómez"}""";

    [Fact]
    public async Task ListarResultadosAsync_pide_el_nomenclador_y_deserializa_nombre_y_valor()
    {
        var handler = new HandlerFalso(req => Json($$"""[{"id":"{{Resultado}}","nombre":"Buena","valor":4}]"""));

        var resultados = await Crear(handler).ListarResultadosAsync();

        Assert.Equal(HttpMethod.Get, handler.Recibida!.Method);
        Assert.Equal("/api/nomencladores/resultados-nutricionales", handler.Recibida.RequestUri!.AbsolutePath);
        var resultado = Assert.Single(resultados);
        Assert.Equal(new(Resultado, "Buena", 4), resultado);
    }

    [Fact]
    public async Task RegistrarAsync_envia_menu_paciente_y_resultado_y_devuelve_el_id()
    {
        var creada = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json($$"""{"id":"{{creada}}"}""", HttpStatusCode.Created);
        });

        var id = await Crear(handler).RegistrarAsync(Menu, Paciente, Resultado);

        Assert.Equal(creada, id);
        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal("/api/valoraciones", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal(Menu, json.RootElement.GetProperty("menuId").GetGuid());
        Assert.Equal(Paciente, json.RootElement.GetProperty("pacienteId").GetGuid());
        Assert.Equal(Resultado, json.RootElement.GetProperty("resultadoNutricionalId").GetGuid());
    }

    [Fact]
    public async Task ListarDePacienteAsync_pide_las_valoraciones_del_paciente_con_los_nombres()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json($"[{ValoracionJson(id)}]"));

        var valoraciones = await Crear(handler).ListarDePacienteAsync(Paciente);

        Assert.Equal($"/api/pacientes/{Paciente}/valoraciones", handler.Recibida!.RequestUri!.AbsolutePath);
        var valoracion = Assert.Single(valoraciones);
        Assert.Equal(id, valoracion.Id);
        Assert.Equal(Menu, valoracion.MenuId);
        Assert.Equal(Paciente, valoracion.PacienteId);
        Assert.Equal(Nutricionista, valoracion.NutricionistaId);
        Assert.Equal("Buena", valoracion.Resultado.Nombre);
        Assert.Equal(4, valoracion.Resultado.Valor);
        Assert.Equal(new DateTime(2026, 11, 20, 15, 30, 0, DateTimeKind.Utc), valoracion.FechaValoracion.ToUniversalTime());
        Assert.Equal("Lucía Pérez", valoracion.NombreNutricionista);
        Assert.Equal("Ana Gómez", valoracion.NombrePaciente);
    }

    [Fact]
    public async Task ObtenerAsync_pide_el_detalle_de_la_valoracion()
    {
        var id = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(ValoracionJson(id)));

        var valoracion = await Crear(handler).ObtenerAsync(id);

        Assert.Equal($"/api/valoraciones/{id}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal("Ana Gómez", valoracion.NombrePaciente);
        Assert.Equal("Buena", valoracion.Resultado.Nombre);
    }

    [Fact]
    public async Task ListarDeDietaAsync_pide_las_valoraciones_de_la_dieta()
    {
        var handler = new HandlerFalso(req => Json($"[{ValoracionJson(Guid.NewGuid())}]"));

        var valoraciones = await Crear(handler).ListarDeDietaAsync(Dieta);

        Assert.Equal($"/api/dietas/{Dieta}/valoraciones", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Single(valoraciones);
    }

    [Fact]
    public async Task Un_409_al_registrar_llega_como_ApiException_con_su_detalle()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent(
                """{"title":"Conflicto","status":409,"detail":"Ya hay una valoración de ese menú para el paciente."}""",
                Encoding.UTF8,
                "application/problem+json"),
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).RegistrarAsync(Menu, Paciente, Resultado));

        Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
        Assert.Equal("Ya hay una valoración de ese menú para el paciente.", error.Message);
    }

    [Fact]
    public async Task Una_respuesta_exitosa_vacia_lanza_ApiException()
    {
        var vacia = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json"),
        });

        await Assert.ThrowsAsync<ApiException>(() => Crear(vacia).ListarResultadosAsync());
        await Assert.ThrowsAsync<ApiException>(() => Crear(vacia).RegistrarAsync(Menu, Paciente, Resultado));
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
