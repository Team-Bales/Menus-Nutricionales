namespace Menus.Application.IA.Orquestacion.Provisionales;

/// <summary>
/// Versión provisional de <see cref="IGeneradorDeterminista"/> hasta el #328 (decisión del #330): junta los resúmenes
/// de los bloques <c>valoracion</c> y <c>aceptacion</c>, que ya están en lenguaje natural.
/// </summary>
/// <remarks>
/// Sus cifras son las de los bloques, así que no hace falta verificarla. El #328 la reemplaza por la plantilla del §7
/// (resultado, tasa global y por nivel, ítems rechazados) sin tocar el orquestador.
/// </remarks>
internal sealed class GeneradorDeterministaProvisional : IGeneradorDeterminista
{
    /// <summary>El resumen cuando no hay datos.</summary>
    internal const string SinDatos = "No hay datos suficientes para explicar esta valoración.";

    /// <inheritdoc />
    public RespuestaIADto Explicar(IReadOnlyList<BloqueDeContexto> bloques)
    {
        ArgumentNullException.ThrowIfNull(bloques);
        var resumen = bloques.Count == 0 ? SinDatos : string.Join(' ', bloques.Select(b => b.Resumen));
        return new RespuestaIADto(resumen, [], [], [], [.. bloques.Select(b => b.Fuente)], GeneradoPorIA: false);
    }
}
