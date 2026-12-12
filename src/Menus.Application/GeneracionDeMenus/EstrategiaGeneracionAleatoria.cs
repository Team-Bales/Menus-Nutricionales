using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.ValueObjects;

namespace Menus.Application.GeneracionDeMenus;

/// <summary>
/// Estrategia por defecto de <see cref="IEstrategiaGeneracionMenu"/> (#98): reparte la cantidad total entre los
/// tipos de preparación según sus proporciones, con el método del resto mayor para que la suma coincida
/// exactamente, y dentro de cada tipo elige al azar entre los ítems compatibles, priorizando los de los grupos
/// que el menú debe cubrir (informe, RF-10).
/// </summary>
public sealed class EstrategiaGeneracionAleatoria : IEstrategiaGeneracionMenu
{
    /// <inheritdoc/>
    public IReadOnlyList<Guid> SeleccionarItems(
        IReadOnlyList<ItemAlimentario> itemsCompatibles,
        DistribucionTiposPreparacion distribucion,
        CoberturaGruposNutricionales cobertura,
        CantidadTotalAlimentos cantidadTotal)
        => SeleccionPorTipo.Seleccionar(
            itemsCompatibles,
            distribucion,
            cobertura,
            cantidadTotal,
            candidatos => candidatos.OrderBy(_ => Random.Shared.Next()));

    /// <summary>
    /// Reparte <paramref name="total"/> entre los tipos de preparación de <paramref name="distribucion"/>
    /// según sus proporciones. Usa el método del resto mayor (apportionment): cada tipo recibe el piso de su
    /// cuota exacta, y los puestos que faltan para llegar al total se asignan, de a uno, a los tipos con mayor
    /// resto. Así la suma siempre coincide exactamente con el total, aunque las proporciones no den números enteros.
    /// </summary>
    /// <remarks>
    /// Las proporciones se normalizan (cada una dividida por su suma) antes de calcular las cuotas (#423): RS-08
    /// admite que sumen entre 0,999 y 1,001, y sin normalizar, con totales grandes, faltaban más puestos que tipos
    /// (o sobraban ítems). Normalizadas, las cuotas suman el total, los pisos quedan a menos de un puesto por tipo y
    /// el faltante nunca supera la cantidad de tipos.
    /// </remarks>
    internal static List<(Guid TipoPreparacionId, int Cantidad)> RepartirPorTipo(
        DistribucionTiposPreparacion distribucion,
        int total)
    {
        var suma = distribucion.Proporciones.Sum(p => p.Valor);

        var cuotas = distribucion.Proporciones
            .Select(p => (p.TipoPreparacionId, Exacta: p.Valor / suma * total))
            .Select(c => (c.TipoPreparacionId, Piso: (int)Math.Floor(c.Exacta), Resto: c.Exacta - Math.Floor(c.Exacta)))
            .ToArray();

        var cantidades = cuotas.ToDictionary(c => c.TipoPreparacionId, c => c.Piso);

        var faltante = total - cuotas.Sum(c => c.Piso);
        var porMayorResto = cuotas.OrderByDescending(c => c.Resto).Select(c => c.TipoPreparacionId).ToList();
        for (var i = 0; i < faltante; i++)
        {
            cantidades[porMayorResto[i]]++;
        }

        return [.. cantidades.Select(kv => (kv.Key, kv.Value))];
    }
}
