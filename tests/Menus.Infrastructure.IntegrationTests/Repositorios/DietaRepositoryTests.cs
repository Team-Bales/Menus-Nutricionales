using System;
using System.Linq;
using System.Threading.Tasks;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;
using Menus.Infrastructure.IntegrationTests.Fixtures;
using Menus.Infrastructure.Persistence.Repositories;
using Xunit;

namespace Menus.Infrastructure.IntegrationTests.Repositorios;

/// <summary>
/// Pruebas de <see cref="DietaRepository"/> contra PostgreSQL real.
/// </summary>
[Collection("PostgreSQL")]
public sealed class DietaRepositoryTests : IAsyncLifetime
{
    private static readonly Guid ProgramaPediatria = Guid.Parse("33333333-0000-0000-0000-000000000001");
    private static readonly Guid ProgramaOncologia = Guid.Parse("33333333-0000-0000-0000-000000000002");
    private static readonly Guid GrupoCereales = Guid.Parse("11111111-0000-0000-0000-000000000001");
    private static readonly Guid RestriccionSinGluten = Guid.Parse("22222222-0000-0000-0000-000000000001");

    private readonly PostgresFixture _fixture;
    private Guid _dietaPediatricaId;
    private Guid _dietaOncologicaId;

    public DietaRepositoryTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await _fixture.ReiniciarAsync();

        var pediatrica = new Dieta(Guid.NewGuid(), "Dieta pediátrica de prueba", ProgramaPediatria);
        pediatrica.AgregarGrupo(GrupoCereales, TipoCobertura.Requerido);
        pediatrica.AgregarRestriccion(RestriccionSinGluten);

        var oncologica = new Dieta(Guid.NewGuid(), "Dieta oncológica de prueba", ProgramaOncologia);
        oncologica.AgregarGrupo(GrupoCereales, TipoCobertura.Requerido);

        await using var ctx = _fixture.CrearContexto();
        ctx.AddRange(pediatrica, oncologica);
        await ctx.SaveChangesAsync();

        _dietaPediatricaId = pediatrica.Id;
        _dietaOncologicaId = oncologica.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task AddAsync_y_GetByIdAsync_guardan_y_recuperan_una_dieta()
    {
        var nueva = new Dieta(Guid.NewGuid(), "Dieta geriátrica de prueba", ProgramaOncologia);
        nueva.AgregarGrupo(GrupoCereales, TipoCobertura.Requerido);

        await using (var ctx = _fixture.CrearContexto())
        {
            await new DietaRepository(ctx).AddAsync(nueva);
            await ctx.SaveChangesAsync();
        }

        await using var ctx2 = _fixture.CrearContexto();
        var recuperada = await new DietaRepository(ctx2).GetByIdAsync(nueva.Id);

        Assert.NotNull(recuperada);
        Assert.Equal("Dieta geriátrica de prueba", recuperada.Nombre);
    }

    [Fact]
    public async Task GetConGruposYRestriccionesAsync_carga_las_dos_colecciones()
    {
        await using var ctx = _fixture.CrearContexto();

        var dieta = await new DietaRepository(ctx).GetConGruposYRestriccionesAsync(_dietaPediatricaId);

        Assert.NotNull(dieta);
        Assert.Equal([GrupoCereales], dieta.GruposNutricionales.Select(g => g.GrupoNutricionalId));
        Assert.Equal([RestriccionSinGluten], dieta.Restricciones.Select(r => r.RestriccionAlimentariaId));
    }

