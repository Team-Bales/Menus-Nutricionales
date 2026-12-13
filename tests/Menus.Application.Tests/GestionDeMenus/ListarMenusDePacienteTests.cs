using Menus.Application.Comun;
using Menus.Application.GestionDeMenus.ListarMenusDePaciente;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Application.Tests.Catalogo.Nomencladores;
using Menus.Domain;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Tests.GestionDeMenus;

/// <summary>Pruebas de <see cref="ListarMenusDePacienteHandler"/> contra los datos en memoria.</summary>
public sealed class ListarMenusDePacienteTests
{
    private readonly BancoDeDietasFalso _banco = new();
    private readonly BancoFalso _items = new();
    private readonly INomencladorRepository<GrupoNutricional> _grupos;

    public ListarMenusDePacienteTests()
    {
        var nomencladores = new BancoDeNomencladoresFalso();
        _grupos = nomencladores.GruposRepo;
        _grupos.AddAsync(new GrupoNutricional(BancoDeDietasFalso.GrupoCereales, "Cereales"), CancellationToken.None)
            .GetAwaiter().GetResult();
    }

    /// <summary>El manejador, con la identidad de Admin salvo que la prueba pida otra.</summary>
    private ListarMenusDePacienteHandler Handler(string rol = RolesUsuario.Admin, Guid? entidadId = null) => new(
        _banco.MenusRepo,
        _banco.PacientesRepo,
        _banco.NutricionistasRepo,
        _grupos,
        _items.ItemsRepo,
        new IdentidadFalsa(rol, entidadId ?? Guid.NewGuid()));

    /// <summary>El manejador con un token que no trae entidad asociada (<c>entidad_id</c> ausente).</summary>
    private ListarMenusDePacienteHandler HandlerSinEntidadEnElToken(string rol) => new(
        _banco.MenusRepo,
        _banco.PacientesRepo,
        _banco.NutricionistasRepo,
        _grupos,
        _items.ItemsRepo,
        new IdentidadFalsa(rol, null));

    /// <summary>
    /// Paciente inscrito en dos dietas, un nutricionista autorizado solo en la dieta A, y un menú asignado de cada
    /// dieta (creados por ese nutricionista, que está registrado).
    /// </summary>
    private (Paciente Paciente, Nutricionista Nutricionista, Menu MenuA, Menu MenuB) EscenarioConDosDietas()
    {
        var dietaA = _banco.Agregar("Dieta A", grupoRequerido: BancoDeDietasFalso.GrupoCereales);
        var dietaB = _banco.Agregar("Dieta B", grupoRequerido: BancoDeDietasFalso.GrupoCereales);
        var creador = _banco.AgregarNutricionista(); // registra al creador (nombres del detalle)
        var jefe = _banco.AgregarNutricionista(dietaA.Id); // autorizado solo en la dieta A
        jefe.DesignarJefe(); // para aprobar los menús de prueba
        var paciente = new Paciente(Guid.NewGuid(), "Paciente", 40, Guid.NewGuid());
        paciente.InscribirDieta(dietaA.Id);
        paciente.InscribirDieta(dietaB.Id);
        _banco.Pacientes.Add(paciente);

        var menuA = new Menu(Guid.NewGuid(), dietaA.Id, creador.Id, DateTime.UtcNow.AddDays(-2), 2, true,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoDeDietasFalso.GrupoCereales]);
        var menuB = new Menu(Guid.NewGuid(), dietaB.Id, creador.Id, DateTime.UtcNow.AddDays(-1), 2, true,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoDeDietasFalso.GrupoCereales]);
        menuA.Aprobar(jefe.Id, menuA.FechaCreacion.AddHours(1));
        menuB.Aprobar(jefe.Id, menuB.FechaCreacion.AddHours(1));
        menuA.AsignarPaciente(paciente.Id);
        menuB.AsignarPaciente(paciente.Id);
        _banco.Menus.AddRange([menuA, menuB]);

        return (paciente, jefe, menuA, menuB);
    }

    // ---- Quién ve qué ----

    [Fact]
    public async Task El_admin_ve_todos_los_menus_del_paciente()
    {
        var (paciente, _, menuA, menuB) = EscenarioConDosDietas();

        var resultado = await Handler().HandleAsync(new ListarMenusDePacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Equal(2, resultado.Count);
        Assert.Contains(menuA.Id, resultado.Select(m => m.Id));
        Assert.Contains(menuB.Id, resultado.Select(m => m.Id));
    }

    [Fact]
    public async Task El_paciente_ve_todos_sus_menus()
    {
        var (paciente, _, menuA, menuB) = EscenarioConDosDietas();

        var resultado = await Handler(RolesUsuario.Paciente, paciente.Id)
            .HandleAsync(new ListarMenusDePacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Equal(2, resultado.Count);
        Assert.Contains(menuA.Id, resultado.Select(m => m.Id));
        Assert.Contains(menuB.Id, resultado.Select(m => m.Id));
    }

    [Fact]
    public async Task El_nutricionista_ve_solo_los_menus_de_las_dietas_que_atiende()
    {
        var (paciente, nutricionista, menuA, menuB) = EscenarioConDosDietas(); // autorizado solo en la dieta A

        var resultado = await Handler(RolesUsuario.Nutricionista, nutricionista.Id)
            .HandleAsync(new ListarMenusDePacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Single(resultado);
        Assert.Equal(menuA.Id, resultado[0].Id);
        Assert.Equal(menuA.DietaId, resultado[0].DietaId);
    }

    [Fact]
    public async Task El_nutricionista_sin_dietas_autorizadas_obtiene_lista_vacia()
    {
        var (paciente, _, _, _) = EscenarioConDosDietas();
        var nutricionista = _banco.AgregarNutricionista(); // sin dietas autorizadas

        var resultado = await Handler(RolesUsuario.Nutricionista, nutricionista.Id)
            .HandleAsync(new ListarMenusDePacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task El_nutricionista_sin_ficha_en_el_token_obtiene_lista_vacia()
    {
        var (paciente, _, _, _) = EscenarioConDosDietas();

        var resultado = await HandlerSinEntidadEnElToken(RolesUsuario.Nutricionista)
            .HandleAsync(new ListarMenusDePacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task El_nutricionista_con_entidad_no_registrada_obtiene_lista_vacia()
    {
        var (paciente, _, _, _) = EscenarioConDosDietas();

        var resultado = await Handler(RolesUsuario.Nutricionista, Guid.NewGuid())
            .HandleAsync(new ListarMenusDePacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task Paciente_inexistente_da_404()
    {
        var ex = await Assert.ThrowsAsync<NoEncontradoException>(() => Handler()
            .HandleAsync(new ListarMenusDePacienteQuery(Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("paciente", ex.Recurso);
    }
}
