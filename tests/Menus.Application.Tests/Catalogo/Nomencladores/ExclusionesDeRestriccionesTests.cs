using Menus.Application.Catalogo.Dietas.DisponibilidadCalorica;
using Menus.Application.Catalogo.Nomencladores;
using Menus.Application.Catalogo.Nomencladores.RestriccionesAlimentarias;
using Menus.Application.Comun;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Application.Tests.Comun;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Tests.Catalogo.Nomencladores;

/// <summary>
/// Pruebas de la relación «Excluye» (#425, RF-09): los grupos nutricionales que excluye cada restricción alimentaria,
/// que solo gestiona el Admin y que la generación de menús tiene en cuenta.
/// </summary>
public sealed class ExclusionesDeRestriccionesTests
{
    private readonly BancoDeNomencladoresFalso _banco = new();
    private readonly BancoDeDietasFalso _dietas = new();
    private readonly CacheFalsa _cache = new();

    private ExcluirGrupoDeRestriccionHandler Excluir()
        => new(_banco.RestriccionesRepo, _banco.GruposRepo, _dietas.DietasRepo, _banco.UnidadDeTrabajo, _cache);

    private QuitarExclusionDeRestriccionHandler Quitar()
        => new(_banco.RestriccionesRepo, _dietas.DietasRepo, _banco.UnidadDeTrabajo, _cache);

    private ObtenerRestriccionAlimentariaHandler Obtener() => new(_banco.RestriccionesRepo, _banco.GruposRepo);

    /// <summary>Guarda en la caché la disponibilidad de una dieta, para comprobar que se invalida.</summary>
    private async Task<string> CachearDisponibilidadAsync()
    {
        var dieta = _dietas.Agregar("Dieta basal");
        var clave = CacheDeDisponibilidadCalorica.Clave(dieta.Id);
        await _cache.GuardarAsync(clave, new DisponibilidadCaloricaDto(dieta.Id, []), TimeSpan.FromHours(1));
        return clave;
    }

    // ---- Excluir ----

    [Fact]
    public async Task Excluir_un_grupo_lo_registra_confirma_e_invalida_la_disponibilidad_de_las_dietas()
    {
        var restriccion = _banco.AgregarRestriccion("Sin gluten");
        var cereales = _banco.AgregarGrupo("Cereales");
        var clave = await CachearDisponibilidadAsync();

        await Excluir().HandleAsync(new ExcluirGrupoDeRestriccionCommand(restriccion.Id, cereales.Id), CancellationToken.None);

        Assert.Equal([cereales.Id], restriccion.GruposExcluidos.Select(e => e.GrupoNutricionalId));
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
        Assert.Null(await _cache.ObtenerAsync<DisponibilidadCaloricaDto>(clave));
    }

    [Fact]
    public async Task Excluir_un_grupo_ya_excluido_no_falla_ni_lo_duplica()
    {
        var restriccion = _banco.AgregarRestriccion("Sin gluten");
        var cereales = _banco.AgregarGrupo("Cereales");
        restriccion.ExcluirGrupo(cereales.Id);

        await Excluir().HandleAsync(new ExcluirGrupoDeRestriccionCommand(restriccion.Id, cereales.Id), CancellationToken.None);

        Assert.Single(restriccion.GruposExcluidos);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Excluir_en_una_restriccion_que_no_existe_es_404()
    {
        var cereales = _banco.AgregarGrupo("Cereales");
        var id = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Excluir()
            .HandleAsync(new ExcluirGrupoDeRestriccionCommand(id, cereales.Id), CancellationToken.None));

        Assert.Equal("restricción alimentaria", error.Recurso);
        Assert.Equal(id, error.Id);
    }

    [Fact]
    public async Task Excluir_un_grupo_que_no_existe_es_404()
    {
        var restriccion = _banco.AgregarRestriccion("Sin gluten");
        var id = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Excluir()
            .HandleAsync(new ExcluirGrupoDeRestriccionCommand(restriccion.Id, id), CancellationToken.None));

