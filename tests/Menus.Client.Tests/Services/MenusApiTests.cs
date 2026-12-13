using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Menus.Client.GestionDeMenus;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="MenusApi"/> contra un <see cref="HttpMessageHandler"/> falso (#81).</summary>
public sealed class MenusApiTests
{
    private static readonly Guid Dieta = Guid.NewGuid();
    private static readonly Guid TipoUno = Guid.NewGuid();
    private static readonly Guid TipoDos = Guid.NewGuid();
    private static readonly Guid Grupo = Guid.NewGuid();
    private static readonly Guid Menu = Guid.NewGuid();

    private static MenusApi Crear(HandlerFalso handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    [Fact]
    public async Task GenerarAutomaticamenteAsync_envia_la_estrategia_elegida()
    {
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"id":"{{Guid.NewGuid()}}"}""");
        });
        var solicitud = new SolicitudDeGeneracion(Dieta, 12, [new(TipoUno, 1m)], [Grupo], EstrategiasDeGeneracion.EquilibradaPorNivelCalorico);

        await Crear(handler).GenerarAutomaticamenteAsync(solicitud);

        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("EquilibradaPorNivelCalorico", json.RootElement.GetProperty("estrategia").GetString());
    }

    [Fact]
    public async Task GenerarAutomaticamenteAsync_sin_estrategia_envia_la_aleatoria()
    {
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"id":"{{Guid.NewGuid()}}"}""");
        });
        var solicitud = new SolicitudDeGeneracion(Dieta, 12, [new(TipoUno, 1m)], [Grupo]);

        await Crear(handler).GenerarAutomaticamenteAsync(solicitud);

        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("Aleatoria", json.RootElement.GetProperty("estrategia").GetString());
    }

    [Fact]
    public async Task GenerarAutomaticamenteAsync_envia_los_parametros_a_la_ruta_de_la_dieta()
    {
        var creado = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"id":"{{creado}}"}""");
        });
        var solicitud = new SolicitudDeGeneracion(
            Dieta,
            12,
            [new(TipoUno, 0.25m), new(TipoDos, 0.75m)],
            [Grupo]);

        var id = await Crear(handler).GenerarAutomaticamenteAsync(solicitud);

        Assert.Equal(creado, id);
        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{Dieta}/menus/generacion-automatica", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal(12, json.RootElement.GetProperty("cantidadTotalAlimentos").GetInt32());
        var distribucion = json.RootElement.GetProperty("distribucion");
        Assert.Equal(2, distribucion.GetArrayLength());
        Assert.Equal(0.25m, distribucion[0].GetProperty("proporcion").GetDecimal());
        Assert.Equal(Grupo.ToString(), json.RootElement.GetProperty("gruposNutricionalesIds")[0].GetString());
    }

    [Fact]
    public async Task ListarPorDietaAsync_arma_la_ruta_y_deserializa_el_sobre_paginado()
    {
        var revisor = Guid.NewGuid();
        var reemplaza = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req,
            $$"""{"data":[{"id":"{{Menu}}","dietaId":"{{Dieta}}","fechaCreacion":"2026-01-15T10:30:00Z","creador":{"id":"{{Guid.NewGuid()}}","nombre":"Ana Pérez"},"esAutomatico":true,"cantidadTotalAlimentos":12,"estado":"Final","dictamen":{"revisor":{"id":"{{revisor}}","nombre":"Jefa"},"fecha":"2026-01-16T10:30:00Z","aprobado":true,"observaciones":null},"reemplazaA":"{{reemplaza}}"}],"total":1,"page":2,"size":5}"""));

        var pagina = await Crear(handler).ListarPorDietaAsync(Dieta, 2, 5);

        Assert.Equal("/api/menus", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Contains($"dietaId={Dieta}", handler.Recibida.RequestUri.Query);
        Assert.Contains("page=2", handler.Recibida.RequestUri.Query);
        Assert.Contains("size=5", handler.Recibida.RequestUri.Query);
        var menu = Assert.Single(pagina.Data);
        Assert.Equal(Menu, menu.Id);
        Assert.Equal(Dieta, menu.DietaId);
        Assert.Equal(new DateTime(2026, 1, 15, 10, 30, 0, DateTimeKind.Utc), menu.FechaCreacion);
        Assert.Equal("Ana Pérez", menu.Creador.Nombre);
        Assert.True(menu.EsAutomatico);
        Assert.Equal(12, menu.CantidadTotalAlimentos);
        Assert.Equal("Final", menu.Estado);
        Assert.Equal("Jefa", menu.Dictamen!.Revisor.Nombre);
        Assert.Equal(revisor, menu.Dictamen.Revisor.Id);
        Assert.True(menu.Dictamen.Aprobado);
        Assert.Null(menu.Dictamen.Observaciones);
        Assert.Equal(reemplaza, menu.ReemplazaA);
        Assert.Equal(1, pagina.Total);
    }

    [Fact]
    public async Task ObtenerAsync_pide_la_ruta_del_menu_y_deserializa_los_parametros()
    {
        var handler = new HandlerFalso(req => Json(req,
            $$"""{"id":"{{Menu}}","dietaId":"{{Dieta}}","fechaCreacion":"2026-01-15T10:30:00Z","creador":{"id":"{{Guid.NewGuid()}}","nombre":"Ana Pérez"},"esAutomatico":true,"cantidadTotalAlimentos":12,"estado":"Pendiente","dictamen":null,"reemplazaA":null,"distribucion":[{"tipoPreparacionId":"{{TipoUno}}","nombre":"Plato fuerte","proporcion":1.0}],"gruposNutricionales":[{"id":"{{Grupo}}","nombre":"Cereales"}],"items":[{"id":"{{Guid.NewGuid()}}","nombre":"Avena"}]}"""));

        var detalle = await Crear(handler).ObtenerAsync(Menu);

        Assert.Equal($"/api/menus/{Menu}", handler.Recibida!.RequestUri!.AbsolutePath);
        Assert.Equal(Menu, detalle.Id);
        Assert.Equal(Dieta, detalle.DietaId);
        Assert.Equal(new DateTime(2026, 1, 15, 10, 30, 0, DateTimeKind.Utc), detalle.FechaCreacion);
        Assert.Equal("Ana Pérez", detalle.Creador.Nombre);
        Assert.True(detalle.EsAutomatico);
        Assert.Equal(12, detalle.CantidadTotalAlimentos);
        Assert.Equal("Pendiente", detalle.Estado);
        Assert.Null(detalle.Dictamen);
        Assert.Null(detalle.ReemplazaA);
        Assert.Equal("Plato fuerte", Assert.Single(detalle.Distribucion).Nombre);
        Assert.Equal(TipoUno, detalle.Distribucion[0].TipoPreparacionId);
        Assert.Equal(1m, detalle.Distribucion[0].Proporcion);
        Assert.Equal("Cereales", Assert.Single(detalle.GruposNutricionales).Nombre);
        Assert.Equal(Grupo, detalle.GruposNutricionales[0].Id);
        Assert.Equal("Avena", Assert.Single(detalle.Items).Nombre);
    }

    [Fact]
    public async Task Un_error_de_la_api_lanza_ApiException_con_el_detail()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"detail":"La dieta no tiene grupos configurados."}""", Encoding.UTF8, "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerAsync(Menu));

        Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
        Assert.Equal("La dieta no tiene grupos configurados.", error.Message);
    }

    [Fact]
    public async Task ObtenerAsync_lanza_si_la_respuesta_exitosa_viene_vacia()
    {
        var handler = new HandlerFalso(_ => Vacia(HttpStatusCode.OK));

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ObtenerAsync(Menu));

        Assert.Equal("La API devolvió una respuesta vacía.", error.Message);
    }

    [Fact]
    public async Task GenerarAutomaticamenteAsync_lanza_si_la_respuesta_exitosa_viene_vacia()
    {
        var handler = new HandlerFalso(_ => Vacia(HttpStatusCode.Created));

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).GenerarAutomaticamenteAsync(
            new SolicitudDeGeneracion(Dieta, 12, [new(TipoUno, 1m)], [Grupo])));

        Assert.Equal("La API devolvió una respuesta vacía.", error.Message);
    }

    [Fact]
    public async Task ListarDePacienteAsync_pide_los_menus_asignados_al_paciente()
    {
        var paciente = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""[{"id":"{{Menu}}","dietaId":"{{Dieta}}","fechaCreacion":"2026-11-20T10:00:00Z","creador":{"id":"{{Guid.NewGuid()}}","nombre":"Ana"},"esAutomatico":true,"cantidadTotalAlimentos":2,"estado":"Final","dictamen":null,"reemplazaA":null,"distribucion":[],"gruposNutricionales":[],"items":[{"id":"{{Grupo}}","nombre":"Avena"}]}]"""));

        var menus = await Crear(handler).ListarDePacienteAsync(paciente);

        Assert.Equal($"/api/pacientes/{paciente}/menus", handler.Recibida!.RequestUri!.AbsolutePath);
        var menu = Assert.Single(menus);
        Assert.Equal(Menu, menu.Id);
        Assert.Equal("Avena", Assert.Single(menu.Items).Nombre);
    }

    [Fact]
    public async Task ListarServiciosDePacienteAsync_pide_los_servicios_con_sus_consumos()
    {
        var paciente = Guid.NewGuid();
        var handler = new HandlerFalso(req => Json(req, $$"""[{"menuId":"{{Menu}}","dietaId":"{{Dieta}}","fecha":"2026-11-25","consumos":[{"itemId":"{{Grupo}}","nombre":"Avena","aceptacion":false}]}]"""));

        var servicios = await Crear(handler).ListarServiciosDePacienteAsync(paciente);

        Assert.Equal($"/api/pacientes/{paciente}/consumos", handler.Recibida!.RequestUri!.AbsolutePath);
        var servicio = Assert.Single(servicios);
        Assert.Equal(new DateOnly(2026, 11, 25), servicio.Fecha);
        Assert.False(Assert.Single(servicio.Consumos).Aceptacion);
    }

    [Fact]
    public async Task AsignarAsync_envia_el_paciente_a_las_asignaciones_del_menu()
    {
        var paciente = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).AsignarAsync(Menu, paciente);

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/menus/{Menu}/asignaciones", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal(paciente, json.RootElement.GetProperty("pacienteId").GetGuid());
    }

    [Fact]
    public async Task RegistrarServicioAsync_envia_la_fecha_y_la_aceptacion_de_cada_item()
    {
        var paciente = Guid.NewGuid();
        var otroItem = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        var formulario = new ServicioFormulario
        {
            Fecha = new DateOnly(2026, 11, 25),
            Consumos = [new() { ItemId = Grupo, Nombre = "Avena", Aceptacion = true }, new() { ItemId = otroItem, Nombre = "Té", Aceptacion = false }],
        };

        await Crear(handler).RegistrarServicioAsync(Menu, paciente, formulario);

        Assert.Equal($"/api/menus/{Menu}/asignaciones/{paciente}/servicios", handler.Recibida!.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal("2026-11-25", json.RootElement.GetProperty("fecha").GetString());
        var consumos = json.RootElement.GetProperty("consumos").EnumerateArray().ToList();
        Assert.Equal(2, consumos.Count);
        Assert.Equal(Grupo, consumos[0].GetProperty("itemId").GetGuid());
        Assert.True(consumos[0].GetProperty("aceptacion").GetBoolean());
        Assert.False(consumos[1].GetProperty("aceptacion").GetBoolean());
        Assert.False(consumos[0].TryGetProperty("nombre", out _));
    }

    [Fact]
    public async Task Un_409_al_asignar_llega_como_ApiException_con_su_detalle()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"status":409,"detail":"El menú ya está asignado a ese paciente."}"""),
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).AsignarAsync(Menu, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Conflict, error.StatusCode);
        Assert.Equal("El menú ya está asignado a ese paciente.", error.Message);
    }

    [Fact]
    public async Task ValidarAsync_envia_el_dictamen_a_la_ruta_correcta()
    {
        var menuId = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).ValidarAsync(menuId, aprobado: false, new DictamenFormulario { Observaciones = "Ajustar la distribución." });

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/menus/{menuId}/validar", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.False(json.RootElement.GetProperty("aprobado").GetBoolean());
        Assert.Equal("Ajustar la distribución.", json.RootElement.GetProperty("observaciones").GetString());
    }

    [Fact]
    public async Task RegistrarReemplazoAsync_envia_el_menu_rechazado_al_menu_nuevo()
    {
        var nuevo = Guid.NewGuid();
        var rechazado = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        await Crear(handler).RegistrarReemplazoAsync(nuevo, rechazado);

        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/menus/{nuevo}/reemplazo", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        Assert.Equal(rechazado, json.RootElement.GetProperty("menuRechazadoId").GetGuid());
    }

    [Fact]
    public async Task Un_409_al_validar_llega_como_ApiException_con_su_detalle()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = new StringContent("""{"status":409,"detail":"El menú ya tiene dictamen."}"""),
        });

        var error = await Assert.ThrowsAsync<ApiException>(() => Crear(handler).ValidarAsync(Menu, true, new DictamenFormulario()));

        Assert.Equal("El menú ya tiene dictamen.", error.Message);
    }



    [Fact]
    public async Task ConfeccionarMenuManualAsync_envia_los_items_y_el_rechazado_a_la_ruta_de_la_dieta()
    {
        var creado = Guid.NewGuid();
        string? cuerpo = null;
        var handler = new HandlerFalso(req =>
        {
            cuerpo = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return Json(req, $$"""{"id":"{{creado}}","advertencias":[]}""");
        });
        var itemUno = Guid.NewGuid();
        var itemDos = Guid.NewGuid();
        var rechazado = Guid.NewGuid();

        var resultado = await Crear(handler).ConfeccionarMenuManualAsync(Dieta, [itemUno, itemDos], rechazado);

        Assert.Equal(creado, resultado.Id);
        Assert.Empty(resultado.Advertencias);
        Assert.Equal(HttpMethod.Post, handler.Recibida!.Method);
        Assert.Equal($"/api/dietas/{Dieta}/menus", handler.Recibida.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(cuerpo!);
        var items = json.RootElement.GetProperty("itemIds").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal(itemUno, items[0].GetGuid());
        Assert.Equal(itemDos, items[1].GetGuid());
        Assert.Equal(rechazado, json.RootElement.GetProperty("menuRechazadoId").GetGuid());
    }

    [Fact]
    public async Task ConfeccionarMenuManualAsync_envia_menu_rechazado_nulo_cuando_no_se_indica()
    {
        var handler = new HandlerFalso(_ => Json(_, """{"id":"00000000-0000-0000-0000-000000000000","advertencias":[]}"""));
        await Crear(handler).ConfeccionarMenuManualAsync(Dieta, [Guid.NewGuid()], null);
        Assert.Empty(handler.Recibida!.RequestUri!.Query);
    }

    private static HttpResponseMessage Json(HttpRequestMessage _, string json)
        => new(HttpStatusCode.OK) { Content = JsonContent.Create(JsonDocument.Parse(json).RootElement) };

    private static HttpResponseMessage Vacia(HttpStatusCode estado)
        => new(estado) { Content = new StringContent("null", Encoding.UTF8, "application/json") };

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
