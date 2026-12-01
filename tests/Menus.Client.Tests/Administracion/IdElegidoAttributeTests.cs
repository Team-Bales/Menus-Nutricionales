using Menus.Client.Administracion;

namespace Menus.Client.Tests.Administracion;

/// <summary>Pruebas de <see cref="IdElegidoAttribute"/>: un selector con un valor elegido (#389).</summary>
public sealed class IdElegidoAttributeTests
{
    private readonly IdElegidoAttribute _atributo = new();

    [Fact]
    public void Un_identificador_elegido_es_valido()
        => Assert.True(_atributo.IsValid(Guid.NewGuid()));

    [Fact]
    public void Sin_elegir_no_es_valido()
        => Assert.False(_atributo.IsValid(Guid.Empty));

    [Theory]
    [InlineData(null)]
    [InlineData("3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    [InlineData(1)]
    public void Un_valor_que_no_es_un_identificador_no_es_valido(object? valor)
        => Assert.False(_atributo.IsValid(valor));
}
