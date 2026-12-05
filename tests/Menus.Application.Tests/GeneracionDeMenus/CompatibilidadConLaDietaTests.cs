using Menus.Application.GeneracionDeMenus;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Tests.GeneracionDeMenus;

/// <summary>
/// Pruebas de <see cref="CompatibilidadConLaDieta"/> (#423): un plato es compatible si no lo es su grupo ni el de
/// ninguno de sus ingredientes (informe, «Alcance de la compatibilidad»).
/// </summary>
/// <remarks>
/// Los platos se crean sin ingredientes en la entidad: los grupos de los ingredientes llegan aparte, como los trae el
/// repositorio, porque el listado del banco no carga la composición.
/// </remarks>
public sealed class CompatibilidadConLaDietaTests
{
    private static readonly Guid GrupoCereales = Guid.NewGuid();
    private static readonly Guid GrupoFrutas = Guid.NewGuid();
    private static readonly Guid GrupoLacteos = Guid.NewGuid();
    private static readonly Guid Descriptor = Guid.NewGuid();

    private static Alimento NuevoAlimento(Guid grupoId)
        => new(Guid.NewGuid(), "Alimento", grupoId, TipoPreparacion.Entrante.Id, NivelCalorico.Medio.Id, Descriptor);

    private static Plato NuevoPlato(Guid grupoId)
        => new(Guid.NewGuid(), "Plato", grupoId, TipoPreparacion.PlatoFuerte.Id, NivelCalorico.Medio.Id, Descriptor);

    private static CompatibilidadConLaDieta Compatibilidad(
        Guid[] gruposProhibidos,
        params (Guid PlatoId, Guid[] Grupos)[] ingredientes)
        => new(gruposProhibidos, ingredientes.ToDictionary(i => i.PlatoId, i => (IReadOnlyCollection<Guid>)i.Grupos));

    [Fact]
    public void Un_alimento_de_un_grupo_permitido_es_compatible()
        => Assert.True(Compatibilidad([GrupoFrutas]).EsCompatible(NuevoAlimento(GrupoCereales)));

    [Fact]
    public void Un_alimento_de_un_grupo_prohibido_no_es_compatible()
        => Assert.False(Compatibilidad([GrupoFrutas]).EsCompatible(NuevoAlimento(GrupoFrutas)));

    [Fact]
    public void Un_plato_de_un_grupo_prohibido_no_es_compatible_aunque_sus_ingredientes_lo_sean()
    {
        var plato = NuevoPlato(GrupoFrutas);

        Assert.False(Compatibilidad([GrupoFrutas], (plato.Id, [GrupoCereales])).EsCompatible(plato));
    }

    [Fact]
    public void Un_plato_con_un_ingrediente_de_un_grupo_prohibido_no_es_compatible()
    {
        var plato = NuevoPlato(GrupoCereales);

        Assert.False(Compatibilidad([GrupoFrutas], (plato.Id, [GrupoCereales, GrupoFrutas])).EsCompatible(plato));
    }

    [Fact]
    public void Un_plato_con_todos_sus_ingredientes_de_grupos_permitidos_es_compatible()
    {
        var plato = NuevoPlato(GrupoCereales);

        Assert.True(Compatibilidad([GrupoFrutas], (plato.Id, [GrupoCereales, GrupoLacteos])).EsCompatible(plato));
    }

    [Fact]
    public void Los_ingredientes_de_otro_plato_no_cuentan()
    {
        var plato = NuevoPlato(GrupoCereales);
        var otro = NuevoPlato(GrupoCereales);

        Assert.True(Compatibilidad([GrupoFrutas], (otro.Id, [GrupoFrutas]), (plato.Id, [GrupoCereales])).EsCompatible(plato));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Un_plato_sin_ingredientes_registrados_se_juzga_solo_por_su_grupo(bool grupoProhibido, bool esperado)
    {
        var plato = NuevoPlato(GrupoCereales);
        Guid[] prohibidos = grupoProhibido ? [GrupoCereales] : [GrupoFrutas];

        Assert.Equal(esperado, Compatibilidad(prohibidos).EsCompatible(plato));
    }

    [Fact]
    public void Sin_grupos_prohibidos_todo_es_compatible()
    {
        var plato = NuevoPlato(GrupoCereales);

        Assert.True(Compatibilidad([], (plato.Id, [GrupoFrutas])).EsCompatible(plato));
    }
}
