using System.Globalization;
using Menus.Application.GeneracionDeMenus;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;
using Menus.Domain.ValueObjects;

namespace Menus.Application.Tests.GeneracionDeMenus;

/// <summary>Pruebas de <see cref="EstrategiaGeneracionAleatoria"/> (#98).</summary>
public sealed class EstrategiaGeneracionAleatoriaTests
{
    private static readonly Guid GrupoCereales = Guid.NewGuid();
    private static readonly Guid GrupoProteinas = Guid.NewGuid();
    private static readonly Guid Descriptor = Guid.NewGuid();

    private readonly EstrategiaGeneracionAleatoria _estrategia = new();

    private static Alimento NuevoAlimento(Guid grupoId, Guid tipoId)
        => new(Guid.NewGuid(), $"Item {Guid.NewGuid():N}", grupoId, tipoId, NivelCalorico.Medio.Id, Descriptor);

    [Fact]
    public void Selecciona_la_cantidad_total_pedida_respetando_la_proporcion_por_tipo()
    {
        var entrantes = Enumerable.Range(0, 10).Select(_ => NuevoAlimento(GrupoCereales, TipoPreparacion.Entrante.Id)).ToList();
        var platosFuertes = Enumerable.Range(0, 10).Select(_ => NuevoAlimento(GrupoCereales, TipoPreparacion.PlatoFuerte.Id)).ToList();
        IReadOnlyList<ItemAlimentario> disponibles = [.. entrantes, .. platosFuertes];

        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas(
            [(TipoPreparacion.Entrante.Id, 0.3m), (TipoPreparacion.PlatoFuerte.Id, 0.7m)]);
        var cobertura = CoberturaGruposNutricionales.Crear([GrupoCereales]);
        var cantidad = CantidadTotalAlimentos.Crear(10);

        var seleccionados = _estrategia.SeleccionarItems(disponibles, distribucion, cobertura, cantidad);

        Assert.Equal(10, seleccionados.Count);
        Assert.Equal(10, seleccionados.Distinct().Count());
        Assert.True(seleccionados.All(id => disponibles.Any(i => i.Id == id)));

        var deEntrante = seleccionados.Count(id => entrantes.Any(i => i.Id == id));
        var dePlatoFuerte = seleccionados.Count(id => platosFuertes.Any(i => i.Id == id));
        Assert.Equal(3, deEntrante);
        Assert.Equal(7, dePlatoFuerte);
    }

    [Fact]
    public void Prioriza_items_de_los_grupos_que_cubre_el_menu()
    {
        var delGrupoCubierto = NuevoAlimento(GrupoCereales, TipoPreparacion.Entrante.Id);
        var deOtroGrupo = Enumerable.Range(0, 5).Select(_ => NuevoAlimento(GrupoProteinas, TipoPreparacion.Entrante.Id)).ToList();
        IReadOnlyList<ItemAlimentario> disponibles = [delGrupoCubierto, .. deOtroGrupo];

        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas([(TipoPreparacion.Entrante.Id, 1m)]);
        var cobertura = CoberturaGruposNutricionales.Crear([GrupoCereales]);
        var cantidad = CantidadTotalAlimentos.Crear(1);

        var seleccionados = _estrategia.SeleccionarItems(disponibles, distribucion, cobertura, cantidad);

        Assert.Equal([delGrupoCubierto.Id], seleccionados);
    }

    [Fact]
    public void Selecciona_items_de_todos_los_grupos_a_cubrir_cuando_hay_suficientes()
    {
        var deCereales = NuevoAlimento(GrupoCereales, TipoPreparacion.Entrante.Id);
        var deProteinas = NuevoAlimento(GrupoProteinas, TipoPreparacion.Entrante.Id);
        var deOtroGrupo = Enumerable.Range(0, 5).Select(_ => NuevoAlimento(Guid.NewGuid(), TipoPreparacion.Entrante.Id)).ToList();
        IReadOnlyList<ItemAlimentario> disponibles = [deCereales, deProteinas, .. deOtroGrupo];

        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas([(TipoPreparacion.Entrante.Id, 1m)]);
        var cobertura = CoberturaGruposNutricionales.Crear([GrupoCereales, GrupoProteinas]);
        var cantidad = CantidadTotalAlimentos.Crear(2);

        var seleccionados = _estrategia.SeleccionarItems(disponibles, distribucion, cobertura, cantidad);

        Assert.Equal(2, seleccionados.Count);
        Assert.Contains(deCereales.Id, seleccionados);
        Assert.Contains(deProteinas.Id, seleccionados);
    }

