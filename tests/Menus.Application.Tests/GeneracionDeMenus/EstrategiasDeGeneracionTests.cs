using Menus.Application.GeneracionDeMenus;

namespace Menus.Application.Tests.GeneracionDeMenus;

/// <summary>Pruebas del selector de estrategia de generación (#540).</summary>
public sealed class EstrategiasDeGeneracionTests
{
    private readonly EstrategiaGeneracionAleatoria _aleatoria = new();
    private readonly EstrategiaEquilibradaPorNivelCalorico _equilibrada = new();

    [Fact]
    public void Cada_tipo_devuelve_su_estrategia()
    {
        var selector = new EstrategiasDeGeneracion(_aleatoria, _equilibrada);

        Assert.Same(_aleatoria, selector.Obtener(EstrategiaDeGeneracion.Aleatoria));
        Assert.Same(_equilibrada, selector.Obtener(EstrategiaDeGeneracion.EquilibradaPorNivelCalorico));
    }

    [Fact]
    public void Un_valor_desconocido_lanza_argumento_fuera_de_rango()
    {
        var selector = new EstrategiasDeGeneracion(_aleatoria, _equilibrada);

        Assert.Throws<ArgumentOutOfRangeException>(() => selector.Obtener((EstrategiaDeGeneracion)99));
    }
}
