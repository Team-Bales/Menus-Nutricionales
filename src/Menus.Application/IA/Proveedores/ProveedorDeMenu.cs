using System.Globalization;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;

namespace Menus.Application.IA.Proveedores;

/// <summary>
/// Fuente <c>menu</c> (#382, contrato de IA §4): la composición del menú valorado.
/// </summary>
/// <remarks>
/// <para>
/// Dice cuántos ítems tiene frente a los declarados, la distribución por tipo de preparación (la declarada junto a la
/// real, decisión del #382), cuántos ítems hay de cada nivel calórico, los grupos cubiertos y cada ítem con su clase,
/// su tipo de preparación, su nivel y su grupo.
/// </para>
/// <para>
/// No repite lo que ya dicen otras fuentes: si el menú cumple los criterios de equilibrio está en <c>reporte-5</c>, y
/// los nutrientes de cada ítem, en <c>ficha</c>. Son datos del catálogo y del menú, sin datos del paciente; la dieta no
/// se nombra (ver <see cref="ProveedorDeMenusAutomaticos"/>).
/// </para>
/// </remarks>
/// <param name="valoraciones">Repositorio de valoraciones.</param>
/// <param name="menus">Repositorio de menús.</param>
/// <param name="items">Repositorio de alimentos y platos.</param>
/// <param name="grupos">Nomenclador de grupos nutricionales, para su nombre.</param>
internal sealed class ProveedorDeMenu(
    IValoracionRepository valoraciones,
    IMenuRepository menus,
    IItemAlimentarioRepository items,
    INomencladorRepository<GrupoNutricional> grupos) : IProveedorDeContexto
{
    /// <summary>Nombre de la fuente.</summary>
    public const string NombreFuente = "menu";

    /// <inheritdoc />
    public string Fuente => NombreFuente;

    /// <inheritdoc />
    public async Task<ResultadoDeContexto?> ConstruirAsync(ContextoDeCaso caso, CancellationToken ct = default)
    {
        if (await ReporteDelCaso.CargarAsync(caso, valoraciones, menus, ct) is not { } reporte || reporte.Menu.Items.Count == 0)
        {
            return null;
        }

        var menu = reporte.Menu;
        var delMenu = await items.GetByIdsAsync(menu.Items.Select(i => i.ItemId).ToArray(), ct);
        if (delMenu.Count == 0)
        {
            return null;
        }

        var nombresDeGrupos = (await grupos.ListAsync(ct)).ToDictionary(g => g.Id, g => g.Nombre);
        var cifras = new Dictionary<string, double>(StringComparer.Ordinal);
        var total = delMenu.Count;

        var partes = new List<string>
        {
            $"Composición del menú valorado: {TextoDeBloque.Cantidad(total, "ítem", "ítems", "menu.items", cifras)} de "
            + $"{TextoDeBloque.Cantidad(menu.CantidadTotalAlimentos, "declarado", "declarados", "menu.declarados", cifras)}.",
            $"Por tipo de preparación: {Distribucion(menu, delMenu, cifras)}.",
            $"Por nivel calórico: {Niveles(delMenu, cifras)}.",
        };

        var cubiertos = menu.GruposNutricionales
            .Select(g => nombresDeGrupos.GetValueOrDefault(g.GrupoNutricionalId, "grupo sin nombre"))
            .Order(StringComparer.Ordinal)
            .ToList();
        if (cubiertos.Count > 0)
        {
            var texto = string.Join(", ", cubiertos);
            TextoDeBloque.NumerosDelTexto(texto, "menu.grupos", cifras);
            partes.Add($"Grupos cubiertos: {texto}.");
        }

        partes.Add($"Ítems: {string.Join("; ", Items(delMenu, nombresDeGrupos, cifras))}.");
        return ReporteDelCaso.Resultado(NombreFuente, partes, cifras);
    }

    /// <summary>
    /// «Plato fuerte: 50 % declarado, 2 de 4 ítems»: cada tipo declarado o con ítems, en el orden del nomenclador.
    /// </summary>
    private static string Distribucion(Menu menu, IReadOnlyList<ItemAlimentario> delMenu, Dictionary<string, double> cifras)
    {
        var declarada = menu.Distribuciones.ToDictionary(d => d.TipoPreparacionId, d => d.Proporcion);
        var tipos = TipoPreparacion.Todos
            .Where(t => declarada.ContainsKey(t.Id) || delMenu.Any(i => i.TipoPreparacionId == t.Id))
            .Select(t =>
            {
                var clave = $"menu.tipo.{t.Nombre}";
                var reales = delMenu.Count(i => i.TipoPreparacionId == t.Id);
                var texto = declarada.TryGetValue(t.Id, out var proporcion)
                    ? $"{TextoDeBloque.Numero((double)(proporcion * 100), 0, $"{clave}.declarado", cifras)} % declarado"
                    : "sin proporción declarada";
                cifras[$"{clave}.items"] = reales;
                return string.Create(CultureInfo.InvariantCulture, $"{t.Nombre}: {texto}, {reales} de {delMenu.Count} {(delMenu.Count == 1 ? "ítem" : "ítems")}");
            });
        return string.Join("; ", tipos);
    }

    /// <summary>«Bajo 1 ítem; Medio 2 ítems; Alto 0 ítems», con los tres niveles.</summary>
    private static string Niveles(IReadOnlyList<ItemAlimentario> delMenu, Dictionary<string, double> cifras)
        => string.Join("; ", NivelCalorico.Todos.Select(n =>
            $"{n.Nombre} {TextoDeBloque.Cantidad(delMenu.Count(i => i.NivelCaloricoId == n.Id), "ítem", "ítems", $"menu.nivel.{n.Nombre}", cifras)}"));

    /// <summary>
    /// Cada ítem, por tipo de preparación y después por nombre: «Arroz con pollo (plato, Plato fuerte, nivel Medio,
    /// grupo Cereales)».
    /// </summary>
    private static IEnumerable<string> Items(
        IReadOnlyList<ItemAlimentario> delMenu,
        Dictionary<Guid, string> nombresDeGrupos,
        Dictionary<string, double> cifras)
        => delMenu
            .OrderBy(i => OrdenDe(TipoPreparacion.Todos, t => t.Id == i.TipoPreparacionId))
            .ThenBy(i => i.Nombre, StringComparer.Ordinal)
            .Select((i, n) =>
            {
                var tipo = TipoPreparacion.Todos.FirstOrDefault(t => t.Id == i.TipoPreparacionId)?.Nombre ?? "tipo sin nombre";
                var nivel = NivelCalorico.Todos.FirstOrDefault(c => c.Id == i.NivelCaloricoId)?.Nombre ?? "sin nivel";
                var grupo = nombresDeGrupos.GetValueOrDefault(i.GrupoNutricionalId, "grupo sin nombre");
                var texto = $"{i.Nombre} ({(i is Plato ? "plato" : "alimento")}, {tipo}, nivel {nivel}, grupo {grupo})";
                TextoDeBloque.NumerosDelTexto(texto, $"menu.item.{n + 1}", cifras);
                return texto;
            });

    private static int OrdenDe<T>(IReadOnlyList<T> lista, Func<T, bool> criterio)
    {
        for (var i = 0; i < lista.Count; i++)
        {
            if (criterio(lista[i]))
            {
                return i;
            }
        }

        return int.MaxValue;
    }
}
