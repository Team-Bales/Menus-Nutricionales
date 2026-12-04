using System.Security.Cryptography;
using System.Text;
using Menus.Application.Comun;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Menus.Application.IA.Orquestacion;

/// <summary>
/// Caché de respuestas de IA sobre <see cref="ICache"/> (Redis, #329, contrato de IA §9). Guarda la
/// <see cref="RespuestaIADto"/> ya verificada, nunca el prompt, con la clave
/// <c>ia:{tarea}:{modo}:{VersionDePrompt}:{sha256(entrada)}</c>.
/// </summary>
/// <remarks>
/// La clave es un hash de la entrada: si cambian los datos cambia la clave, así que no hace falta invalidar a mano.
/// Un fallo de la caché nunca impide responder: la búsqueda devuelve <see langword="null"/> y el guardado no propaga
/// la excepción, como exige el contrato de <see cref="ICache"/>.
/// </remarks>
internal sealed class CacheDeRespuestasIA(ICache cache, IOptions<IAOptions> opciones, ILogger<CacheDeRespuestasIA> logger) : ICacheDeRespuestasIA
{
    /// <summary>Tiempo de vida de cada respuesta (contrato de IA §9). Solo limpia claves huérfanas.</summary>
    private static readonly TimeSpan TiempoDeVida = TimeSpan.FromHours(24);

    /// <inheritdoc />
    public async Task<RespuestaIADto?> ObtenerAsync(TareaIA tarea, ModoDeRespuesta modo, string entrada, CancellationToken ct)
    {
        try
        {
            return await cache.ObtenerAsync<RespuestaIADto>(Clave(tarea, modo, entrada), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "No se pudo leer la caché de respuestas de IA; la respuesta se calcula de nuevo.");
            return null;
        }
    }

    /// <inheritdoc />
    public async Task GuardarAsync(TareaIA tarea, ModoDeRespuesta modo, string entrada, RespuestaIADto respuesta, CancellationToken ct)
    {
        try
        {
            await cache.GuardarAsync(Clave(tarea, modo, entrada), respuesta, TiempoDeVida, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sin caché la respuesta se calcula de nuevo la próxima vez: no es motivo para fallar la consulta.
            logger.LogWarning(ex, "No se pudo guardar la respuesta de IA en la caché; se calculará de nuevo la próxima vez.");
        }
    }

    private string Clave(TareaIA tarea, ModoDeRespuesta modo, string entrada)
    {
        var modoTexto = modo == ModoDeRespuesta.Llm ? "llm" : "determinista";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(entrada))).ToLowerInvariant();
        return $"ia:{tarea.ToString().ToLowerInvariant()}:{modoTexto}:{opciones.Value.VersionDePrompt}:{hash}";
    }
}
