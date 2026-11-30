namespace Menus.Application.IA.Orquestacion.Provisionales;

/// <summary>
/// Versión provisional de <see cref="ICacheDeRespuestasIA"/> hasta el #329 (decisión del #330): no guarda nada, así
/// que siempre falla la búsqueda y el orquestador genera la respuesta.
/// </summary>
/// <remarks>
/// Es lo mismo que pasa cuando Redis no responde (contrato de <c>ICache</c>): responder sin caché es correcto, solo
/// más lento. El #329 la reemplaza por la caché en Redis con la clave del §9.
/// </remarks>
internal sealed class CacheDeRespuestasIANula : ICacheDeRespuestasIA
{
    /// <inheritdoc />
    public Task<RespuestaIADto?> ObtenerAsync(TareaIA tarea, ModoDeRespuesta modo, string entrada, CancellationToken ct)
        => Task.FromResult<RespuestaIADto?>(null);

    /// <inheritdoc />
    public Task GuardarAsync(TareaIA tarea, ModoDeRespuesta modo, string entrada, RespuestaIADto respuesta, CancellationToken ct)
        => Task.CompletedTask;
}
