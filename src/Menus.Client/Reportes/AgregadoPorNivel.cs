namespace Menus.Client.Reportes;

/// <summary>Tasa de aceptación agregada de un nivel calórico (o del menú completo) en el reporte 4.</summary>
/// <param name="Nivel">Nombre del nivel calórico, o <see cref="AgregadoPorNivel.MenuCompleto"/>.</param>
/// <param name="Servicios">Suma de los servicios con consumo de los ítems del nivel.</param>
/// <param name="Aceptaciones">Suma de las aceptaciones de los ítems del nivel.</param>
/// <param name="Tasa">Aceptaciones ÷ servicios, o <see langword="null"/> si no hay servicios.</param>
public sealed record TasaDeNivel(string Nivel, long Servicios, long Aceptaciones, decimal? Tasa);

/// <summary>
/// Agrega por nivel calórico las filas del reporte 4 (consulta 4: «tasaAceptación(nivel, menú) = Σ aceptados ÷ Σ
/// servicios», #472). Se calcula con las filas que ya devolvió la API.
/// </summary>
public static class AgregadoPorNivel
{
    /// <summary>Etiqueta de la fila del menú completo.</summary>
    public const string MenuCompleto = "Menú completo";

    /// <summary>Niveles calóricos en su orden: siempre se muestran, aunque el menú no tenga ítems de alguno.</summary>
    public static IReadOnlyList<string> Niveles { get; } = ["Bajo", "Medio", "Alto"];

    /// <summary>
    /// Una fila por nivel (Bajo, Medio, Alto; después, cualquier otro nombre que traigan las filas) y la del menú
    /// completo al final.
    /// </summary>
    /// <param name="filas">Filas del reporte 4.</param>
    public static IReadOnlyList<TasaDeNivel> Calcular(IReadOnlyList<DesempenoItem> filas)
    {
        var otros = filas.Select(fila => fila.NivelCalorico)
            .Where(nivel => !Niveles.Contains(nivel, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        return
        [
            .. Niveles.Concat(otros).Select(nivel => Agregar(
                nivel,
                filas.Where(fila => string.Equals(fila.NivelCalorico, nivel, StringComparison.OrdinalIgnoreCase)))),
            Agregar(MenuCompleto, filas),
        ];
    }

    private static TasaDeNivel Agregar(string nivel, IEnumerable<DesempenoItem> filas)
    {
        var servicios = filas.Sum(fila => fila.ServiciosConConsumo);
        var aceptaciones = filas.Sum(fila => fila.Aceptaciones);
        return new TasaDeNivel(nivel, servicios, aceptaciones, servicios == 0 ? null : (decimal)aceptaciones / servicios);
    }
}
