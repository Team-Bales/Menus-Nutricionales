using Menus.Application.Revalorizaciones.ListarNutricionistasElegibles;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Domain.Entidades;

namespace Menus.Application.Tests.Revalorizaciones;

/// <summary>
/// Pruebas de la lista de nutricionistas que el paciente puede elegir para su revalorización (#386): todos, con solo
/// su id y su nombre, ordenados por nombre.
/// </summary>
public sealed class ListarNutricionistasElegiblesTests
{
    private readonly BancoDeDietasFalso _banco = new();

    private ListarNutricionistasElegiblesHandler Listar() => new(_banco.NutricionistasRepo);

    [Fact]
    public async Task Lista_a_todos_los_nutricionistas_ordenados_por_nombre_sin_distinguir_mayusculas()
    {
        var conDietas = Agregar("beatriz Soto");
        conDietas.AutorizarDieta(Guid.NewGuid());
        Agregar("Álvaro Ruiz");
        Agregar("Carla Díaz");

        var lista = await Listar().HandleAsync(new ListarNutricionistasElegiblesQuery(), CancellationToken.None);

        // Cualquier nutricionista, con o sin dietas autorizadas (decisión del #386).
        Assert.Equal(["Álvaro Ruiz", "beatriz Soto", "Carla Díaz"], lista.Select(n => n.Nombre));
        Assert.Equal(conDietas.Id, lista[1].Id);
    }

    [Fact]
    public async Task Dos_nutricionistas_con_el_mismo_nombre_salen_siempre_en_el_mismo_orden()
    {
        var segundo = new Nutricionista(Guid.Parse("00000000-0000-0000-0000-000000000002"), "Ana Pérez", Guid.NewGuid());
        var primero = new Nutricionista(Guid.Parse("00000000-0000-0000-0000-000000000001"), "Ana Pérez", Guid.NewGuid());
        _banco.Nutricionistas.AddRange([segundo, primero]);

        var lista = await Listar().HandleAsync(new ListarNutricionistasElegiblesQuery(), CancellationToken.None);

        Assert.Equal([primero.Id, segundo.Id], lista.Select(n => n.Id));
    }

    [Fact]
    public async Task Sin_nutricionistas_la_lista_esta_vacia()
        => Assert.Empty(await Listar().HandleAsync(new ListarNutricionistasElegiblesQuery(), CancellationToken.None));

    [Fact]
    public void El_dto_solo_lleva_el_id_y_el_nombre()
    {
        // Ni las dietas autorizadas ni el cargo de jefe: son datos del personal que el paciente no necesita.
        var propiedades = typeof(NutricionistaElegibleDto).GetProperties().Select(p => p.Name).Order();

        Assert.Equal(["Id", "Nombre"], propiedades);
    }

    private Nutricionista Agregar(string nombre)
    {
        var nutricionista = new Nutricionista(Guid.NewGuid(), nombre, Guid.NewGuid());
        _banco.Nutricionistas.Add(nutricionista);
        return nutricionista;
    }
}
