using Menus.Client.Services;

namespace Menus.Client.Tests.Services;

/// <summary>
/// Pruebas de la división de <c>ICatalogoApi</c> por recurso (issue #529): cada contrato tiene su implementación, el
/// contrato único desapareció y ninguna operación se perdió en el camino.
/// </summary>
public sealed class ContratosDelCatalogoTests
{
    private static readonly Type[] Contratos =
    [
        typeof(INomencladoresApi),
        typeof(IDietasApi),
        typeof(IRestriccionesApi),
        typeof(IAlimentosApi),
        typeof(IPlatosApi),
        typeof(IFichasNutricionalesApi),
    ];

    [Theory]
    [InlineData(typeof(INomencladoresApi), typeof(NomencladoresApi))]
    [InlineData(typeof(IDietasApi), typeof(DietasApi))]
    [InlineData(typeof(IRestriccionesApi), typeof(RestriccionesApi))]
    [InlineData(typeof(IAlimentosApi), typeof(AlimentosApi))]
    [InlineData(typeof(IPlatosApi), typeof(PlatosApi))]
    [InlineData(typeof(IFichasNutricionalesApi), typeof(FichasNutricionalesApi))]
    public void Cada_recurso_tiene_su_implementacion_concreta(Type contrato, Type implementacion)
    {
        Assert.True(implementacion.IsClass && !implementacion.IsAbstract, $"{implementacion.Name} debe ser una clase concreta.");
        Assert.True(contrato.IsAssignableFrom(implementacion), $"{implementacion.Name} debe implementar {contrato.Name}.");
    }

    [Fact]
    public void ICatalogoApi_ya_no_existe_en_el_cliente()
    {
        var tipo = typeof(NomencladoresApi).Assembly.GetType("Menus.Client.Services.ICatalogoApi");

        Assert.Null(tipo);
    }

    [Fact]
    public void Entre_los_recursos_estan_las_39_operaciones_del_catalogo_original()
    {
        var operaciones = Contratos.Sum(c => c.GetMethods().Length);

        Assert.Equal(39, operaciones);
    }
}
