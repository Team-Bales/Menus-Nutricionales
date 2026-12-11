using System.Text.Json;
using Menus.Api.Controladores;
using Menus.Application.GeneracionDeMenus;

namespace Menus.Api.Tests.Controladores;

/// <summary>Contrato JSON de la estrategia de generación (#540): el cliente envía su nombre en texto.</summary>
public sealed class CuerpoDeGeneracionAutomaticaTests
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData("EquilibradaPorNivelCalorico", EstrategiaDeGeneracion.EquilibradaPorNivelCalorico)]
    [InlineData("Aleatoria", EstrategiaDeGeneracion.Aleatoria)]
    public void Lee_la_estrategia_como_texto(string texto, EstrategiaDeGeneracion esperada)
    {
        var json = $$"""{"cantidadTotalAlimentos":10,"distribucion":[],"gruposNutricionalesIds":[],"estrategia":"{{texto}}"}""";

        var cuerpo = JsonSerializer.Deserialize<CuerpoDeGeneracionAutomatica>(json, Opciones);

        Assert.Equal(esperada, cuerpo!.Estrategia);
    }

    [Fact]
    public void Sin_estrategia_usa_la_aleatoria()
    {
        var json = """{"cantidadTotalAlimentos":10,"distribucion":[],"gruposNutricionalesIds":[]}""";

        var cuerpo = JsonSerializer.Deserialize<CuerpoDeGeneracionAutomatica>(json, Opciones);

        Assert.Equal(EstrategiaDeGeneracion.Aleatoria, cuerpo!.Estrategia);
    }
}
