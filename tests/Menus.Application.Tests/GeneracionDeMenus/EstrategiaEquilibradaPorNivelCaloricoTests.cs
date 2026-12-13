using Menus.Application.GeneracionDeMenus;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;
using Menus.Domain.ValueObjects;

namespace Menus.Application.Tests.GeneracionDeMenus;

/// <summary>Pruebas de la estrategia equilibrada por nivel calórico (#540) y de que ambas respetan los mismos parámetros.</summary>
public sealed class EstrategiaEquilibradaPorNivelCaloricoTests
{
    private static readonly Guid GrupoCereales = Guid.NewGuid();
    private static readonly Guid GrupoProteinas = Guid.NewGuid();
    private static readonly Guid Descriptor = Guid.NewGuid();

    private readonly EstrategiaEquilibradaPorNivelCalorico _equilibrada = new();

    private static ItemAlimentario Nuevo(Guid grupoId, Guid tipoId, Guid nivelId)
        => new Alimento(Guid.NewGuid(), $"Item {Guid.NewGuid():N}", grupoId, tipoId, nivelId, Descriptor);

    [Theory]
    [InlineData(EstrategiaDeGeneracion.Aleatoria)]
    [InlineData(EstrategiaDeGeneracion.EquilibradaPorNivelCalorico)]
    public void Ambas_estrategias_respetan_la_distribucion_la_cantidad_y_no_repiten_items(EstrategiaDeGeneracion tipo)
    {
        var estrategia = new EstrategiasDeGeneracion(new EstrategiaGeneracionAleatoria(), new EstrategiaEquilibradaPorNivelCalorico())
            .Obtener(tipo);
        IReadOnlyList<ItemAlimentario> disponibles =
        [
            .. Enumerable.Range(0, 6).Select(_ => Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, NivelCalorico.Bajo.Id)),
            .. Enumerable.Range(0, 6).Select(_ => Nuevo(GrupoProteinas, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Alto.Id)),
        ];
        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas(
            [(TipoPreparacion.Entrante.Id, 0.5m), (TipoPreparacion.PlatoFuerte.Id, 0.5m)]);

        var seleccionados = estrategia.SeleccionarItems(
            disponibles, distribucion, CoberturaGruposNutricionales.Crear([GrupoCereales]), CantidadTotalAlimentos.Crear(6));

        Assert.Equal(6, seleccionados.Count);
        Assert.Equal(6, seleccionados.Distinct().Count());
        Assert.Equal(3, seleccionados.Count(id => disponibles.Single(i => i.Id == id).TipoPreparacionId == TipoPreparacion.Entrante.Id));
    }

    [Fact]
    public void Con_un_item_por_nivel_elige_uno_de_cada_nivel()
    {
        IReadOnlyList<ItemAlimentario> disponibles =
        [
            Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, NivelCalorico.Bajo.Id),
            Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, NivelCalorico.Bajo.Id),
            Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, NivelCalorico.Medio.Id),
            Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, NivelCalorico.Medio.Id),
            Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, NivelCalorico.Alto.Id),
            Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, NivelCalorico.Alto.Id),
        ];
        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas([(TipoPreparacion.Entrante.Id, 1m)]);

        var seleccionados = _equilibrada.SeleccionarItems(
            disponibles, distribucion, CoberturaGruposNutricionales.Crear([GrupoCereales]), CantidadTotalAlimentos.Crear(3));

        var niveles = seleccionados.Select(id => disponibles.Single(i => i.Id == id).NivelCaloricoId).ToList();
        Assert.Equal(3, niveles.Distinct().Count());
    }

    [Fact]
    public void Reparte_de_forma_pareja_entre_niveles_aunque_no_sean_multiplos_de_la_cantidad()
    {
        var disponibles = new List<ItemAlimentario>();
        foreach (var nivel in NivelCalorico.Todos)
        {
            disponibles.AddRange(Enumerable.Range(0, 4).Select(_ => Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, nivel.Id)));
        }
        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas([(TipoPreparacion.Entrante.Id, 1m)]);

        var seleccionados = _equilibrada.SeleccionarItems(
            disponibles, distribucion, CoberturaGruposNutricionales.Crear([GrupoCereales]), CantidadTotalAlimentos.Crear(4));

        var porNivel = seleccionados
            .GroupBy(id => disponibles.Single(i => i.Id == id).NivelCaloricoId)
            .Select(g => g.Count())
            .ToList();
        Assert.Equal(3, porNivel.Count);
        Assert.True(porNivel.Max() - porNivel.Min() <= 1);
    }

    [Fact]
    public void Prioriza_items_de_los_grupos_que_cubre_el_menu()
    {
        var delGrupoCubierto = Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, NivelCalorico.Alto.Id);
        IReadOnlyList<ItemAlimentario> disponibles =
        [
            delGrupoCubierto,
            .. Enumerable.Range(0, 5).Select(_ => Nuevo(GrupoProteinas, TipoPreparacion.Entrante.Id, NivelCalorico.Bajo.Id)),
        ];
        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas([(TipoPreparacion.Entrante.Id, 1m)]);

        var seleccionados = _equilibrada.SeleccionarItems(
            disponibles, distribucion, CoberturaGruposNutricionales.Crear([GrupoCereales]), CantidadTotalAlimentos.Crear(1));

        Assert.Equal([delGrupoCubierto.Id], seleccionados);
    }

    [Fact]
    public void Sin_suficientes_items_del_tipo_lanza_regla_de_negocio()
    {
        IReadOnlyList<ItemAlimentario> disponibles = [Nuevo(GrupoCereales, TipoPreparacion.Entrante.Id, NivelCalorico.Bajo.Id)];
        var distribucion = DistribucionTiposPreparacion.CrearDesdeTuplas([(TipoPreparacion.Entrante.Id, 1m)]);

        Assert.Throws<ReglaDeNegocioException>(() => _equilibrada.SeleccionarItems(
            disponibles, distribucion, CoberturaGruposNutricionales.Crear([GrupoCereales]), CantidadTotalAlimentos.Crear(3)));
    }
}
