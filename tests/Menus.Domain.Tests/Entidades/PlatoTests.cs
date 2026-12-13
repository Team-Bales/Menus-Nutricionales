using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;

namespace Menus.Domain.Tests.Entidades;

public sealed class PlatoTests
{
    private readonly Guid _grupoId = Guid.NewGuid();
    private readonly Guid _nutricionistaId = Guid.NewGuid();
    private readonly Guid _alimentoId1 = Guid.NewGuid();
    private readonly Guid _alimentoId2 = Guid.NewGuid();

    [Fact]
    public void Constructor_ValidArgs_SetsProperties()
    {
        var id = Guid.NewGuid();

        var plato = new Plato(id, "Ensalada César", _grupoId, TipoPreparacion.Entrante.Id, NivelCalorico.Medio.Id, _nutricionistaId);

        Assert.Equal(id, plato.Id);
        Assert.Equal("Ensalada César", plato.Nombre);
        Assert.Equal(_grupoId, plato.GrupoNutricionalId);
        Assert.Equal(TipoPreparacion.Entrante.Id, plato.TipoPreparacionId);
        Assert.Equal(NivelCalorico.Medio.Id, plato.NivelCaloricoId);
        Assert.Equal(_nutricionistaId, plato.NutricionistaId);
        Assert.Empty(plato.Ingredientes);
        Assert.IsAssignableFrom<ItemAlimentario>(plato);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_NombreVacio_LanzaDatoInvalidoException(string nombre)
    {
        Assert.Throws<DatoInvalidoException>(() => new Plato(Guid.NewGuid(), nombre, _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Alto.Id, _nutricionistaId));
    }

    [Theory]
    [InlineData("  Ensalada   César  ", "Ensalada César")]
    [InlineData("Ensalada\tCésar\n", "Ensalada César")]
    public void Constructor_Normaliza_ElNombre_Sin_Espacios_Sobrantes(string nombre, string esperado)
    {
        var plato = new Plato(Guid.NewGuid(), nombre, _grupoId, TipoPreparacion.Entrante.Id, NivelCalorico.Medio.Id, _nutricionistaId);

        Assert.Equal(esperado, plato.Nombre);
    }

    [Fact]
    public void Constructor_TipoPreparacionFueraDelCatalogo_LanzaDatoInvalidoException()
    {
        Assert.Throws<DatoInvalidoException>(() => new Plato(Guid.NewGuid(), "Nombre", _grupoId, Guid.NewGuid(), NivelCalorico.Alto.Id, _nutricionistaId));
    }

    [Fact]
    public void Constructor_NivelCaloricoFueraDelCatalogo_LanzaDatoInvalidoException()
    {
        Assert.Throws<DatoInvalidoException>(() => new Plato(Guid.NewGuid(), "Nombre", _grupoId, TipoPreparacion.PlatoFuerte.Id, Guid.NewGuid(), _nutricionistaId));
    }

    [Fact]
    public void AgregarIngrediente_ValidArgs_AgregaYRetornaIngrediente()
    {
        var plato = new Plato(Guid.NewGuid(), "Plato Test", _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, _nutricionistaId);

        var ingrediente = plato.AgregarIngrediente(_alimentoId1, 150m);

        Assert.Single(plato.Ingredientes);
        Assert.Equal(plato.Id, ingrediente.PlatoId);
        Assert.Equal(_alimentoId1, ingrediente.AlimentoId);
        Assert.Equal(150m, ingrediente.Cantidad);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-0.5)]
    public void AgregarIngrediente_CantidadNoPositiva_LanzaDatoInvalidoException(decimal cantidad)
    {
        var plato = new Plato(Guid.NewGuid(), "Plato Test", _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, _nutricionistaId);

        Assert.Throws<DatoInvalidoException>(() => plato.AgregarIngrediente(_alimentoId1, cantidad));
    }

    [Fact]
    public void AgregarIngrediente_ElPropioPlato_LanzaReglaDeNegocioException()
    {
        // RS-12: la composición tiene un solo nivel; un plato no es ingrediente de sí mismo.
        var plato = new Plato(Guid.NewGuid(), "Plato Test", _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, _nutricionistaId);

        Assert.Throws<ReglaDeNegocioException>(() => plato.AgregarIngrediente(plato.Id, 100m));
        Assert.Empty(plato.Ingredientes);
    }

