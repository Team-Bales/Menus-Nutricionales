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
    public async Task Menus_con_consumos_arma_la_ruta_con_la_dieta_y_lee_el_conteo()
    {
        var handler = Responder($$"""[{"menuId":"{{Menu}}","fechaCreacion":"2026-11-20T10:00:00+00:00","estado":"Final","cantidadDeConsumos":7}]""");

        var menus = await Crear(handler).MenusConConsumosPorDietaAsync(Dieta);

        Assert.Equal(
            $"/api/reportes/desempeno-menu/menus?dietaId={Dieta}",
            handler.Recibida!.RequestUri!.PathAndQuery);
        var menu = Assert.Single(menus);
        Assert.Equal(Menu, menu.MenuId);
        Assert.Equal(7, menu.CantidadDeConsumos);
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
    public async Task Los_dtos_de_cada_reporte_se_deserializan_completos()
    {
        var menu = Menu.ToString();
        var dieta = Dieta.ToString();
        var revisor = Revisor.ToString();
        var handler = Responder($$"""
            [
              {"menuId":"{{menu}}","creador":"Ana","fechaCreacion":"2026-11-20T10:00:00+00:00","cantidadTotalAlimentos":12,"distribucion":"50 %","gruposCubiertos":"Cereales"}
            ]
            """);
        var menus = await Crear(handler).MenusAutomaticosAsync(Dieta, new());
        Assert.Equal(Menu, menus[0].MenuId);
        Assert.Equal("Ana", menus[0].Creador);
        Assert.Equal(12, menus[0].CantidadTotalAlimentos);
        Assert.Equal("50 %", menus[0].Distribucion);
        Assert.Equal("Cereales", menus[0].GruposCubiertos);

        handler = Responder($$"""
            [
              {"alimentoId":"{{menu}}","alimento":"Avena","nivelCalorico":"Medio","grupoNutricional":"Cereales","menusFinales":3}
            ]
            """);
        var alimentos = await Crear(handler).AlimentosMasUsadosAsync(Dieta, 5, new());
        Assert.Equal(Menu, alimentos[0].AlimentoId);
        Assert.Equal("Avena", alimentos[0].Alimento);
        Assert.Equal("Medio", alimentos[0].NivelCalorico);
        Assert.Equal("Cereales", alimentos[0].GrupoNutricional);
        Assert.Equal(3, alimentos[0].MenusFinales);

        handler = Responder($$"""
            [
              {"menuId":"{{menu}}","dieta":"Dieta basal","creador":"Ana","fechaCreacion":"2026-11-20T10:00:00+00:00","fechaValidacion":"2026-11-21T09:00:00+00:00","aprobado":true,"observaciones":null,"menuReemplazoId":null}
            ]
            """);
        var dictamenes = await Crear(handler).DictamenesAsync(Revisor, new());
        Assert.Equal(Menu, dictamenes[0].MenuId);
        Assert.Equal("Dieta basal", dictamenes[0].Dieta);
        Assert.Equal("Ana", dictamenes[0].Creador);
        Assert.True(dictamenes[0].Aprobado);
        Assert.Null(dictamenes[0].Observaciones);
        Assert.Null(dictamenes[0].MenuReemplazoId);

        handler = Responder($$"""
            [
              {"itemId":"{{menu}}","item":"Avena","clase":"Alimento","nivelCalorico":"Medio","serviciosConConsumo":4,"aceptaciones":3,"rechazos":1,"tasaAceptacion":0.75}
            ]
            """);
        var desempeno = await Crear(handler).DesempenoMenuAsync(Menu, new());
        Assert.Equal(Menu, desempeno[0].ItemId);
        Assert.Equal("Avena", desempeno[0].Item);
        Assert.Equal("Alimento", desempeno[0].Clase);
        Assert.Equal("Medio", desempeno[0].NivelCalorico);
        Assert.Equal(4, desempeno[0].ServiciosConConsumo);
        Assert.Equal(3, desempeno[0].Aceptaciones);
        Assert.Equal(1, desempeno[0].Rechazos);
        Assert.Equal(0.75m, desempeno[0].TasaAceptacion);

        handler = Responder($$"""
            {
              "porGrupo":[{"dietaId":"{{dieta}}","dieta":"Dieta basal","grupoNutricional":"Cereales","items":3,"porcentaje":75}],
              "porNivel":[{"dietaId":"{{dieta}}","dieta":"Dieta basal","nivelCalorico":"Medio","items":3,"porcentaje":75}],
              "criterios":[{"dietaId":"{{dieta}}","dieta":"Dieta basal","menuId":"{{menu}}","estado":"Final","items":3,"cantidadDeclarada":3,"cantidadCumple":true,"proporcionesCumplen":true,"tiposFueraDeProporcion":null,"requeridosCubiertos":true,"requeridosFaltantes":null,"prohibidosAusentes":true,"prohibidosPresentes":null}]
            }
            """);
        var comparacion = await Crear(handler).ComparacionDietasAsync([Dieta], false, new(), new(), new());
        Assert.Equal(Dieta, comparacion.PorGrupo[0].DietaId);
        Assert.Equal("Cereales", comparacion.PorGrupo[0].GrupoNutricional);
        Assert.Equal(75m, comparacion.PorGrupo[0].Porcentaje);
        Assert.Equal(Dieta, comparacion.PorNivel[0].DietaId);
        Assert.Equal("Medio", comparacion.PorNivel[0].NivelCalorico);
        Assert.Equal(Dieta, comparacion.Criterios[0].DietaId);
        Assert.Equal(Menu, comparacion.Criterios[0].MenuId);
        Assert.Equal("Final", comparacion.Criterios[0].Estado);
        Assert.Equal(3, comparacion.Criterios[0].CantidadDeclarada);
        Assert.True(comparacion.Criterios[0].CantidadCumple);
        Assert.True(comparacion.Criterios[0].ProporcionesCumplen);
        Assert.Null(comparacion.Criterios[0].TiposFueraDeProporcion);
        Assert.True(comparacion.Criterios[0].RequeridosCubiertos);
        Assert.Null(comparacion.Criterios[0].RequeridosFaltantes);
        Assert.True(comparacion.Criterios[0].ProhibidosAusentes);
        Assert.Null(comparacion.Criterios[0].ProhibidosPresentes);

        handler = Responder($$"""
            {
              "correlaciones":[{"dietaId":"{{dieta}}","dieta":"Dieta basal","menusValorados":4,"coeficienteSpearman":0.5}],
              "itemsMasRechazados":[{"itemId":"{{menu}}","item":"Avena","clase":"Alimento","descriptor":"Ana","consumos":5,"rechazos":2,"tasaRechazo":0.4,"dietas":"Dieta basal"}],
              "revalorizaciones":[{"revalorizacionId":"{{revisor}}","pacienteId":"{{dieta}}","paciente":"Luis","sala":"Sala 101","dieta":"Dieta basal","valorRevalorizacion":4,"promedioSala":3.5,"diferencia":0.5}]
            }
            """);
        var correlacion = await Crear(handler).CorrelacionNutricionalAsync(null, null, 1, new(), new(), new());
        Assert.Equal(Dieta, correlacion.Correlaciones[0].DietaId);
        Assert.Equal(4, correlacion.Correlaciones[0].MenusValorados);
        Assert.Equal(0.5m, correlacion.Correlaciones[0].CoeficienteSpearman);
        Assert.Equal(Menu, correlacion.ItemsMasRechazados[0].ItemId);
        Assert.Equal("Ana", correlacion.ItemsMasRechazados[0].Descriptor);
        Assert.Equal(5, correlacion.ItemsMasRechazados[0].Consumos);
        Assert.Equal(2, correlacion.ItemsMasRechazados[0].Rechazos);
        Assert.Equal(0.4m, correlacion.ItemsMasRechazados[0].TasaRechazo);
        Assert.Equal(Revisor, correlacion.Revalorizaciones[0].RevalorizacionId);
        Assert.Equal(Dieta, correlacion.Revalorizaciones[0].PacienteId);
        Assert.Equal("Luis", correlacion.Revalorizaciones[0].Paciente);
        Assert.Equal("Sala 101", correlacion.Revalorizaciones[0].Sala);
        Assert.Equal(4, correlacion.Revalorizaciones[0].ValorRevalorizacion);
        Assert.Equal(3.5m, correlacion.Revalorizaciones[0].PromedioSala);
        Assert.Equal(0.5m, correlacion.Revalorizaciones[0].Diferencia);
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
