using Menus.Client.Catalogo;

namespace Menus.Client.Services;

/// <summary>
/// Junta todas las páginas de un listado de la API, que no entrega más de 100 elementos por página: así un selector
/// no se corta en los 100 primeros (#472).
/// </summary>
public static class TodasLasPaginas
{
    /// <summary>Tamaño de página que se pide: el máximo que acepta la API.</summary>
    public const int Tamano = 100;

    /// <summary>
    /// Pide la primera página y, según el total que declara, las siguientes, y devuelve los elementos en orden.
    /// </summary>
    /// <typeparam name="T">Tipo de los elementos del listado.</typeparam>
    /// <param name="pedirPagina">Pide una página: recibe el número (desde 1) y el tamaño.</param>
    public static async Task<IReadOnlyList<T>> JuntarAsync<T>(Func<int, int, Task<Pagina<T>>> pedirPagina)
    {
        var primera = await pedirPagina(1, Tamano);
        var todos = primera.Data.ToList();
        var paginas = (int)Math.Ceiling(primera.Total / (double)Tamano);

        for (var pagina = 2; pagina <= paginas; pagina++)
        {
            todos.AddRange((await pedirPagina(pagina, Tamano)).Data);
        }

        return todos;
    }
}
