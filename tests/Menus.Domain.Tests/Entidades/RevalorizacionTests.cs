using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;

namespace Menus.Domain.Tests.Entidades;

public sealed class RevalorizacionTests
{
    [Fact]
    public void Constructor_ValidArgs_CreatesPendingRevalorizacion()
    {
        var id = Guid.NewGuid();
        var fecha = DateTime.UtcNow;
        var nutricionistaId = Guid.NewGuid();
        var valoracionRevisadaId = Guid.NewGuid();

        var revalorizacion = new Revalorizacion(id, fecha, nutricionistaId, valoracionRevisadaId);

        Assert.Equal(id, revalorizacion.Id);
        Assert.Equal(fecha, revalorizacion.FechaSolicitud);
        Assert.Equal(nutricionistaId, revalorizacion.NutricionistaId);
        Assert.Equal(valoracionRevisadaId, revalorizacion.ValoracionRevisadaId);
        Assert.Null(revalorizacion.ValoracionGeneradaId);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Constructor_FechaSolicitudNoUtc_ThrowsArgumentException(DateTimeKind kind)
    {
        var fecha = DateTime.SpecifyKind(DateTime.UtcNow, kind);

        Assert.Throws<DatoInvalidoException>(() =>
            new Revalorizacion(Guid.NewGuid(), fecha, Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void RegistrarValoracionGenerada_SetsGeneratedValoracion()
    {
        var revalorizacion = CrearRevalorizacion();
        var valoracionGeneradaId = Guid.NewGuid();

        revalorizacion.RegistrarValoracionGenerada(valoracionGeneradaId);

        Assert.Equal(valoracionGeneradaId, revalorizacion.ValoracionGeneradaId);
    }

    [Fact]
    public void RegistrarValoracionGenerada_WhenAlreadyCompleted_ThrowsInvalidOperationException()
    {
        var revalorizacion = CrearRevalorizacion();
        revalorizacion.RegistrarValoracionGenerada(Guid.NewGuid());

        Assert.Throws<ReglaDeNegocioException>(() => revalorizacion.RegistrarValoracionGenerada(Guid.NewGuid()));
    }

    [Fact]
    public void RegistrarValoracionGenerada_MismaValoracionQueLaRevisada_LanzaReglaDeNegocioException()
    {
        var valoracionRevisadaId = Guid.NewGuid();
        var revalorizacion = new Revalorizacion(
            Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), valoracionRevisadaId);

        var ex = Assert.Throws<ReglaDeNegocioException>(
            () => revalorizacion.RegistrarValoracionGenerada(valoracionRevisadaId));

        Assert.Contains("misma valoración", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Equality_SameId_ReturnsTrue()
    {
        var id = Guid.NewGuid();

        var primera = new Revalorizacion(id, DateTime.UtcNow, Guid.NewGuid(), Guid.NewGuid());
        var segunda = new Revalorizacion(id, DateTime.UtcNow.AddMinutes(1), Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(primera, segunda);
    }

    private static Revalorizacion CrearRevalorizacion() =>
        new(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), Guid.NewGuid());
}
