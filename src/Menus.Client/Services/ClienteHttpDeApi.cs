using System.Globalization;
using System.Net;

namespace Menus.Client.Services;

/// <summary>
/// Construye el <see cref="HttpClient"/> hacia la API con su cadena de handlers (#388): el de autorización por
/// fuera, que pone el token, y el de conexión por dentro, que convierte un fallo de red o un tiempo agotado en una
/// <see cref="ApiException"/>.
/// </summary>
public static class ClienteHttpDeApi
{
    /// <summary>Tiempo máximo de espera de una petición a la API si no se indica otro.</summary>
    /// <remarks>
    /// Supera a propósito los 30 s que la API espera por defecto a la IA (<c>IA:TimeoutSegundos</c>): si ambos
    /// fueran iguales, con un modelo lento el cliente cortaría antes de recibir la explicación determinista.
    /// </remarks>
    public static readonly TimeSpan TiempoMaximoPorDefecto = TimeSpan.FromSeconds(45);

    /// <summary>
    /// Tope del tiempo configurable. Un valor enorme haría que <c>CancelAfter</c> lanzara
    /// <see cref="ArgumentOutOfRangeException"/> en todas las peticiones.
    /// </summary>
    private const int SegundosMaximos = 3600;

    /// <summary>
    /// Lee el tiempo máximo de espera, en segundos enteros positivos, de la configuración del cliente
    /// (<c>Api:TiempoMaximoSegundos</c> en <c>wwwroot/appsettings.json</c>).
    /// </summary>
    /// <remarks>
    /// Un valor ausente, vacío, no numérico, con decimales, cero, negativo o que no cabe en un entero se ignora y se
    /// usa <see cref="TiempoMaximoPorDefecto"/>: un error de configuración no debe dejar el cliente sin límite de
    /// espera. Si se sube por encima de 60 s hay que subir también <c>proxy_read_timeout</c> de nginx (por defecto,
    /// 60 s), o nginx cortará la petición antes y llegará como un 504. Un valor por encima de 3600 s se limita a 3600.
    /// </remarks>
    /// <param name="valor">El texto configurado, o <see langword="null"/> si no hay.</param>
    /// <returns>El tiempo máximo que debe usar el cliente.</returns>
    public static TimeSpan LeerTiempoMaximo(string? valor)
        => int.TryParse(valor, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var segundos) && segundos > 0
            ? TimeSpan.FromSeconds(Math.Min(segundos, SegundosMaximos))
            : TiempoMaximoPorDefecto;

    /// <summary>Crea el cliente hacia la API.</summary>
    /// <param name="autorizacion">Handler exterior; en la aplicación, <see cref="AutorizacionHandler"/>.</param>
    /// <param name="transporte">Handler que hace la petición real; en la aplicación, <see cref="HttpClientHandler"/>.</param>
    /// <param name="baseUrl">Dirección base de la API.</param>
    /// <param name="tiempoMaximo">
    /// Tiempo máximo de espera de cada petición; por defecto, <see cref="TiempoMaximoPorDefecto"/>. Lo controla
    /// <see cref="ConexionHandler"/>, por eso el <see cref="HttpClient.Timeout"/> queda infinito.
    /// </param>
    /// <returns>El cliente listo para los adaptadores de la API.</returns>
    public static HttpClient Crear(
        DelegatingHandler autorizacion,
        HttpMessageHandler transporte,
        Uri baseUrl,
        TimeSpan? tiempoMaximo = null)
    {
        autorizacion.InnerHandler = new ConexionHandler(tiempoMaximo ?? TiempoMaximoPorDefecto) { InnerHandler = transporte };
        return new HttpClient(autorizacion) { BaseAddress = baseUrl, Timeout = Timeout.InfiniteTimeSpan };
    }
}

/// <summary>
/// Convierte la falta de conexión con la API (caída, sin red, CORS) y la falta de respuesta a tiempo en una
/// <see cref="ApiException"/> con <see cref="MensajesDeConexion.SinServidor"/>. Así todas las páginas, que ya
/// capturan <see cref="ApiException"/>, muestran el aviso de conexión en lugar de dejar la excepción sin manejar.
/// </summary>
/// <remarks>
/// El tiempo máximo lo lleva este handler y no el <see cref="HttpClient"/>: así distingue su propio vencimiento,
/// que se convierte, de la cancelación del llamador, que se propaga tal cual. El cuerpo de la respuesta se lee
/// aquí, dentro del mismo límite: un corte o una espera a mitad del cuerpo también llega como aviso de conexión y
/// nunca se queda esperando sin fin.
/// </remarks>
/// <param name="tiempoMaximo">Tiempo máximo de espera de cada petición.</param>
public sealed class ConexionHandler(TimeSpan tiempoMaximo) : DelegatingHandler
{
    /// <inheritdoc/>
    /// <exception cref="ApiException">
    /// La petición no obtuvo respuesta o no la obtuvo a tiempo (<see cref="HttpStatusCode.ServiceUnavailable"/>).
    /// </exception>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(tiempoMaximo);
        HttpResponseMessage? respuesta = null;
        try
        {
            respuesta = await base.SendAsync(request, limite.Token);
            await respuesta.Content.LoadIntoBufferAsync(limite.Token);
            return respuesta;
        }
        catch (Exception ex) when (ex is HttpRequestException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            respuesta?.Dispose();
            throw new ApiException(HttpStatusCode.ServiceUnavailable, MensajesDeConexion.SinServidor, ex);
        }
        catch
        {
            respuesta?.Dispose();
            throw;
        }
    }
}
