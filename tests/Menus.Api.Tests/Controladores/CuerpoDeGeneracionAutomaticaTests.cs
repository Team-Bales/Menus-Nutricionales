using System.Text.Json;
using System.Text.Json.Serialization;
using Menus.Api.Controladores;
using Menus.Application.GeneracionDeMenus;

namespace Menus.Api.Tests.Controladores;

/// <summary>Contrato JSON de la estrategia de generación (#540): el cliente envía su nombre en texto.</summary>
public sealed class CuerpoDeGeneracionAutomaticaTests
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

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

    /// <summary>
    /// Un entero fuera de rango en <c>estrategia</c> no debe aceptarse: si se aceptara, llegaría como un valor de
    /// enum indefinido, <see cref="EstrategiasDeGeneracion.Obtener"/> lanzaría <see cref="ArgumentOutOfRangeException"/>
    /// y la API respondería 500 en vez de 400 (hallazgo MEDIO de la revisión de #563).
    /// </summary>
    [Fact]
    public void Estrategia_entera_fuera_de_rango_no_se_acepta()
    {
        var json = """{"cantidadTotalAlimentos":10,"distribucion":[],"gruposNutricionalesIds":[],"estrategia":99}""";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CuerpoDeGeneracionAutomatica>(json, Opciones));
    }
}
