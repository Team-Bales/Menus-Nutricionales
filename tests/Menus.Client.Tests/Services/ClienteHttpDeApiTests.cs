using System.Net;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>
/// Pruebas del cliente HTTP hacia la API (#388): un fallo de conexión llega a las páginas como
/// <see cref="ApiException"/> con el mensaje de conexión, así todas lo muestran sin un <c>catch</c> propio.
/// </summary>
public sealed class ClienteHttpDeApiTests
{
    private static readonly Uri Base = new("http://localhost/");

    [Fact]
    public async Task Un_fallo_de_conexion_llega_como_ApiException_con_el_mensaje_de_conexion()
    {
        using var cliente = ClienteHttpDeApi.Crear(new PasoDirecto(), new Transporte(_ => throw new HttpRequestException("Failed to fetch")), Base);

        var ex = await Assert.ThrowsAsync<ApiException>(() => cliente.GetAsync("api/dietas"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ex.StatusCode);
        Assert.Equal(MensajesDeConexion.SinServidor, ex.Message);
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Fact]
    public async Task Una_api_que_no_responde_a_tiempo_llega_como_ApiException_con_el_mensaje_de_conexion()
    {
        using var cliente = ClienteHttpDeApi.Crear(
            new PasoDirecto(),
            new TransporteQueNoResponde(),
            Base,
            tiempoMaximo: TimeSpan.FromMilliseconds(50));

        var ex = await Assert.ThrowsAsync<ApiException>(() => cliente.GetAsync("api/dietas"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ex.StatusCode);
        Assert.Equal(MensajesDeConexion.SinServidor, ex.Message);
    }

    [Fact]
    public async Task Un_corte_al_leer_el_cuerpo_llega_como_ApiException_con_el_mensaje_de_conexion()
    {
        using var cliente = ClienteHttpDeApi.Crear(
            new PasoDirecto(),
            new Transporte(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new CuerpoQueFalla() }),
            Base);

        var ex = await Assert.ThrowsAsync<ApiException>(() => cliente.GetAsync("api/dietas", HttpCompletionOption.ResponseHeadersRead));

        Assert.Equal(MensajesDeConexion.SinServidor, ex.Message);
    }

    [Fact]
    public async Task Un_cuerpo_que_no_termina_de_llegar_respeta_el_tiempo_maximo()
    {
        using var cliente = ClienteHttpDeApi.Crear(
            new PasoDirecto(),
            new Transporte(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new CuerpoQueNoTermina() }),
            Base,
            tiempoMaximo: TimeSpan.FromMilliseconds(50));

        var ex = await Assert.ThrowsAsync<ApiException>(() => cliente.GetAsync("api/dietas"));

        Assert.Equal(MensajesDeConexion.SinServidor, ex.Message);
    }

