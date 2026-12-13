namespace Menus.Client.Reportes;

/// <summary>
/// Etiquetas con las que el reporte 5 nombra cada dieta: el nombre, y si otra de las dietas comparadas se llama
/// igual, también los 8 primeros caracteres del identificador, para no mezclarlas (#472).
/// </summary>
public static class EtiquetasDeDieta
{
    /// <summary>La etiqueta de cada dieta, por su identificador.</summary>
    /// <param name="dietas">Identificador y nombre de las dietas; una misma dieta puede venir repetida.</param>
    public static IReadOnlyDictionary<Guid, string> Crear(IEnumerable<(Guid Id, string Nombre)> dietas)
    {
        var distintas = dietas.DistinctBy(dieta => dieta.Id).ToList();
        var repetidos = distintas.GroupBy(dieta => dieta.Nombre, StringComparer.OrdinalIgnoreCase)
            .Where(grupo => grupo.Count() > 1)
            .Select(grupo => grupo.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return distintas.ToDictionary(
            dieta => dieta.Id,
            dieta => repetidos.Contains(dieta.Nombre) ? $"{dieta.Nombre} ({dieta.Id.ToString("N")[..8]})" : dieta.Nombre);
    }
}