    [Fact]
    public async Task GetConGruposYRestriccionesAsync_devuelve_null_si_la_dieta_no_existe()
    {
        await using var ctx = _fixture.CrearContexto();

        Assert.Null(await new DietaRepository(ctx).GetConGruposYRestriccionesAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetByProgramaAtencionAsync_filtra_por_programa()
    {
        await using var ctx = _fixture.CrearContexto();

        var pediatricas = await new DietaRepository(ctx).GetByProgramaAtencionAsync(ProgramaPediatria);

        Assert.Equal([_dietaPediatricaId], pediatricas.Select(d => d.Id));
    }

    [Fact]
    public async Task ListAsync_devuelve_todas_las_dietas_sin_rastrear()
    {
        await using var ctx = _fixture.CrearContexto();

        var todas = await new DietaRepository(ctx).ListAsync();

        Assert.Equal(2, todas.Count);
        Assert.Empty(ctx.ChangeTracker.Entries<Dieta>());
    }

    [Fact]
    public async Task BuscarAsync_pagina_por_nombre_y_el_total_no_depende_de_la_pagina()
    {
        await using var ctx = _fixture.CrearContexto();
        var repositorio = new DietaRepository(ctx);

        var primera = await repositorio.BuscarAsync(null, pagina: 1, tamano: 1);
        var segunda = await repositorio.BuscarAsync(null, pagina: 2, tamano: 1);
        var tercera = await repositorio.BuscarAsync(null, pagina: 3, tamano: 1);

        Assert.Equal([_dietaOncologicaId], primera.Dietas.Select(d => d.Id));
        Assert.Equal([_dietaPediatricaId], segunda.Dietas.Select(d => d.Id));
        Assert.Empty(tercera.Dietas);
        Assert.Equal([2, 2, 2], new[] { primera.Total, segunda.Total, tercera.Total });
        Assert.Empty(ctx.ChangeTracker.Entries<Dieta>());
    }

    [Fact]
    public async Task BuscarAsync_desempata_por_id_las_dietas_del_mismo_nombre()
    {
        Guid[] ids = [.. Enumerable.Range(1, 5).Select(n => Guid.Parse($"aaaaaaaa-0000-0000-0000-00000000000{n}"))];

        // Se insertan al revés para que el orden esperado no coincida con el de inserción.
        foreach (var id in ids.Reverse())
        {
            await using var alta = _fixture.CrearContexto();
            var dieta = new Dieta(id, "Dieta repetida", ProgramaPediatria);
            dieta.AgregarGrupo(GrupoCereales, TipoCobertura.Requerido);
            alta.Add(dieta);
            await alta.SaveChangesAsync();
        }

        await using var ctx = _fixture.CrearContexto();
        var (dietas, _) = await new DietaRepository(ctx).BuscarAsync(ProgramaPediatria, pagina: 1, tamano: 10);

        Assert.Equal(ids, dietas.Where(d => d.Nombre == "Dieta repetida").Select(d => d.Id));
    }

    [Fact]
    public async Task BuscarAsync_filtra_por_programa_tambien_el_total()
    {
        await using var ctx = _fixture.CrearContexto();

        var (dietas, total) = await new DietaRepository(ctx).BuscarAsync(ProgramaPediatria, pagina: 1, tamano: 10);

        Assert.Equal([_dietaPediatricaId], dietas.Select(d => d.Id));
        Assert.Equal(1, total);
    }

    [Fact]
    public async Task ContarRelacionesAsync_cuenta_grupos_y_restricciones_de_cada_dieta_pedida()
    {
        var inexistente = Guid.NewGuid();
        await using var ctx = _fixture.CrearContexto();

        var conteos = await new DietaRepository(ctx)
            .ContarRelacionesAsync([_dietaPediatricaId, _dietaOncologicaId, inexistente]);

        Assert.Equal(3, conteos.Count);
        Assert.Equal(new ConteosDeDieta(1, 1), conteos[_dietaPediatricaId]);
        Assert.Equal(new ConteosDeDieta(1, 0), conteos[_dietaOncologicaId]);
        Assert.Equal(new ConteosDeDieta(0, 0), conteos[inexistente]);
    }

    [Fact]
    public async Task Remove_da_de_baja_una_dieta_y_su_cobertura()
    {
        await using (var ctx = _fixture.CrearContexto())
        {
            var repositorio = new DietaRepository(ctx);
            repositorio.Remove((await repositorio.GetByIdAsync(_dietaOncologicaId))!);
            await ctx.SaveChangesAsync();
        }

        await using var ctx2 = _fixture.CrearContexto();
        Assert.Null(await new DietaRepository(ctx2).GetByIdAsync(_dietaOncologicaId));
    }

    // ---- ListarNombresQueExigenGrupoConRestriccionAsync (RS-11) ----

    [Fact]
    public async Task ListarNombresQueExigenGrupoConRestriccionAsync_devuelve_dietas_con_grupo_requerido_y_restriccion()
    {
        await using var ctx = _fixture.CrearContexto();
        var repositorio = new DietaRepository(ctx);

        // La dieta pediátrica tiene el grupo Cereales como Requerido y la restricción Sin Gluten
        var nombres = await repositorio.ListarNombresQueExigenGrupoConRestriccionAsync(RestriccionSinGluten, GrupoCereales);

        Assert.Equal(["Dieta pediátrica de prueba"], nombres);
    }

    [Fact]
    public async Task ListarNombresQueExigenGrupoConRestriccionAsync_no_devuelve_dietas_sin_la_restriccion()
    {
        await using var ctx = _fixture.CrearContexto();
        var repositorio = new DietaRepository(ctx);

        // La dieta oncológica tiene el grupo Cereales como Requerido pero NO la restricción Sin Gluten
        var nombres = await repositorio.ListarNombresQueExigenGrupoConRestriccionAsync(RestriccionSinGluten, GrupoCereales);

        Assert.DoesNotContain("Dieta oncológica de prueba", nombres);
    }

    [Fact]
    public async Task ListarNombresQueExigenGrupoConRestriccionAsync_no_devuelve_dietas_con_grupo_restringido()
    {
        // Crear una dieta con el grupo como Restringido (no Requerido) y la restricción
        var idGrupoLacteos = Guid.Parse("11111111-0000-0000-0000-000000000004"); // Lácteos existe en la BD de pruebas
        var dietaGeriantricaId = Guid.NewGuid();
        var geriatica = new Dieta(dietaGeriantricaId, "Dieta geriátrica de prueba", ProgramaPediatria);
        geriatica.AgregarGrupo(GrupoCereales, TipoCobertura.Requerido);
        geriatica.AgregarGrupo(idGrupoLacteos, TipoCobertura.Restringido); // Restringido, no Requerido
        geriatica.AgregarRestriccion(RestriccionSinGluten);

        await using (var ctx = _fixture.CrearContexto())
        {
            ctx.Add(geriatica);
            await ctx.SaveChangesAsync();
        }

        await using var ctx2 = _fixture.CrearContexto();
        var repositorio = new DietaRepository(ctx2);

        // Buscar por Lácteos (que es Restringido) - no debería devolver la dieta
        var nombres = await repositorio.ListarNombresQueExigenGrupoConRestriccionAsync(RestriccionSinGluten, idGrupoLacteos);

        Assert.Empty(nombres);
    }

    [Fact]
    public async Task ListarNombresQueExigenGrupoConRestriccionAsync_devuelve_lista_ordenada_alfabeticamente()
    {
        // Crear dos dietas con la misma restricción y grupo Requerido, en orden inverso alfabético
        var dietaAId = Guid.NewGuid();
        var dietaBId = Guid.NewGuid();
        var dietaA = new Dieta(dietaAId, "Dieta A", ProgramaPediatria);
        dietaA.AgregarGrupo(GrupoCereales, TipoCobertura.Requerido);
        dietaA.AgregarRestriccion(RestriccionSinGluten);
        var dietaB = new Dieta(dietaBId, "Dieta B", ProgramaPediatria);
        dietaB.AgregarGrupo(GrupoCereales, TipoCobertura.Requerido);
        dietaB.AgregarRestriccion(RestriccionSinGluten);

        await using (var ctx = _fixture.CrearContexto())
        {
            ctx.AddRange(dietaA, dietaB);
            await ctx.SaveChangesAsync();
        }

        await using var ctx2 = _fixture.CrearContexto();
        var repositorio = new DietaRepository(ctx2);

        var nombres = await repositorio.ListarNombresQueExigenGrupoConRestriccionAsync(RestriccionSinGluten, GrupoCereales);

        // Debe incluir las dos nuevas + la original, en orden alfabético
        Assert.Equal(["Dieta A", "Dieta B", "Dieta pediátrica de prueba"], nombres);
    }

    [Fact]
    public async Task ListarNombresQueExigenGrupoConRestriccionAsync_devuelve_vacio_si_no_hay_coincidencias()
    {
        await using var ctx = _fixture.CrearContexto();
        var repositorio = new DietaRepository(ctx);

        var nombres = await repositorio.ListarNombresQueExigenGrupoConRestriccionAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Empty(nombres);
    }
}