    [Fact]
    public async Task El_cuerpo_de_la_respuesta_sigue_disponible_para_leerlo()
    {
        using var cliente = ClienteHttpDeApi.Crear(
            new PasoDirecto(),
            new Transporte(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"total\":3}") }),
            Base);

        using var respuesta = await cliente.GetAsync("api/dietas", HttpCompletionOption.ResponseHeadersRead);

        Assert.Equal("{\"total\":3}", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public void El_tiempo_maximo_lo_controla_el_handler_y_no_el_HttpClient()
    {
        using var cliente = ClienteHttpDeApi.Crear(new PasoDirecto(), new Transporte(_ => new HttpResponseMessage()), Base);

        Assert.Equal(Timeout.InfiniteTimeSpan, cliente.Timeout);
        Assert.Equal(TimeSpan.FromSeconds(45), ClienteHttpDeApi.TiempoMaximoPorDefecto);
    }

    [Theory]
    [InlineData("120", 120)]
    [InlineData("1", 1)]
    [InlineData(" 45 ", 45)]
    public void El_tiempo_maximo_configurado_se_lee_en_segundos(string valor, int segundos)
        => Assert.Equal(TimeSpan.FromSeconds(segundos), ClienteHttpDeApi.LeerTiempoMaximo(valor));

    [Theory]
    [InlineData("3600")]
    [InlineData("3601")]
    [InlineData("4294968")]
    [InlineData("2147483647")]
    public void Un_tiempo_maximo_excesivo_se_limita_a_una_hora(string valor)
        => Assert.Equal(TimeSpan.FromHours(1), ClienteHttpDeApi.LeerTiempoMaximo(valor));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1.5")]
    [InlineData("99999999999")]
    public void Un_tiempo_maximo_ausente_o_invalido_usa_el_de_por_defecto(string? valor)
        => Assert.Equal(ClienteHttpDeApi.TiempoMaximoPorDefecto, ClienteHttpDeApi.LeerTiempoMaximo(valor));

    [Fact]
    public async Task Una_respuesta_de_la_api_pasa_sin_cambios()
    {
        using var cliente = ClienteHttpDeApi.Crear(new PasoDirecto(), new Transporte(_ => new HttpResponseMessage(HttpStatusCode.Conflict)), Base);

        using var respuesta = await cliente.GetAsync("api/dietas");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    [Fact]
    public async Task La_cancelacion_del_llamador_no_se_convierte()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        using var cliente = ClienteHttpDeApi.Crear(new PasoDirecto(), new Transporte(_ => new HttpResponseMessage(HttpStatusCode.OK)), Base);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cliente.GetAsync("api/dietas", cts.Token));
    }

    [Fact]
    public async Task La_cancelacion_del_llamador_mientras_llega_el_cuerpo_no_se_convierte()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        using var cliente = ClienteHttpDeApi.Crear(
            new PasoDirecto(),
            new Transporte(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new CuerpoQueNoTermina() }),
            Base);

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cliente.GetAsync("api/dietas", cts.Token));

        Assert.IsNotType<ApiException>(ex);
    }

    [Fact]
    public async Task El_handler_de_autorizacion_va_por_fuera_y_recibe_la_peticion()
    {
        var autorizacion = new PasoDirecto();
        using var cliente = ClienteHttpDeApi.Crear(autorizacion, new Transporte(_ => new HttpResponseMessage(HttpStatusCode.OK)), Base);

        using var _ = await cliente.GetAsync("api/dietas");

        Assert.Equal(new Uri("http://localhost/api/dietas"), autorizacion.Recibida);
    }

    [Fact]
    public void Usa_la_direccion_base_indicada()
    {
        using var cliente = ClienteHttpDeApi.Crear(new PasoDirecto(), new Transporte(_ => new HttpResponseMessage()), Base);

        Assert.Equal(Base, cliente.BaseAddress);
    }

    /// <summary>Handler exterior que solo deja pasar la petición, en lugar del de autorización.</summary>
    private sealed class PasoDirecto : DelegatingHandler
    {
        public Uri? Recibida { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Recibida = request.RequestUri;
            return base.SendAsync(request, cancellationToken);
        }
    }

    /// <summary>Cuerpo cuya lectura se corta, como una conexión que cae a mitad de la respuesta.</summary>
    private sealed class CuerpoQueFalla : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
            => throw new HttpRequestException("Se cortó la conexión.");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    /// <summary>Cuerpo que no termina de llegar: espera hasta que lo cancelen.</summary>
    private sealed class CuerpoQueNoTermina : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context)
            => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context, CancellationToken cancellationToken)
            => await Task.Delay(Timeout.Infinite, cancellationToken);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    /// <summary>Transporte que nunca responde: espera hasta que lo cancelen.</summary>
    private sealed class TransporteQueNoResponde : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage();
        }
    }

    /// <summary>Transporte falso: responde o lanza según la función dada.</summary>
    private sealed class Transporte(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(responder(request));
        }
    }
}
