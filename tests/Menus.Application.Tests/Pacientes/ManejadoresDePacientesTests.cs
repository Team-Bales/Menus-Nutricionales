using Menus.Application.Comun;
using Menus.Application.Pacientes;
using Menus.Application.Pacientes.ActualizarPaciente;
using Menus.Application.Pacientes.DesinscribirDieta;
using Menus.Application.Pacientes.InscribirDieta;
using Menus.Application.Pacientes.ListarPacientes;
using Menus.Application.Pacientes.ObtenerPaciente;
using Menus.Application.Pacientes.RegistrarConsentimientoIA;
using Menus.Application.Pacientes.RevocarConsentimientoIA;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Domain;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Tests.Pacientes;

/// <summary>Pruebas de los manejadores del #73 contra los datos en memoria.</summary>
public sealed class ManejadoresDePacientesTests
{
    private readonly BancoDeDietasFalso _banco = new();
    private readonly SalasFalsas _salas = new();
    private readonly Sala _salaA;
    private readonly Sala _salaB;
    private readonly Nutricionista _jefa;
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(DateTime.UtcNow);

    public ManejadoresDePacientesTests()
    {
        _salaA = _salas.Agregar("Sala A");
        _salaB = _salas.Agregar("Sala B");
        _jefa = new(Guid.NewGuid(), "Berta", Guid.NewGuid());
    }

    private ListarPacientesHandler Listar() => new(_banco.PacientesRepo);

    /// <summary>El manejador, con la identidad del token; por defecto, del personal.</summary>
    private ObtenerPacienteHandler Obtener(IIdentidadAutenticada? identidad = null) =>
        new(_banco.PacientesRepo, _salas, _banco.DietasRepo, _banco.UsuariosRepo, identidad ?? Personal());

    private static IdentidadFalsa Personal() => new(RolesUsuario.Nutricionista, Guid.NewGuid());

    /// <summary>El manejador, con la identidad del token; por defecto, del Admin.</summary>
    private RegistrarConsentimientoIAHandler Registrar(IIdentidadAutenticada? identidad = null)
        => new(_banco.PacientesRepo, _banco.NutricionistasRepo, identidad ?? Admin(), _banco.UnidadDeTrabajo);

    /// <summary>El manejador, con la identidad del token; por defecto, del Admin.</summary>
    private RevocarConsentimientoIAHandler Revocar(IIdentidadAutenticada? identidad = null)
        => new(_banco.PacientesRepo, _banco.NutricionistasRepo, identidad ?? Admin(), _banco.UnidadDeTrabajo);

    private static IdentidadFalsa Admin() => new(RolesUsuario.Admin, null);

    /// <summary>Un nutricionista autorizado en las dietas indicadas, con su identidad del token.</summary>
    private IdentidadFalsa NutricionistaAutorizadoEn(params Guid[] dietas)
        => new(RolesUsuario.Nutricionista, _banco.AgregarNutricionista(dietas).Id);

    private ActualizarPacienteHandler Actualizar() => new(_banco.PacientesRepo, _salas, _banco.UnidadDeTrabajo);

    /// <summary>El manejador, con la identidad del token; por defecto, del Admin.</summary>
    private InscribirDietaHandler Inscribir(IIdentidadAutenticada? identidad = null)
        => new(_banco.PacientesRepo, _banco.DietasRepo, _banco.NutricionistasRepo, identidad ?? Admin(), _banco.UnidadDeTrabajo);

    private DesinscribirDietaHandler Desinscribir() => new(_banco.PacientesRepo, _banco.UnidadDeTrabajo);

    private Paciente NuevoPaciente(string nombre = "Ana", int edad = 30, Sala? sala = null)
    {
        var paciente = new Paciente(Guid.NewGuid(), nombre, edad, (sala ?? _salaA).Id);
        _banco.Pacientes.Add(paciente);
        return paciente;
    }

    // ---- Listar ----

