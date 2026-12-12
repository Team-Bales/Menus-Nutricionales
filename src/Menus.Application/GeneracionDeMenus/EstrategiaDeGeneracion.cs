using System.Text.Json.Serialization;

namespace Menus.Application.GeneracionDeMenus;

/// <summary>Criterio con el que se eligen los ítems de un menú generado automáticamente (#540).</summary>
/// <remarks>
/// Viaja por su nombre en texto; los enteros ya definidos (0 y 1) siguen aceptándose como lo hacía la API
/// antes del conversor global de #540. Un entero que no corresponde a un valor definido (p. ej. 99) se rechaza
/// al enlazar el cuerpo, así la API responde 400 en vez de dejar pasar un valor de enum indefinido.
/// </remarks>
[JsonConverter(typeof(ConversorDeEstrategiaDeGeneracion))]
public enum EstrategiaDeGeneracion
{
    /// <summary>Al azar dentro de cada tipo de preparación (la estrategia por defecto).</summary>
    Aleatoria = 0,

    /// <summary>Reparte los ítems de cada tipo por igual entre los niveles calóricos.</summary>
    EquilibradaPorNivelCalorico = 1,
}

/// <summary>Elige la estrategia de selección que corresponde a cada <see cref="EstrategiaDeGeneracion"/> (#540).</summary>
public interface IEstrategiasDeGeneracion
{
    /// <param name="estrategia">Criterio pedido.</param>
    /// <returns>La estrategia que lo implementa.</returns>
    IEstrategiaGeneracionMenu Obtener(EstrategiaDeGeneracion estrategia);
}

/// <inheritdoc/>
public sealed class EstrategiasDeGeneracion(
    EstrategiaGeneracionAleatoria aleatoria,
    EstrategiaEquilibradaPorNivelCalorico equilibradaPorNivelCalorico) : IEstrategiasDeGeneracion
{
    /// <inheritdoc/>
    public IEstrategiaGeneracionMenu Obtener(EstrategiaDeGeneracion estrategia) => estrategia switch
    {
        EstrategiaDeGeneracion.Aleatoria => aleatoria,
        EstrategiaDeGeneracion.EquilibradaPorNivelCalorico => equilibradaPorNivelCalorico,
        _ => throw new ArgumentOutOfRangeException(nameof(estrategia), estrategia, "Estrategia de generación desconocida."),
    };
}