    [Fact]
    public void No_repite_items_entre_los_seleccionados()
    {
        IReadOnlyList<ItemAlimentario> disponibles =
            [NuevoAlimento(GrupoCereales, TipoPreparacion.Entrante.Id), NuevoAlimento(GrupoCereales, TipoPreparacion.Entrante.Id)];

        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas([(TipoPreparacion.Entrante.Id, 1m)]);
        var cobertura = CoberturaGruposNutricionales.Crear([GrupoCereales]);
        var cantidad = CantidadTotalAlimentos.Crear(2);

        var seleccionados = _estrategia.SeleccionarItems(disponibles, distribucion, cobertura, cantidad);

        Assert.Equal(2, seleccionados.Distinct().Count());
    }

    [Fact]
    public void Lanza_ReglaDeNegocio_si_no_hay_suficientes_items_compatibles_de_un_tipo()
    {
        IReadOnlyList<ItemAlimentario> disponibles = [NuevoAlimento(GrupoCereales, TipoPreparacion.Entrante.Id)];

        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas([(TipoPreparacion.Entrante.Id, 1m)]);
        var cobertura = CoberturaGruposNutricionales.Crear([GrupoCereales]);
        var cantidad = CantidadTotalAlimentos.Crear(5);

        Assert.Throws<ReglaDeNegocioException>(
            () => _estrategia.SeleccionarItems(disponibles, distribucion, cobertura, cantidad));
    }

    [Fact]
    public void La_cantidad_por_tipo_se_redondea_pero_el_total_siempre_coincide()
    {
        var entrantes = Enumerable.Range(0, 10).Select(_ => NuevoAlimento(GrupoCereales, TipoPreparacion.Entrante.Id)).ToList();
        var platosFuertes = Enumerable.Range(0, 10).Select(_ => NuevoAlimento(GrupoCereales, TipoPreparacion.PlatoFuerte.Id)).ToList();
        var postres = Enumerable.Range(0, 10).Select(_ => NuevoAlimento(GrupoCereales, TipoPreparacion.Postre.Id)).ToList();
        IReadOnlyList<ItemAlimentario> disponibles = [.. entrantes, .. platosFuertes, .. postres];

        // Un tercio para cada uno: redondear ingenuamente perdería o sobraría un ítem.
        var tercio = 1m / 3m;
        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas(
            [(TipoPreparacion.Entrante.Id, tercio), (TipoPreparacion.PlatoFuerte.Id, tercio), (TipoPreparacion.Postre.Id, 1m - (2 * tercio))]);
        var cobertura = CoberturaGruposNutricionales.Crear([GrupoCereales]);
        var cantidad = CantidadTotalAlimentos.Crear(10);

        var seleccionados = _estrategia.SeleccionarItems(disponibles, distribucion, cobertura, cantidad);

        Assert.Equal(10, seleccionados.Count);
    }