    [Fact]
    public async Task Listar_filtra_por_sala_y_por_dieta_y_ordena_por_nombre()
    {
        var renal = _banco.Agregar("Dieta renal");
        var carla = NuevoPaciente("Carla");
        var ana = NuevoPaciente("Ana");
        var beto = NuevoPaciente("Beto", sala: _salaB);
        carla.InscribirDieta(renal.Id);
        ana.InscribirDieta(renal.Id);
        beto.InscribirDieta(renal.Id);

        var resultado = await Listar().HandleAsync(
            new ListarPacientesQuery(_salaA.Id, renal.Id, 1, 20),
            CancellationToken.None);

        Assert.Equal(["Ana", "Carla"], resultado.Data.Select(p => p.Nombre));
        Assert.Equal(2, resultado.Total);
        Assert.Equal(1, resultado.Page);
        Assert.Equal(20, resultado.Size);

        var primero = resultado.Data[0];
        Assert.Equal(ana.Id, primero.Id);
        Assert.Equal(30, primero.Edad);
        Assert.Equal(_salaA.Id, primero.SalaId);
    }

    [Fact]
    public async Task Listar_pagina_y_da_el_total_sin_paginar()
    {
        NuevoPaciente("Ana");
        NuevoPaciente("Beto");
        NuevoPaciente("Carla");

        var resultado = await Listar().HandleAsync(new ListarPacientesQuery(Page: 2, Size: 2), CancellationToken.None);

        Assert.Equal(["Carla"], resultado.Data.Select(p => p.Nombre));
        Assert.Equal(3, resultado.Total);
    }

    // ---- Obtener ----

    [Fact]
    public async Task Obtener_devuelve_la_sala_y_las_dietas_con_nombre_ordenadas()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var paciente = NuevoPaciente("Ana", 0, _salaB);
        paciente.InscribirDieta(renal.Id);
        paciente.InscribirDieta(blanda.Id);

        var detalle = await Obtener().HandleAsync(new ObtenerPacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Equal(paciente.Id, detalle.Id);
        Assert.Equal("Ana", detalle.Nombre);
        Assert.Equal(0, detalle.Edad);
        Assert.Equal(_salaB.Id, detalle.Sala.Id);
        Assert.Equal("Sala B", detalle.Sala.Nombre);
        Assert.Equal(["Dieta blanda", "Dieta renal"], detalle.Dietas.Select(d => d.Nombre));
        Assert.Equal([blanda.Id, renal.Id], detalle.Dietas.Select(d => d.Id));
    }