        Assert.Equal("grupo nutricional", error.Recurso);
        Assert.Empty(restriccion.GruposExcluidos);
    }

    [Fact]
    public void El_validador_exige_el_grupo()
    {
        var resultado = new ExcluirGrupoDeRestriccionValidator()
            .Validate(new ExcluirGrupoDeRestriccionCommand(Guid.NewGuid(), Guid.Empty));

        Assert.Contains(resultado.Errors, e => e.PropertyName == nameof(ExcluirGrupoDeRestriccionCommand.GrupoNutricionalId));
    }

    // ---- RS-11: no excluir grupo que una dieta exige como Requerido ----

    [Fact]
    public async Task Excluir_grupo_que_una_dieta_exige_como_requerido_lanza_RS11_con_nombre_y_no_confirma()
    {
        var restriccion = _banco.AgregarRestriccion("Sin gluten");
        var cereales = _banco.AgregarGrupo("Cereales");
        var dieta = _dietas.Agregar("Dieta basal", grupoRequerido: cereales.Id);
        dieta.AgregarRestriccion(restriccion.Id);

        var ex = await Assert.ThrowsAsync<ReglaDeNegocioException>(() => Excluir()
            .HandleAsync(new ExcluirGrupoDeRestriccionCommand(restriccion.Id, cereales.Id), CancellationToken.None));

        Assert.Equal("RS-11", ex.Regla);
        Assert.Contains("No se puede excluir «Cereales»: lo exige la dieta Dieta basal.", ex.Message);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Excluir_grupo_que_varias_dietas_exigen_como_requerido_lanza_RS11_con_nombres_ordenados_y_no_confirma()
    {
        var restriccion = _banco.AgregarRestriccion("Sin gluten");
        var cereales = _banco.AgregarGrupo("Cereales");
        var dietaA = _dietas.Agregar("Dieta A", grupoRequerido: cereales.Id);
        dietaA.AgregarRestriccion(restriccion.Id);
        var dietaB = _dietas.Agregar("Dieta B", grupoRequerido: cereales.Id);
        dietaB.AgregarRestriccion(restriccion.Id);

        var ex = await Assert.ThrowsAsync<ReglaDeNegocioException>(() => Excluir()
            .HandleAsync(new ExcluirGrupoDeRestriccionCommand(restriccion.Id, cereales.Id), CancellationToken.None));

        Assert.Equal("RS-11", ex.Regla);
        Assert.Contains("No se puede excluir «Cereales»: lo exigen las dietas Dieta A, Dieta B.", ex.Message);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Excluir_grupo_sin_dietas_que_lo_exijan_como_requerido_lo_excluye_y_confirma()
    {
        var restriccion = _banco.AgregarRestriccion("Sin gluten");
        var cereales = _banco.AgregarGrupo("Cereales");
        var lacteos = _banco.AgregarGrupo("Lácteos");
        // Dieta que exige Lácteos como Requerido (no Cereales), así que el grupo que se excluye no es Requerido en ella
        var dieta = _dietas.Agregar("Dieta basal", grupoRequerido: lacteos.Id);
        dieta.AgregarRestriccion(restriccion.Id);
        // Añadir el grupo Cereales como Restringido a la misma dieta
        dieta.AgregarGrupo(cereales.Id, TipoCobertura.Restringido);

        await Excluir().HandleAsync(new ExcluirGrupoDeRestriccionCommand(restriccion.Id, cereales.Id), CancellationToken.None);

        Assert.Equal([cereales.Id], restriccion.GruposExcluidos.Select(e => e.GrupoNutricionalId));
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    // ---- Quitar ----

    [Fact]
    public async Task Quitar_una_exclusion_la_borra_confirma_e_invalida_la_disponibilidad()
    {
        var restriccion = _banco.AgregarRestriccion("Sin gluten");
        var cereales = _banco.AgregarGrupo("Cereales");
        restriccion.ExcluirGrupo(cereales.Id);
        var clave = await CachearDisponibilidadAsync();

        await Quitar().HandleAsync(new QuitarExclusionDeRestriccionCommand(restriccion.Id, cereales.Id), CancellationToken.None);

        Assert.Empty(restriccion.GruposExcluidos);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
        Assert.Null(await _cache.ObtenerAsync<DisponibilidadCaloricaDto>(clave));
    }

    [Fact]
    public async Task Quitar_un_grupo_que_no_estaba_excluido_no_falla_ni_confirma()
    {
        var restriccion = _banco.AgregarRestriccion("Sin gluten");

        await Quitar().HandleAsync(new QuitarExclusionDeRestriccionCommand(restriccion.Id, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Quitar_en_una_restriccion_que_no_existe_es_404()
        => await Assert.ThrowsAsync<NoEncontradoException>(() => Quitar()
            .HandleAsync(new QuitarExclusionDeRestriccionCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None));

    // ---- Obtener ----

    [Fact]
    public async Task Obtener_devuelve_la_restriccion_con_sus_grupos_excluidos_por_nombre()
    {
        var restriccion = _banco.AgregarRestriccion("Sin gluten");
        var cereales = _banco.AgregarGrupo("Cereales");
        var lacteos = _banco.AgregarGrupo("Lácteos");
        _banco.AgregarGrupo("Frutas");
        restriccion.ExcluirGrupo(lacteos.Id);
        restriccion.ExcluirGrupo(cereales.Id);

        var dto = await Obtener().HandleAsync(new ObtenerRestriccionAlimentariaQuery(restriccion.Id), CancellationToken.None);

        Assert.Equal(restriccion.Id, dto.Id);
        Assert.Equal("Sin gluten", dto.Nombre);
        Assert.Equal([new NomencladorDto(cereales.Id, "Cereales"), new NomencladorDto(lacteos.Id, "Lácteos")], dto.GruposExcluidos);
    }

    [Fact]
    public async Task Obtener_una_restriccion_que_no_existe_es_404()
        => await Assert.ThrowsAsync<NoEncontradoException>(() => Obtener()
            .HandleAsync(new ObtenerRestriccionAlimentariaQuery(Guid.NewGuid()), CancellationToken.None));
}