    // #423: RS-08 admite que las proporciones sumen entre 0,999 y 1,001 (sin llegar). Sin normalizarlas, el reparto
    // por resto mayor fallaba con totales grandes: con una suma menor que 1 faltaban más puestos que tipos (500) y con
    // una mayor sobraban ítems. El tope de 50 de CantidadTotalAlimentos lo vuelve inalcanzable desde la API, pero el
    // reparto no depende de él.
    [Theory]
    [InlineData(3000, "0.4995", "0.4996", 1500, 1500)]
    [InlineData(3000, "0.5", "0.5009", 1499, 1501)]
    public void El_reparto_suma_exactamente_el_total_aunque_las_proporciones_no_sumen_1(
        int total, string primera, string segunda, int esperadaPrimera, int esperadaSegunda)
    {
        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas(
            [(TipoPreparacion.Entrante.Id, decimal.Parse(primera, CultureInfo.InvariantCulture)),
             (TipoPreparacion.PlatoFuerte.Id, decimal.Parse(segunda, CultureInfo.InvariantCulture))]);

        var reparto = EstrategiaGeneracionAleatoria.RepartirPorTipo(distribucion, total);

        Assert.Equal(total, reparto.Sum(r => r.Cantidad));
        Assert.Equal([esperadaPrimera, esperadaSegunda], reparto.Select(r => r.Cantidad));
    }

    public static TheoryData<int, decimal[]> RepartosEnElBordeDeLaTolerancia()
    {
        decimal[][] distribuciones =
        [
            [0.4995m, 0.4996m],
            [0.5m, 0.5009m],
            [0.333m, 0.333m, 0.3331m],
            [0.3337m, 0.3336m, 0.3336m],
            [0.2497m, 0.2498m, 0.2498m, 0.2498m],
            [0.2502m, 0.2502m, 0.2502m, 0.2503m],
            [0.1m, 0.2m, 0.3m, 0.4m],
            [0.999m, 0.0009m],
        ];
        var datos = new TheoryData<int, decimal[]>();
        foreach (var total in new[] { 1, 2, 3, 7, 10, 33, 50, 999, 1001, 3000, 100_000 })
        {
            foreach (var proporciones in distribuciones)
            {
                datos.Add(total, proporciones);
            }
        }

        return datos;
    }

    [Theory]
    [MemberData(nameof(RepartosEnElBordeDeLaTolerancia))]
    public void El_reparto_suma_el_total_y_cada_tipo_queda_a_menos_de_uno_de_su_cuota(int total, decimal[] proporciones)
    {
        TipoPreparacion[] tipos = [TipoPreparacion.Entrante, TipoPreparacion.PlatoFuerte, TipoPreparacion.Postre, TipoPreparacion.Bebida];
        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas(
            [.. proporciones.Select((p, i) => (tipos[i].Id, p))]);
        var suma = proporciones.Sum();

        var reparto = EstrategiaGeneracionAleatoria.RepartirPorTipo(distribucion, total);

        Assert.Equal(total, reparto.Sum(r => r.Cantidad));
        foreach (var (tipoId, cantidad) in reparto)
        {
            var cuota = proporciones[Array.FindIndex(tipos, t => t.Id == tipoId)] / suma * total;
            Assert.True(Math.Abs(cantidad - cuota) < 1m, $"{tipoId}: {cantidad} frente a la cuota {cuota}");
        }
    }

    [Fact]
    public void Con_el_tope_de_50_y_proporciones_en_el_borde_selecciona_exactamente_la_cantidad_pedida()
    {
        var entrantes = Enumerable.Range(0, 30).Select(_ => NuevoAlimento(GrupoCereales, TipoPreparacion.Entrante.Id)).ToList();
        var platosFuertes = Enumerable.Range(0, 30).Select(_ => NuevoAlimento(GrupoCereales, TipoPreparacion.PlatoFuerte.Id)).ToList();
        IReadOnlyList<ItemAlimentario> disponibles = [.. entrantes, .. platosFuertes];

        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas(
            [(TipoPreparacion.Entrante.Id, 0.4995m), (TipoPreparacion.PlatoFuerte.Id, 0.4996m)]);
        var cobertura = CoberturaGruposNutricionales.Crear([GrupoCereales]);

        var seleccionados = _estrategia.SeleccionarItems(disponibles, distribucion, cobertura, CantidadTotalAlimentos.Crear(50));

        Assert.Equal(50, seleccionados.Count);
        Assert.Equal(50, seleccionados.Distinct().Count());
    }
}