    [Fact]
    public async Task Obtener_un_paciente_sin_dietas_las_devuelve_vacias()
    {
        var paciente = NuevoPaciente();

        var detalle = await Obtener().HandleAsync(new ObtenerPacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Empty(detalle.Dietas);
    }

    [Fact]
    public async Task Obtener_un_paciente_que_no_existe_es_404()
    {
        var id = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(
            () => Obtener().HandleAsync(new ObtenerPacienteQuery(id), CancellationToken.None));

        Assert.Equal("paciente", error.Recurso);
        Assert.Equal(id, error.Id);
    }

    // ---- Actualizar ----

    [Fact]
    public async Task Actualizar_cambia_nombre_edad_y_sala_y_confirma_una_vez()
    {
        var paciente = NuevoPaciente("Ana", 30, _salaA);

        await Actualizar().HandleAsync(
            new ActualizarPacienteCommand(paciente.Id, "  Ana María  ", 31, _salaB.Id),
            CancellationToken.None);

        Assert.Equal("Ana María", paciente.Nombre);
        Assert.Equal(31, paciente.Edad);
        Assert.Equal(_salaB.Id, paciente.SalaId);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Actualizar_acepta_la_edad_cero()
    {
        var paciente = NuevoPaciente(edad: 1);

        await Actualizar().HandleAsync(
            new ActualizarPacienteCommand(paciente.Id, "Ana", 0, _salaA.Id),
            CancellationToken.None);

        Assert.Equal(0, paciente.Edad);
    }

    [Fact]
    public async Task Actualizar_sin_cambiar_de_sala_no_la_busca()
    {
        var paciente = NuevoPaciente(sala: _salaA);
        _salas.Salas.Clear();

        await Actualizar().HandleAsync(
            new ActualizarPacienteCommand(paciente.Id, "Ana", 30, _salaA.Id),
            CancellationToken.None);

        Assert.Equal(_salaA.Id, paciente.SalaId);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Actualizar_a_una_sala_que_no_existe_es_404_y_no_cambia_nada()
    {
        var paciente = NuevoPaciente("Ana", 30, _salaA);
        var salaInexistente = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Actualizar().HandleAsync(
            new ActualizarPacienteCommand(paciente.Id, "Otra", 40, salaInexistente),
            CancellationToken.None));

        Assert.Equal("sala", error.Recurso);
        Assert.Equal(salaInexistente, error.Id);
        Assert.Equal("Ana", paciente.Nombre);
        Assert.Equal(_salaA.Id, paciente.SalaId);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Actualizar_un_paciente_que_no_existe_es_404()
    {
        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Actualizar().HandleAsync(
            new ActualizarPacienteCommand(Guid.NewGuid(), "Ana", 30, _salaA.Id),
            CancellationToken.None));

        Assert.Equal("paciente", error.Recurso);
    }

    // ---- Inscribir ----

    [Fact]
    public async Task Inscribir_agrega_la_inscripcion_y_confirma()
    {
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();

        await Inscribir().HandleAsync(new InscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None);

        Assert.Equal([renal.Id], paciente.Dietas.Select(d => d.DietaId));
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Inscribir_en_una_dieta_ya_inscrita_es_idempotente()
    {
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);

        await Inscribir().HandleAsync(new InscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None);

        Assert.Single(paciente.Dietas);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Inscribir_en_una_dieta_que_no_existe_es_404()
    {
        var paciente = NuevoPaciente();
        var dietaInexistente = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Inscribir().HandleAsync(
            new InscribirDietaCommand(paciente.Id, dietaInexistente),
            CancellationToken.None));

        Assert.Equal("dieta", error.Recurso);
        Assert.Equal(dietaInexistente, error.Id);
        Assert.Empty(paciente.Dietas);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Inscribir_a_un_paciente_que_no_existe_es_404()
    {
        var renal = _banco.Agregar("Dieta renal");

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Inscribir().HandleAsync(
            new InscribirDietaCommand(Guid.NewGuid(), renal.Id),
            CancellationToken.None));

        Assert.Equal("paciente", error.Recurso);
    }

    // ---- Quién inscribe al paciente (#478, revisión de Heily) ----

    [Fact]
    public async Task El_nutricionista_que_atiende_al_paciente_lo_inscribe_en_otra_dieta_suya()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);
        var nutricionista = NutricionistaAutorizadoEn(renal.Id, blanda.Id);

        await Inscribir(nutricionista).HandleAsync(new InscribirDietaCommand(paciente.Id, blanda.Id), CancellationToken.None);

        Assert.Equal([renal.Id, blanda.Id], paciente.Dietas.Select(d => d.DietaId));
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Un_nutricionista_no_inscribe_en_una_dieta_suya_a_un_paciente_que_no_atiende()
    {
        // El hueco de la revisión: inscribirlo en una dieta propia lo convertía en «atendido», y con eso se gestionaba
        // su consentimiento para la IA.
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);
        var nutricionista = NutricionistaAutorizadoEn(blanda.Id);

        var error = await Assert.ThrowsAsync<AccesoDenegadoException>(() => Inscribir(nutricionista).HandleAsync(
            new InscribirDietaCommand(paciente.Id, blanda.Id), CancellationToken.None));

        Assert.Equal(
            "Un nutricionista solo inscribe a los pacientes que ya atiende y en las dietas en las que está autorizado; la primera inscripción la hace el Admin.",
            error.Message);
        Assert.Equal([renal.Id], paciente.Dietas.Select(d => d.DietaId));
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task El_nutricionista_que_atiende_al_paciente_no_lo_inscribe_en_una_dieta_en_la_que_no_esta_autorizado()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);
        var nutricionista = NutricionistaAutorizadoEn(renal.Id);

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Inscribir(nutricionista).HandleAsync(
            new InscribirDietaCommand(paciente.Id, blanda.Id), CancellationToken.None));

        Assert.Equal([renal.Id], paciente.Dietas.Select(d => d.DietaId));
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Un_paciente_sin_dietas_lo_inscribe_el_Admin_y_no_un_nutricionista()
    {
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();
        var nutricionista = NutricionistaAutorizadoEn(renal.Id);

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Inscribir(nutricionista).HandleAsync(
            new InscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None));
        Assert.Empty(paciente.Dietas);

        await Inscribir(Admin()).HandleAsync(new InscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None);

        Assert.Equal([renal.Id], paciente.Dietas.Select(d => d.DietaId));
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task El_Admin_inscribe_a_cualquier_paciente_en_cualquier_dieta()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);

        await Inscribir(Admin()).HandleAsync(new InscribirDietaCommand(paciente.Id, blanda.Id), CancellationToken.None);

        Assert.Equal([renal.Id, blanda.Id], paciente.Dietas.Select(d => d.DietaId));
    }

    [Fact]
    public async Task Repetir_la_inscripcion_sigue_siendo_idempotente_para_el_nutricionista_que_atiende()
    {
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);

        await Inscribir(NutricionistaAutorizadoEn(renal.Id)).HandleAsync(
            new InscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None);

        Assert.Single(paciente.Dietas);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Repetir_una_inscripcion_en_una_dieta_ajena_tambien_es_403()
    {
        // La idempotencia no se salta la regla: el paciente ya está en la dieta, pero el nutricionista no está
        // autorizado en ella.
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);
        paciente.InscribirDieta(blanda.Id);

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Inscribir(NutricionistaAutorizadoEn(renal.Id)).HandleAsync(
            new InscribirDietaCommand(paciente.Id, blanda.Id), CancellationToken.None));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Un_nutricionista_sin_ficha_o_que_no_existe_no_inscribe(bool sinFicha)
    {
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);
        var identidad = new IdentidadFalsa(RolesUsuario.Nutricionista, sinFicha ? null : Guid.NewGuid());

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Inscribir(identidad).HandleAsync(
            new InscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None));
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Un_paciente_no_se_inscribe_aunque_llegue_al_caso_de_uso()
    {
        // La política de la ruta ya lo deja fuera; el caso de uso tampoco lo deja pasar.
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Inscribir(new IdentidadFalsa(RolesUsuario.Paciente, paciente.Id))
            .HandleAsync(new InscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None));
        Assert.Empty(paciente.Dietas);
    }

    [Theory]
    [InlineData(RolesUsuario.Paciente)]
    [InlineData("Otro")]
    public async Task Solo_cuenta_como_nutricionista_el_token_con_ese_rol(string rol)
    {
        // Aunque el entidad_id del token sea el de un nutricionista que atiende al paciente, sin el rol no pasa.
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);
        var nutricionista = _banco.AgregarNutricionista(renal.Id);

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Inscribir(new IdentidadFalsa(rol, nutricionista.Id))
            .HandleAsync(new InscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None));
        await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => Gestionar(registrar: true, paciente.Id, new IdentidadFalsa(rol, nutricionista.Id)));
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Inscribir_da_404_del_paciente_y_de_la_dieta_antes_que_403()
    {
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();
        var ajeno = NutricionistaAutorizadoEn(Guid.NewGuid());

        var sinPaciente = await Assert.ThrowsAsync<NoEncontradoException>(() => Inscribir(ajeno).HandleAsync(
            new InscribirDietaCommand(Guid.NewGuid(), renal.Id), CancellationToken.None));
        var sinDieta = await Assert.ThrowsAsync<NoEncontradoException>(() => Inscribir(ajeno).HandleAsync(
            new InscribirDietaCommand(paciente.Id, Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("paciente", sinPaciente.Recurso);
        Assert.Equal("dieta", sinDieta.Recurso);
    }

    // ---- Desinscribir ----

    [Fact]
    public async Task Desinscribir_quita_la_inscripcion_y_conserva_las_demas()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(renal.Id);
        paciente.InscribirDieta(blanda.Id);

        await Desinscribir().HandleAsync(new DesinscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None);

        Assert.Equal([blanda.Id], paciente.Dietas.Select(d => d.DietaId));
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Desinscribir_de_una_dieta_en_la_que_no_esta_inscrito_es_404()
    {
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Desinscribir().HandleAsync(
            new DesinscribirDietaCommand(paciente.Id, renal.Id),
            CancellationToken.None));

        Assert.Equal("paciente inscrito en la dieta", error.Recurso);
        Assert.Equal(renal.Id, error.Id);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Desinscribir_a_un_paciente_que_no_existe_es_404()
    {
        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Desinscribir().HandleAsync(
            new DesinscribirDietaCommand(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("paciente", error.Recurso);
    }

    private Menu MenuConServicio(Dieta dieta, Paciente paciente)
    {
        var menu = new Menu(
            Guid.NewGuid(), dieta.Id, Guid.NewGuid(), DateTime.UtcNow.AddDays(-3), 2, true,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoDeDietasFalso.GrupoCereales]);
        menu.Aprobar(_jefa.Id, DateTime.UtcNow.AddDays(-2));
        menu.AsignarPaciente(paciente.Id);
        menu.RegistrarServicio(paciente.Id, Hoy);
        _banco.Menus.Add(menu);
        return menu;
    }

    [Fact]
    public async Task Desinscribir_con_menus_asignados_sigue_funcionando_y_no_borra_asignaciones_ni_servicios()
    {
        var renal = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente("Ana");
        paciente.InscribirDieta(renal.Id);

        var menu = MenuConServicio(renal, paciente);

        await Desinscribir().HandleAsync(new DesinscribirDietaCommand(paciente.Id, renal.Id), CancellationToken.None);

        // 204: no lanza, confirma.
        Assert.DoesNotContain(renal.Id, paciente.Dietas.Select(d => d.DietaId));

        // La asignación y el servicio se conservan (historial intacto).
        var menuDelBanco = _banco.Menus.Single(m => m.Id == menu.Id);
        var asignacion = Assert.Single(menuDelBanco.Asignaciones);
        Assert.Equal(paciente.Id, asignacion.PacienteId);
        Assert.Single(asignacion.Servicios);
        Assert.Equal(Hoy, asignacion.Servicios.Single().FechaServicio);
    }

    // ---- Consentimiento para la IA (#334) ----

    [Fact]
    public async Task Obtener_sin_consentimiento_registrado_lo_devuelve_sin_fecha()
    {
        var paciente = NuevoPaciente();

        var detalle = await Obtener().HandleAsync(new ObtenerPacienteQuery(paciente.Id), CancellationToken.None);

        Assert.NotNull(detalle.ConsentimientoIA);
        Assert.False(detalle.ConsentimientoIA.Otorgado);
        Assert.Null(detalle.ConsentimientoIA.Fecha);
        Assert.Null(detalle.ConsentimientoIA.RegistradoPorUsuarioId);
        Assert.Null(detalle.ConsentimientoIA.RegistradoPorEmail);
    }

    [Fact]
    public async Task Obtener_con_consentimiento_devuelve_la_fecha_y_el_email_del_registrador()
    {
        var usuario = _banco.AgregarUsuario("nutri@example.com");
        var paciente = NuevoPaciente();
        paciente.RegistrarConsentimientoIA(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), usuario.Id);

        var detalle = await Obtener().HandleAsync(new ObtenerPacienteQuery(paciente.Id), CancellationToken.None);

        Assert.True(detalle.ConsentimientoIA!.Otorgado);
        Assert.Equal(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), detalle.ConsentimientoIA.Fecha);
        Assert.Equal(usuario.Id, detalle.ConsentimientoIA.RegistradoPorUsuarioId);
        Assert.Equal("nutri@example.com", detalle.ConsentimientoIA.RegistradoPorEmail);
    }

    [Fact]
    public async Task Obtener_al_paciente_no_le_devuelve_quien_registro_el_consentimiento()
    {
        var usuario = _banco.AgregarUsuario("nutri@example.com");
        var paciente = NuevoPaciente();
        var fecha = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        paciente.RegistrarConsentimientoIA(fecha, usuario.Id);

        var detalle = await Obtener(new IdentidadFalsa(RolesUsuario.Paciente, paciente.Id))
            .HandleAsync(new ObtenerPacienteQuery(paciente.Id), CancellationToken.None);

        Assert.True(detalle.ConsentimientoIA.Otorgado);
        Assert.Equal(fecha, detalle.ConsentimientoIA.Fecha);
        Assert.Null(detalle.ConsentimientoIA.RegistradoPorUsuarioId);
        Assert.Null(detalle.ConsentimientoIA.RegistradoPorEmail);
    }

    [Theory]
    [InlineData(RolesUsuario.Admin)]
    [InlineData(RolesUsuario.Nutricionista)]
    public async Task Obtener_al_personal_le_devuelve_quien_registro_el_consentimiento(string rol)
    {
        var usuario = _banco.AgregarUsuario("nutri@example.com");
        var paciente = NuevoPaciente();
        var fecha = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        paciente.RegistrarConsentimientoIA(fecha, usuario.Id);

        var detalle = await Obtener(new IdentidadFalsa(rol, null))
            .HandleAsync(new ObtenerPacienteQuery(paciente.Id), CancellationToken.None);

        Assert.True(detalle.ConsentimientoIA.Otorgado);
        Assert.Equal(fecha, detalle.ConsentimientoIA.Fecha);
        Assert.Equal(usuario.Id, detalle.ConsentimientoIA.RegistradoPorUsuarioId);
        Assert.Equal("nutri@example.com", detalle.ConsentimientoIA.RegistradoPorEmail);
    }

    [Fact]
    public async Task Registrar_guarda_el_consentimiento_con_el_usuario_y_confirma()
    {
        var paciente = NuevoPaciente();
        var usuario = Guid.NewGuid();

        await Registrar().HandleAsync(new RegistrarConsentimientoIACommand(paciente.Id, usuario), CancellationToken.None);

        Assert.True(paciente.ConsentimientoIA);
        Assert.NotNull(paciente.FechaConsentimientoIA);
        Assert.Equal(usuario, paciente.RegistradoPorUsuarioId);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Revocar_deja_el_consentimiento_en_falso_y_registra_la_revocacion()
    {
        var paciente = NuevoPaciente();
        paciente.RegistrarConsentimientoIA(DateTime.UtcNow, Guid.NewGuid());
        var usuarioQueRevoca = Guid.NewGuid();

        await Revocar().HandleAsync(new RevocarConsentimientoIACommand(paciente.Id, usuarioQueRevoca), CancellationToken.None);

        Assert.False(paciente.ConsentimientoIA);
        Assert.NotNull(paciente.FechaConsentimientoIA);
        Assert.Equal(usuarioQueRevoca, paciente.RegistradoPorUsuarioId);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    // ---- Quién gestiona el consentimiento (#478) ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task El_nutricionista_que_atiende_al_paciente_gestiona_su_consentimiento(bool registrar)
    {
        var dietaA = Guid.NewGuid();
        var dietaB = Guid.NewGuid();
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(dietaA);
        paciente.InscribirDieta(dietaB);
        var nutricionista = NutricionistaAutorizadoEn(Guid.NewGuid(), dietaB);

        await Gestionar(registrar, paciente.Id, nutricionista);

        Assert.Equal(registrar, paciente.ConsentimientoIA);
        Assert.NotNull(paciente.FechaConsentimientoIA);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Un_nutricionista_que_no_atiende_al_paciente_recibe_403_y_no_cambia_nada(bool registrar)
    {
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(Guid.NewGuid());
        var nutricionista = NutricionistaAutorizadoEn(Guid.NewGuid());

        var error = await Assert.ThrowsAsync<AccesoDenegadoException>(() => Gestionar(registrar, paciente.Id, nutricionista));

        Assert.Equal("Solo el Admin y los nutricionistas autorizados en alguna dieta del paciente gestionan su consentimiento para la IA.", error.Message);
        Assert.Null(paciente.FechaConsentimientoIA);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Un_paciente_sin_dietas_no_lo_atiende_ningun_nutricionista_pero_si_el_Admin(bool registrar)
    {
        var paciente = NuevoPaciente();
        var nutricionista = NutricionistaAutorizadoEn(Guid.NewGuid());

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Gestionar(registrar, paciente.Id, nutricionista));
        await Gestionar(registrar, paciente.Id, Admin());

        Assert.Equal(registrar, paciente.ConsentimientoIA);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Un_nutricionista_sin_ficha_o_que_no_existe_recibe_403(bool registrar, bool sinFicha)
    {
        var dieta = Guid.NewGuid();
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(dieta);
        var identidad = new IdentidadFalsa(RolesUsuario.Nutricionista, sinFicha ? null : Guid.NewGuid());

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Gestionar(registrar, paciente.Id, identidad));
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Un_paciente_no_gestiona_el_consentimiento_aunque_llegue_al_caso_de_uso(bool registrar)
    {
        // La política de la ruta ya lo deja fuera; el caso de uso tampoco lo deja pasar.
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(Guid.NewGuid());

        await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => Gestionar(registrar, paciente.Id, new IdentidadFalsa(RolesUsuario.Paciente, paciente.Id)));
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Un_paciente_que_no_existe_es_404_antes_que_403(bool registrar)
    {
        var nutricionista = NutricionistaAutorizadoEn(Guid.NewGuid());

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Gestionar(registrar, Guid.NewGuid(), nutricionista));

        Assert.Equal("paciente", error.Recurso);
    }

    private Task Gestionar(bool registrar, Guid pacienteId, IIdentidadAutenticada identidad)
        => registrar
            ? Registrar(identidad).HandleAsync(new RegistrarConsentimientoIACommand(pacienteId, identidad.UsuarioId), CancellationToken.None)
            : Revocar(identidad).HandleAsync(new RevocarConsentimientoIACommand(pacienteId, identidad.UsuarioId), CancellationToken.None);

    [Fact]
    public async Task Registrar_a_un_paciente_que_no_existe_es_404()
    {
        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Registrar().HandleAsync(
            new RegistrarConsentimientoIACommand(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("paciente", error.Recurso);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Revocar_a_un_paciente_que_no_existe_es_404()
    {
        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Revocar().HandleAsync(
            new RevocarConsentimientoIACommand(Guid.NewGuid(), Guid.NewGuid()),
            CancellationToken.None));

        Assert.Equal("paciente", error.Recurso);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    // ---- DTO ----

    [Fact]
    public void Los_DTO_exponen_sus_datos()
    {
        var sala = new SalaDelPacienteDto(_salaA.Id, "Sala A");
        var dieta = new DietaInscritaDto(Guid.NewGuid(), "Dieta renal");
        var detalle = new PacienteDetalleDto(Guid.NewGuid(), "Ana", 30, sala, [dieta],
            new ConsentimientoIADto(false, null, null, null));

        Assert.Equal(_salaA.Id, sala.Id);
        Assert.Equal("Sala A", sala.Nombre);
        Assert.Equal("Dieta renal", dieta.Nombre);
        Assert.NotEqual(Guid.Empty, dieta.Id);
        Assert.Same(sala, detalle.Sala);
        Assert.Equal([dieta], detalle.Dietas);
    }
}
