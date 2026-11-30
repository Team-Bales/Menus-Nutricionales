using System.Net;
using System.Text;
using Menus.Client.Reportes;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas del adaptador de los endpoints de reportes (#91): rutas, parámetros y errores.</summary>
public sealed class ReportesApiTests
{
    private static readonly Guid Dieta = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtraDieta = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Menu = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Revisor = Guid.Parse("44444444-4444-4444-4444-444444444444");

    [Fact]
    public async Task Menus_automaticos_arma_la_ruta_con_la_dieta_y_el_orden()
    {
        var handler = Responder("[]");

        await Crear(handler).MenusAutomaticosAsync(Dieta, new("creador", "desc"));

        Assert.Equal(
            $"/api/reportes/menus-automaticos?dietaId={Dieta}&orden=creador&direccion=desc",
            handler.Recibida!.RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task Alimentos_mas_usados_incluye_el_top()
    {
        var handler = Responder("[]");

        await Crear(handler).AlimentosMasUsadosAsync(Dieta, 5, new("menusFinales", "asc"));

        Assert.Equal(
            $"/api/reportes/alimentos-mas-usados?dietaId={Dieta}&top=5&orden=menusFinales&direccion=asc",
            handler.Recibida!.RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task Dictamenes_y_desempeno_llevan_su_identificador()
    {
        var handler = Responder("[]");

        await Crear(handler).DictamenesAsync(Revisor, new());
        Assert.Equal($"/api/reportes/dictamenes?revisorId={Revisor}", handler.Recibida!.RequestUri!.PathAndQuery);

        await Crear(handler).DesempenoMenuAsync(Menu, new());
        Assert.Equal($"/api/reportes/desempeno-menu?menuId={Menu}", handler.Recibida!.RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task Sin_orden_no_envia_los_parametros_de_orden()
    {
        var handler = Responder("[]");

        await Crear(handler).DictamenesAsync(Revisor, new OrdenDeReporte());

        var ruta = handler.Recibida!.RequestUri!;
        Assert.DoesNotContain("orden", ruta.Query);
        Assert.DoesNotContain("direccion", ruta.Query);
    }

    [Fact]
    public async Task Comparacion_de_dietas_repite_el_parametro_por_cada_dieta_y_ordena_cada_tabla()
    {
        var handler = Responder("""{"porGrupo":[],"porNivel":[],"criterios":[]}""");

        await Crear(handler).ComparacionDietasAsync(
            [Dieta, OtraDieta],
            soloFinales: true,
            new("dieta", "asc"),
            new("nivelCalorico", "desc"),
            new());

        Assert.Equal(
            $"/api/reportes/comparacion-dietas?dietas={Dieta}&dietas={OtraDieta}&soloFinales=true"
            + "&ordenGrupos=dieta&direccionGrupos=asc&ordenNiveles=nivelCalorico&direccionNiveles=desc",
            handler.Recibida!.RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task Correlacion_nutricional_incluye_el_periodo_y_el_minimo_de_consumos()
    {
        var handler = Responder("""{"correlaciones":[],"itemsMasRechazados":[],"revalorizaciones":[]}""");
        var desde = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        var hasta = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        await Crear(handler).CorrelacionNutricionalAsync(desde, hasta, 2, new(), new("tasaRechazo", "desc"), new());

        var ruta = handler.Recibida!.RequestUri!.PathAndQuery;
        Assert.StartsWith("/api/reportes/correlacion-nutricional?", ruta);
        Assert.Contains("minimoConsumos=2", ruta);
        Assert.Contains($"desde={Uri.EscapeDataString(desde.ToString("O"))}", ruta);
        Assert.Contains($"hasta={Uri.EscapeDataString(hasta.ToString("O"))}", ruta);
        Assert.Contains("ordenRechazos=tasaRechazo&direccionRechazos=desc", ruta);
    }

    [Fact]
    public async Task Un_error_de_la_api_llega_con_el_detail_del_problem_details()
    {
        var handler = new HandlerFalso(_ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent(
                """{"detail":"La dieta no existe."}""",
                Encoding.UTF8,
                "application/problem+json")
        });

        var error = await Assert.ThrowsAsync<ApiException>(
            () => Crear(handler).MenusAutomaticosAsync(Dieta, new()));

        Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);
        Assert.Equal("La dieta no existe.", error.Message);
    }

    [Fact]
    public void Al_pulsar_la_misma_columna_invierte_la_direccion_y_al_cambiar_empieza_ascendente()
    {
        var orden = new OrdenDeReporte("dieta", "asc");

        var invertido = orden.AlPulsar("dieta");
        var otro = invertido.AlPulsar("items");
        var vuelto = new OrdenDeReporte("dieta", "desc").AlPulsar("dieta");

        Assert.Equal(new OrdenDeReporte("dieta", "desc"), invertido);
        Assert.Equal(new OrdenDeReporte("items", "asc"), otro);
        Assert.Equal(new OrdenDeReporte("dieta", "asc"), vuelto);
    }

    [Fact]
    public void Solo_hay_orden_si_la_columna_no_esta_vacia()
    {
        Assert.False(new OrdenDeReporte().TieneOrden);
        Assert.False(new OrdenDeReporte("  ").TieneOrden);
        Assert.True(new OrdenDeReporte("dieta").TieneOrden);
    }

    [Fact]
    public async Task Una_respuesta_json_nula_lanza_api_exception()
    {
        var handler = Responder("null");

        var error = await Assert.ThrowsAsync<ApiException>(
            () => Crear(handler).MenusAutomaticosAsync(Dieta, new()));

        Assert.Equal("La API devolvió una respuesta vacía.", error.Message);
    }

    [Fact]
    public async Task La_comparacion_sin_menus_finales_envia_false()
    {
        var handler = Responder("""{"porGrupo":[],"porNivel":[],"criterios":[]}""");

        await Crear(handler).ComparacionDietasAsync([Dieta, OtraDieta], soloFinales: false, new(), new(), new());

        Assert.Contains("soloFinales=false", handler.Recibida!.RequestUri!.Query);
        Assert.DoesNotContain("orden", handler.Recibida.RequestUri.Query);
    }

    [Fact]
    public async Task La_correlacion_sin_periodo_no_envia_desde_ni_hasta()
    {
        var handler = Responder("""{"correlaciones":[],"itemsMasRechazados":[],"revalorizaciones":[]}""");

        await Crear(handler).CorrelacionNutricionalAsync(null, null, 1, new(), new(), new());

        var ruta = handler.Recibida!.RequestUri!.PathAndQuery;
        Assert.Equal("/api/reportes/correlacion-nutricional?minimoConsumos=1", ruta);
    }

    private static ReportesApi Crear(HttpMessageHandler handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") });

    private static HandlerFalso Responder(string json)
        => new(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        });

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
