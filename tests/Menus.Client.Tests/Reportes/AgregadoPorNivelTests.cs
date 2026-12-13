using Menus.Client.Reportes;

namespace Menus.Client.Tests.Reportes;

/// <summary>
/// Pruebas de <see cref="AgregadoPorNivel"/>: la tasa de aceptación de C4 agregada por nivel calórico y en el menú
/// completo, Σ aceptaciones ÷ Σ servicios con consumo (consulta 4, #472).
/// </summary>
public sealed class AgregadoPorNivelTests
{
    private static DesempenoItem Item(string nivel, long servicios, long aceptaciones)
        => new(Guid.NewGuid(), "Ítem", "Alimento", nivel, servicios, aceptaciones, servicios - aceptaciones,
            servicios == 0 ? null : (decimal)aceptaciones / servicios);

    [Fact]
    public void Suma_aceptaciones_y_servicios_de_cada_nivel_y_del_menu_completo()
    {
        IReadOnlyList<DesempenoItem> filas =
        [
            Item("Alto", 0, 0),
            Item("Bajo", 4, 3),
            Item("Medio", 5, 5),
            Item("Bajo", 2, 0),
        ];

        var agregado = AgregadoPorNivel.Calcular(filas);

        Assert.Equal(["Bajo", "Medio", "Alto", AgregadoPorNivel.MenuCompleto], agregado.Select(t => t.Nivel));
        Assert.Equal(new TasaDeNivel("Bajo", 6, 3, 0.5m), agregado[0]);
        Assert.Equal(new TasaDeNivel("Medio", 5, 5, 1m), agregado[1]);
        Assert.Equal(new TasaDeNivel("Alto", 0, 0, null), agregado[2]);
        Assert.Equal(new TasaDeNivel(AgregadoPorNivel.MenuCompleto, 11, 8, 8m / 11), agregado[3]);
    }

    [Fact]
    public void Un_nivel_sin_items_en_el_menu_aparece_sin_tasa()
    {
        var agregado = AgregadoPorNivel.Calcular([Item("Medio", 2, 1)]);

        Assert.Equal(new TasaDeNivel("Bajo", 0, 0, null), agregado[0]);
        Assert.Equal(new TasaDeNivel("Alto", 0, 0, null), agregado[2]);
    }

    [Fact]
    public void Sin_filas_el_menu_completo_no_tiene_tasa()
    {
        var agregado = AgregadoPorNivel.Calcular([]);

        Assert.Equal(new TasaDeNivel(AgregadoPorNivel.MenuCompleto, 0, 0, null), agregado[^1]);
    }

    [Fact]
    public void Un_nivel_desconocido_cuenta_en_el_menu_completo_y_va_antes_del_total()
    {
        var agregado = AgregadoPorNivel.Calcular([Item("Otro", 2, 2), Item("Bajo", 2, 0)]);

        Assert.Equal(["Bajo", "Medio", "Alto", "Otro", AgregadoPorNivel.MenuCompleto], agregado.Select(t => t.Nivel));
        Assert.Equal(new TasaDeNivel(AgregadoPorNivel.MenuCompleto, 4, 2, 0.5m), agregado[^1]);
    }
}
