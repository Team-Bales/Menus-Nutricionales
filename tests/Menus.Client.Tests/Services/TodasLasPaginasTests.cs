using Menus.Client.Catalogo;
using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>Pruebas de <see cref="TodasLasPaginas"/>: junta un listado paginado sin cortarlo en 100 (#472).</summary>
public sealed class TodasLasPaginasTests
{
    private static Func<int, int, Task<Pagina<int>>> Listado(int total, List<(int Page, int Size)> pedidas)
        => (page, size) =>
        {
            pedidas.Add((page, size));
            IReadOnlyList<int> datos = [.. Enumerable.Range(0, total).Skip((page - 1) * size).Take(size)];
            return Task.FromResult(new Pagina<int>(datos, total, page, size));
        };

    [Fact]
    public async Task Junta_todas_las_paginas_de_a_cien_en_orden()
    {
        var pedidas = new List<(int Page, int Size)>();

        var todos = await TodasLasPaginas.JuntarAsync(Listado(250, pedidas));

        Assert.Equal(Enumerable.Range(0, 250), todos);
        Assert.Equal([(1, 100), (2, 100), (3, 100)], pedidas);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    public async Task Con_una_sola_pagina_pide_solo_la_primera(int total)
    {
        var pedidas = new List<(int Page, int Size)>();

        var todos = await TodasLasPaginas.JuntarAsync(Listado(total, pedidas));

        Assert.Equal(total, todos.Count);
        Assert.Equal([(1, 100)], pedidas);
    }

    [Fact]
    public async Task Con_ciento_uno_pide_dos_paginas()
    {
        var pedidas = new List<(int Page, int Size)>();

        var todos = await TodasLasPaginas.JuntarAsync(Listado(101, pedidas));

        Assert.Equal(101, todos.Count);
        Assert.Equal(2, pedidas.Count);
    }
}
