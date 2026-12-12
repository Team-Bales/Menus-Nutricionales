using Bunit;
using Menus.Client.Inicio;

namespace Menus.Client.Tests.Inicio;

/// <summary>Pruebas del almacén de pendientes vistos, que usa <c>localStorage</c> (#512).</summary>
public sealed class AlmacenDeVistosTests : BunitContext
{
    private AlmacenDeVistos Crear() => new(JSInterop.JSRuntime);

    [Fact]
    public async Task Lee_las_claves_guardadas()
    {
        JSInterop.Setup<string?>("localStorage.getItem", "pendientes-vistos:u1").SetResult("""["a:1","b:2"]""");

        var vistos = await Crear().LeerAsync("u1");

        Assert.Equal(["a:1", "b:2"], vistos.Order());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no es json")]
    [InlineData("null")]
    [InlineData("{\"a\":1}")]
    public async Task Sin_datos_o_con_datos_ilegibles_no_hay_vistos(string? guardado)
    {
        JSInterop.Setup<string?>("localStorage.getItem", "pendientes-vistos:u1").SetResult(guardado);

        var vistos = await Crear().LeerAsync("u1");

        Assert.Empty(vistos);
    }

    [Fact]
    public async Task Guarda_las_claves_como_json_en_localstorage()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        await Crear().GuardarAsync("u1", ["a:1", "b:2"]);

        var invocacion = Assert.Single(JSInterop.Invocations["localStorage.setItem"]);
        Assert.Equal("pendientes-vistos:u1", invocacion.Arguments[0]);
        Assert.Equal("""["a:1","b:2"]""", invocacion.Arguments[1]);
    }
}
