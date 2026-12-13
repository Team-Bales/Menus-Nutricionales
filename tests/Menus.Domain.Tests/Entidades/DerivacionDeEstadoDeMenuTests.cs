using Menus.Domain.Entidades;
using Xunit;

namespace Menus.Domain.Tests.Entidades;

/// <summary>Pruebas de la regla única que deriva el estado del menú (#548).</summary>
public sealed class DerivacionDeEstadoDeMenuTests
{
    [Fact]
    public void Sin_dictamen_el_menu_esta_pendiente()
    {
        Assert.Equal(EstadoDeMenu.Pendiente, DerivacionDeEstadoDeMenu.Derivar(null));
    }

    [Fact]
    public void Aprobado_es_final_y_rechazado_es_rechazado()
    {
        Assert.Equal(EstadoDeMenu.Final, DerivacionDeEstadoDeMenu.Derivar(true));
        Assert.Equal(EstadoDeMenu.Rechazado, DerivacionDeEstadoDeMenu.Derivar(false));
    }
}
