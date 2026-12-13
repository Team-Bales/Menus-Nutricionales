using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;
using Menus.Infrastructure.Persistence;
using Menus.Infrastructure.Persistence.Consultas;
using Microsoft.EntityFrameworkCore;

namespace Menus.Infrastructure.Tests.Persistence;

/// <summary>
/// Pruebas de <see cref="ConsultaDePendientesDeAdmin"/> (#510): la cola del Admin se calcula en la base. Antes se
/// filtraban listas ya cargadas sin <c>Include</c>, y con EF las colecciones llegaban vacías: todo paciente salía
/// «sin dieta». Estas pruebas fallan si la consulta vuelve a depender de colecciones sin cargar.
/// </summary>
public sealed class ConsultaDePendientesDeAdminTests
{
    private static readonly Guid Programa = Guid.Parse("33333333-0000-0000-0000-000000000001");

    private static MenusDbContext CrearContexto() => new(
        new DbContextOptionsBuilder<MenusDbContext>().UseInMemoryDatabase($"pendientes-admin-{Guid.NewGuid()}").Options);

    [Fact]
    public async Task Un_paciente_inscrito_no_aparece_y_uno_sin_dieta_si()
    {
        await using var contexto = CrearContexto();
        var dieta = new Dieta(Guid.NewGuid(), "Renal", Programa);
        var inscrita = new Paciente(Guid.NewGuid(), "Inscrita", 30, Guid.NewGuid());
        inscrita.InscribirDieta(dieta.Id);
        var sinDieta = new Paciente(Guid.NewGuid(), "Sin dieta", 30, Guid.NewGuid());
        contexto.AddRange(dieta, inscrita, sinDieta);
        await contexto.SaveChangesAsync();

        var resultado = await new ConsultaDePendientesDeAdmin(contexto).PacientesSinDietaAsync(CancellationToken.None);

        var unico = Assert.Single(resultado);
        Assert.Equal(sinDieta.Id, unico.Id);
        Assert.Equal("Sin dieta", unico.Nombre);
    }

    [Fact]
    public async Task Un_nutricionista_autorizado_no_aparece_y_uno_sin_dietas_si()
    {
        await using var contexto = CrearContexto();
        var autorizado = new Nutricionista(Guid.NewGuid(), "Autorizado", Guid.NewGuid());
        autorizado.AutorizarDieta(Guid.NewGuid());
        var sinDietas = new Nutricionista(Guid.NewGuid(), "Sin dietas", Guid.NewGuid());
        contexto.AddRange(autorizado, sinDietas);
        await contexto.SaveChangesAsync();

        var resultado = await new ConsultaDePendientesDeAdmin(contexto).NutricionistasSinDietasAsync(CancellationToken.None);

        var unico = Assert.Single(resultado);
        Assert.Equal(sinDietas.Id, unico.Id);
        Assert.Equal("Sin dietas", unico.Nombre);
    }

    [Fact]
    public async Task Una_dieta_con_menus_no_aparece_y_una_sin_menus_si()
    {
        await using var contexto = CrearContexto();
        var conMenus = new Dieta(Guid.NewGuid(), "Con menús", Programa);
        var sinMenus = new Dieta(Guid.NewGuid(), "Sin menús", Programa);
        var menu = new Menu(
            Guid.NewGuid(), conMenus.Id, Guid.NewGuid(), DateTime.UtcNow, 1, true,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [Guid.NewGuid()]);
        contexto.AddRange(conMenus, sinMenus, menu);
        await contexto.SaveChangesAsync();

        var resultado = await new ConsultaDePendientesDeAdmin(contexto).DietasSinMenusAsync(CancellationToken.None);

        var unica = Assert.Single(resultado);
        Assert.Equal(sinMenus.Id, unica.Id);
        Assert.Equal("Sin menús", unica.Nombre);
    }

    [Fact]
    public async Task Los_resultados_salen_ordenados_por_nombre()
    {
        await using var contexto = CrearContexto();
        foreach (var nombre in new[] { "Carla", "Ana", "Berta" })
        {
            contexto.Pacientes.Add(new Paciente(Guid.NewGuid(), nombre, 30, Guid.NewGuid()));
        }

        await contexto.SaveChangesAsync();

        var resultado = await new ConsultaDePendientesDeAdmin(contexto).PacientesSinDietaAsync(CancellationToken.None);

        Assert.Equal(["Ana", "Berta", "Carla"], resultado.Select(r => r.Nombre));
    }
}
