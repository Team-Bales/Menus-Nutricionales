using Menus.Domain.Excepciones;

namespace Menus.Domain.ValueObjects;

/// <summary>
/// Cantidad total de alimentos de un menú.
/// Entero estrictamente positivo (R7-15). El tope de <see cref="Maximo"/> aplica solo a la generación
/// automática (RD-10), no a la confección manual.
/// </summary>
/// <param name="Valor">Número de alimentos que contiene el menú.</param>
public sealed record CantidadTotalAlimentos(int Valor)
{
    /// <summary>
    /// Máximo de alimentos de un menú generado automáticamente (RD-10, #423): muy por encima de un menú real (los de
    /// ejemplo tienen entre 3 y 6) y por debajo del banco de ejemplo. La base solo exige que sea positiva (R7-15).
    /// </summary>
    public const int Maximo = 50;

    /// <summary>
    /// Crea una nueva cantidad total de alimentos.
    /// </summary>
    /// <param name="valor">Número de alimentos (estrictamente positivo).</param>
    /// <exception cref="DatoInvalidoException">
    /// Si <paramref name="valor"/> no es estrictamente positivo.
    /// </exception>
    public static CantidadTotalAlimentos Crear(int valor)
    {
        if (valor <= 0)
        {
            throw new DatoInvalidoException(nameof(valor), "La cantidad total de alimentos debe ser estrictamente positiva.");
        }

        return new CantidadTotalAlimentos(valor);
    }

    /// <summary>
    /// Conversión implícita a <see cref="int"/>.
    /// </summary>
    public static implicit operator int(CantidadTotalAlimentos cantidad) => cantidad.Valor;

    /// <summary>
    /// Conversión explícita desde <see cref="int"/>.
    /// </summary>
    public static explicit operator CantidadTotalAlimentos(int valor) => Crear(valor);
}