    [Fact]
    public void Equality_AlimentoYPlatoConElMismoId_NoSonIguales()
    {
        // Son subclases distintas de ItemAlimentario; en la base no pueden compartir el identificador.
        var id = Guid.NewGuid();

        var plato = new Plato(id, "Plato Test", _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, _nutricionistaId);
        var alimento = new Alimento(id, "Alimento Test", _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, _nutricionistaId);

        Assert.False(plato.Equals(alimento));
    }

    [Fact]
    public void AgregarIngrediente_AlimentoDuplicado_LanzaReglaDeNegocioException()
    {
        var plato = new Plato(Guid.NewGuid(), "Plato Test", _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, _nutricionistaId);

        plato.AgregarIngrediente(_alimentoId1, 100m);

        Assert.Throws<ReglaDeNegocioException>(() => plato.AgregarIngrediente(_alimentoId1, 200m));
    }

    [Fact]
    public void AgregarIngrediente_MultiplesIngredientes_TodosPresentes()
    {
        var plato = new Plato(Guid.NewGuid(), "Plato Test", _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, _nutricionistaId);

        plato.AgregarIngrediente(_alimentoId1, 100m);
        plato.AgregarIngrediente(_alimentoId2, 200m);

        Assert.Equal(2, plato.Ingredientes.Count);
        Assert.Contains(plato.Ingredientes, i => i.AlimentoId == _alimentoId1 && i.Cantidad == 100m);
        Assert.Contains(plato.Ingredientes, i => i.AlimentoId == _alimentoId2 && i.Cantidad == 200m);
    }

    [Fact]
    public void Ingredientes_ReturnsReadOnlyCollection_NoPermiteModificacionExterna()
    {
        var plato = new Plato(Guid.NewGuid(), "Plato Test", _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, _nutricionistaId);

        var collection = plato.Ingredientes;

        Assert.IsAssignableFrom<IReadOnlyCollection<PlatoIngrediente>>(collection);
        Assert.NotSame(plato.Ingredientes, collection); // nueva instancia cada acceso (AsReadOnly crea wrapper)
    }

    [Fact]
    public void QuitarIngrediente_ConVariosIngredientes_LoQuita()
    {
        var plato = new Plato(Guid.NewGuid(), "Ensalada", _grupoId, TipoPreparacion.Entrante.Id, NivelCalorico.Bajo.Id, _nutricionistaId);
        plato.AgregarIngrediente(_alimentoId1, 100m);
        plato.AgregarIngrediente(_alimentoId2, 50m);

        plato.QuitarIngrediente(_alimentoId1);

        var restante = Assert.Single(plato.Ingredientes);
        Assert.Equal(_alimentoId2, restante.AlimentoId);
    }

    [Fact]
    public void QuitarIngrediente_UnicoIngrediente_LanzaReglaDeNegocioExceptionYLoConserva()
    {
        // RK-03: todo plato se compone de al menos un alimento.
        var plato = new Plato(Guid.NewGuid(), "Puré", _grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, _nutricionistaId);
        plato.AgregarIngrediente(_alimentoId1, 200m);

        Assert.Throws<ReglaDeNegocioException>(() => plato.QuitarIngrediente(_alimentoId1));
        Assert.Single(plato.Ingredientes);
    }

    [Fact]
    public void QuitarIngrediente_AlimentoQueNoEstaEnLaComposicion_LanzaReglaDeNegocioException()
    {
        var plato = new Plato(Guid.NewGuid(), "Ensalada", _grupoId, TipoPreparacion.Entrante.Id, NivelCalorico.Bajo.Id, _nutricionistaId);
        plato.AgregarIngrediente(_alimentoId1, 100m);
        plato.AgregarIngrediente(_alimentoId2, 50m);

        Assert.Throws<ReglaDeNegocioException>(() => plato.QuitarIngrediente(Guid.NewGuid()));
        Assert.Equal(2, plato.Ingredientes.Count);
    }

    [Fact]
    public void QuitarIngrediente_DespuesDeQuitarlo_SePuedeVolverAAgregar()
    {
        var plato = new Plato(Guid.NewGuid(), "Ensalada", _grupoId, TipoPreparacion.Entrante.Id, NivelCalorico.Bajo.Id, _nutricionistaId);
        plato.AgregarIngrediente(_alimentoId1, 100m);
        plato.AgregarIngrediente(_alimentoId2, 50m);
        plato.QuitarIngrediente(_alimentoId1);

        plato.AgregarIngrediente(_alimentoId1, 80m);

        Assert.Equal(2, plato.Ingredientes.Count);
    }
}
