using Menus.Application.Comun;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Application.Tests.Comun;
using Menus.Application.Valoraciones;
using Menus.Application.Valoraciones.ListarValoracionesPorDieta;
using Menus.Application.Valoraciones.ListarValoracionesPorPaciente;
using Menus.Application.Valoraciones.ObtenerValoracion;
using Menus.Application.Valoraciones.RegistrarValoracion;
using Menus.Domain;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;
using RevalorizacionesFalso = Menus.Application.Tests.Revalorizaciones.RevalorizacionesFalso;

namespace Menus.Application.Tests.Valoraciones;

/// <summary>Pruebas de los manejadores del #86 contra los datos en memoria.</summary>
public sealed class ManejadoresDeValoracionesTests
{
    private readonly BancoDeDietasFalso _banco = new();
    private readonly ValoracionesFalsas _valoraciones;
    private readonly CacheFalsa _cache = new();
    private readonly RevalorizacionesFalso _revalorizaciones = new();

    public ManejadoresDeValoracionesTests() => _valoraciones = new ValoracionesFalsas(_banco);

    private RegistrarValoracionHandler Registrar(Guid nutricionistaId, bool autorizado = true)
        => new(_banco.MenusRepo, _valoraciones, _banco.UnidadDeTrabajo, new ActorFalso(nutricionistaId), _cache,
            new IdentidadFalsa(RolesUsuario.Nutricionista, nutricionistaId), _banco.NutricionistasRepo);

    /// <summary>El detalle, pedido por un nutricionista salvo que se indique otro rol.</summary>
    private ObtenerValoracionHandler Obtener(string rol = RolesUsuario.Nutricionista, Guid? entidadId = null)
        => new(_valoraciones, Nombres(), new IdentidadFalsa(rol, entidadId ?? Guid.NewGuid()));

    private NombresDeValoraciones Nombres() => new(_banco.NutricionistasRepo, _banco.PacientesRepo);

    private ValoracionNutricional NuevaValoracion(Guid pacienteId)
    {
        var valoracion = new ValoracionNutricional(
            Guid.NewGuid(), Guid.NewGuid(), pacienteId, Guid.NewGuid(), ResultadoNutricional.Normal.Id, DateTime.UtcNow);
        _valoraciones.Valoraciones.Add(valoracion);
        return valoracion;
    }

    private ListarValoracionesPorDietaHandler ListarPorDieta(Guid? nutricionistaId = null)
        => new(_banco.DietasRepo, _valoraciones, Nombres(),
            new IdentidadFalsa(RolesUsuario.Nutricionista, nutricionistaId ?? Guid.NewGuid()), _banco.NutricionistasRepo);

    /// <summary>El manejador, con la identidad de Admin salvo que la prueba pida otra.</summary>
    private ListarValoracionesPorPacienteHandler ListarPorPaciente(string rol = RolesUsuario.Admin, Guid? entidadId = null)
        => new(_banco.PacientesRepo, _banco.MenusRepo, _valoraciones, _revalorizaciones.RevalorizacionesRepo, Nombres(), _cache,
            _banco.NutricionistasRepo, new IdentidadFalsa(rol, entidadId ?? Guid.NewGuid()));

    /// <summary>Una revalorización de la valoración, pendiente o ya atendida (#497).</summary>
    private void Revalorizar(ValoracionNutricional valoracion, bool atendida)
    {
        if (!_revalorizaciones.Valoraciones.Contains(valoracion))
        {
            _revalorizaciones.Valoraciones.Add(valoracion);
        }

        var revalorizacion = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, Guid.NewGuid(), valoracion.Id);
        if (atendida)
        {
            revalorizacion.RegistrarValoracionGenerada(Guid.NewGuid());
        }

        _revalorizaciones.Revalorizaciones.Add(revalorizacion);
    }

    /// <summary>Un nutricionista y un paciente registrados, y una valoración del primero sobre el segundo.</summary>
    private (Nutricionista Nutricionista, Paciente Paciente, ValoracionNutricional Valoracion) ValoracionConNombres(
        Guid? dietaId = null)
    {
        var nutricionista = new Nutricionista(Guid.NewGuid(), "Lucía Pérez", Guid.NewGuid());
        var paciente = new Paciente(Guid.NewGuid(), "Ana Gómez", 30, Guid.NewGuid());
        _banco.Nutricionistas.Add(nutricionista);
        _banco.Pacientes.Add(paciente);
        var menuId = dietaId is { } dieta ? NuevoMenuAsignado(dieta, paciente.Id).Id : Guid.NewGuid();
        var valoracion = new ValoracionNutricional(
            Guid.NewGuid(), menuId, paciente.Id, nutricionista.Id, ResultadoNutricional.Buena.Id, DateTime.UtcNow);
        _valoraciones.Valoraciones.Add(valoracion);
        return (nutricionista, paciente, valoracion);
    }

    /// <summary>Un menú final de la dieta, ya asignado al paciente (la asignación que evalúa la valoración).</summary>
    private Menu NuevoMenuAsignado(Guid dietaId, Guid pacienteId, DateTime? fechaCreacion = null)
    {
        var menu = new Menu(
            Guid.NewGuid(), dietaId, Guid.NewGuid(), fechaCreacion ?? DateTime.UtcNow.AddDays(-2), 1, true,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoDeDietasFalso.GrupoCereales]);
        menu.Aprobar(Guid.NewGuid(), menu.FechaCreacion.AddHours(1));
        menu.AsignarPaciente(pacienteId);
        _banco.Menus.Add(menu);
        return menu;
    }

    // ---- Registrar ----

    [Fact]
    public async Task Registrar_crea_la_valoracion_con_el_actor_como_nutricionista_y_confirma()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = _banco.AgregarNutricionista(dieta.Id);
        var paciente = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(paciente);
        var menu = NuevoMenuAsignado(dieta.Id, paciente.Id);

        var creada = await Registrar(nutricionista.Id).HandleAsync(
            new RegistrarValoracionCommand(menu.Id, paciente.Id, ResultadoNutricional.Buena.Id),
            CancellationToken.None);

        var valoracion = Assert.Single(_valoraciones.Valoraciones);
        Assert.Equal(creada.Id, valoracion.Id);
        Assert.Equal(menu.Id, valoracion.MenuId);
        Assert.Equal(paciente.Id, valoracion.PacienteId);
        Assert.Equal(nutricionista.Id, valoracion.NutricionistaId);
        Assert.Equal(ResultadoNutricional.Buena.Id, valoracion.ResultadoNutricionalId);
        Assert.Equal(DateTimeKind.Utc, valoracion.FechaValoracion.Kind);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Registrar_sobre_un_menu_que_no_existe_es_404()
    {
        var menuInexistente = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Registrar(Guid.NewGuid()).HandleAsync(
            new RegistrarValoracionCommand(menuInexistente, Guid.NewGuid(), ResultadoNutricional.Buena.Id),
            CancellationToken.None));

        Assert.Equal("menú", error.Recurso);
        Assert.Equal(menuInexistente, error.Id);
        Assert.Empty(_valoraciones.Valoraciones);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Registrar_sin_que_el_paciente_tenga_el_menu_asignado_es_404()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var otroPaciente = Guid.NewGuid();
        var menu = NuevoMenuAsignado(dieta.Id, otroPaciente);
        var pacienteSinAsignar = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => Registrar(Guid.NewGuid()).HandleAsync(
            new RegistrarValoracionCommand(menu.Id, pacienteSinAsignar, ResultadoNutricional.Buena.Id),
            CancellationToken.None));

        Assert.Equal("asignación", error.Recurso);
        Assert.Empty(_valoraciones.Valoraciones);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    // ---- Obtener ----

    [Fact]
    public async Task Obtener_devuelve_el_resultado_expandido()
    {
        var valoracion = new ValoracionNutricional(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ResultadoNutricional.Excelente.Id, DateTime.UtcNow);
        _valoraciones.Valoraciones.Add(valoracion);

        var detalle = await Obtener().HandleAsync(new ObtenerValoracionQuery(valoracion.Id), CancellationToken.None);

        Assert.Equal(valoracion.Id, detalle.Id);
        Assert.Equal(valoracion.MenuId, detalle.MenuId);
        Assert.Equal(valoracion.PacienteId, detalle.PacienteId);
        Assert.Equal(valoracion.NutricionistaId, detalle.NutricionistaId);
        Assert.Equal(ResultadoNutricional.Excelente.Id, detalle.Resultado.Id);
        Assert.Equal("Excelente", detalle.Resultado.Nombre);
        Assert.Equal(5, detalle.Resultado.Valor);
    }

    [Fact]
    public async Task Obtener_incluye_el_nombre_del_nutricionista_y_del_paciente()
    {
        var (_, _, valoracion) = ValoracionConNombres();

        var detalle = await Obtener().HandleAsync(new ObtenerValoracionQuery(valoracion.Id), CancellationToken.None);

        Assert.Equal(valoracion.FechaValoracion, detalle.FechaValoracion);
        Assert.Equal("Lucía Pérez", detalle.NombreNutricionista);
        Assert.Equal("Ana Gómez", detalle.NombrePaciente);
    }

    [Fact]
    public async Task Obtener_sin_nutricionista_ni_paciente_registrados_deja_los_nombres_vacios()
    {
        var valoracion = NuevaValoracion(Guid.NewGuid());

        var detalle = await Obtener().HandleAsync(new ObtenerValoracionQuery(valoracion.Id), CancellationToken.None);

        Assert.Equal(string.Empty, detalle.NombreNutricionista);
        Assert.Equal(string.Empty, detalle.NombrePaciente);
    }

    [Fact]
    public async Task Obtener_una_valoracion_que_no_existe_es_404()
    {
        var id = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(
            () => Obtener().HandleAsync(new ObtenerValoracionQuery(id), CancellationToken.None));

        Assert.Equal("valoración", error.Recurso);
        Assert.Equal(id, error.Id);
    }

    // ---- Quién ve el detalle (#285) ----

    [Fact]
    public async Task Obtener_el_paciente_valorado_ve_su_valoracion()
    {
        var paciente = Guid.NewGuid();
        var valoracion = NuevaValoracion(paciente);

        var detalle = await Obtener(RolesUsuario.Paciente, paciente)
            .HandleAsync(new ObtenerValoracionQuery(valoracion.Id), CancellationToken.None);

        Assert.Equal(valoracion.Id, detalle.Id);
    }

    [Fact]
    public async Task Obtener_el_administrador_ve_cualquier_valoracion()
    {
        var valoracion = NuevaValoracion(Guid.NewGuid());

        var detalle = await Obtener(RolesUsuario.Admin)
            .HandleAsync(new ObtenerValoracionQuery(valoracion.Id), CancellationToken.None);

        Assert.Equal(valoracion.Id, detalle.Id);
    }

    [Fact]
    public async Task Obtener_otro_paciente_lanza_AccesoDenegado()
    {
        var valoracion = NuevaValoracion(Guid.NewGuid());

        await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => Obtener(RolesUsuario.Paciente, Guid.NewGuid())
                .HandleAsync(new ObtenerValoracionQuery(valoracion.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Obtener_un_paciente_sin_entidad_en_el_token_lanza_AccesoDenegado()
    {
        var valoracion = NuevaValoracion(Guid.NewGuid());
        var handler = new ObtenerValoracionHandler(_valoraciones, Nombres(), new IdentidadFalsa(RolesUsuario.Paciente, null));

        await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => handler.HandleAsync(new ObtenerValoracionQuery(valoracion.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Obtener_una_valoracion_que_no_existe_es_404_antes_que_403()
        => await Assert.ThrowsAsync<NoEncontradoException>(
            () => Obtener(RolesUsuario.Paciente, Guid.NewGuid())
                .HandleAsync(new ObtenerValoracionQuery(Guid.NewGuid()), CancellationToken.None));

    // ---- ListarPorDieta ----

    [Fact]
    public async Task ListarPorDieta_devuelve_las_de_todos_sus_pacientes_de_la_mas_reciente_a_la_mas_antigua()
    {
        var renal = _banco.Agregar("Dieta renal");
        var otra = _banco.Agregar("Dieta blanda");
        var ana = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        var beto = new Paciente(Guid.NewGuid(), "Beto", 40, Guid.NewGuid());
        _banco.Pacientes.AddRange([ana, beto]);
        var menuDeAna = NuevoMenuAsignado(renal.Id, ana.Id, DateTime.UtcNow.AddDays(-10));
        var menuDeBeto = NuevoMenuAsignado(renal.Id, beto.Id, DateTime.UtcNow.AddDays(-9));
        var menuDeOtraDieta = NuevoMenuAsignado(otra.Id, ana.Id, DateTime.UtcNow.AddDays(-8));
        var nutricionista = _banco.AgregarNutricionista(renal.Id);

        var antigua = new ValoracionNutricional(
            Guid.NewGuid(), menuDeAna.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.Normal.Id,
            DateTime.UtcNow.AddHours(-2));
        var reciente = new ValoracionNutricional(
            Guid.NewGuid(), menuDeBeto.Id, beto.Id, Guid.NewGuid(), ResultadoNutricional.Buena.Id,
            DateTime.UtcNow.AddHours(-1));
        var deOtraDieta = new ValoracionNutricional(
            Guid.NewGuid(), menuDeOtraDieta.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.MuyMala.Id,
            DateTime.UtcNow);
        _valoraciones.Valoraciones.AddRange([antigua, reciente, deOtraDieta]);

        var resultado = await ListarPorDieta(nutricionista.Id).HandleAsync(new ListarValoracionesPorDietaQuery(renal.Id), CancellationToken.None);

        Assert.Equal([reciente.Id, antigua.Id], resultado.Select(v => v.Id));
    }

    [Fact]
    public async Task ListarPorDieta_incluye_el_nombre_del_nutricionista_y_del_paciente()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = _banco.AgregarNutricionista(dieta.Id);
        ValoracionConNombres(dieta.Id);

        var resultado = await ListarPorDieta(nutricionista.Id).HandleAsync(new ListarValoracionesPorDietaQuery(dieta.Id), CancellationToken.None);

        var valoracion = Assert.Single(resultado);
        Assert.Equal("Lucía Pérez", valoracion.NombreNutricionista);
        Assert.Equal("Ana Gómez", valoracion.NombrePaciente);
    }

    [Fact]
    public async Task ListarPorDieta_de_una_dieta_que_no_existe_es_404()
    {
        var id = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => ListarPorDieta().HandleAsync(
            new ListarValoracionesPorDietaQuery(id), CancellationToken.None));

        Assert.Equal("dieta", error.Recurso);
        Assert.Equal(id, error.Id);
    }

    // ---- ListarPorPaciente ----

    [Fact]
    public async Task ListarPorPaciente_devuelve_las_de_todas_sus_dietas_de_la_mas_reciente_a_la_mas_antigua()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var ana = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        var otroPaciente = new Paciente(Guid.NewGuid(), "Beto", 40, Guid.NewGuid());
        _banco.Pacientes.AddRange([ana, otroPaciente]);
        var menuRenal = NuevoMenuAsignado(renal.Id, ana.Id, DateTime.UtcNow.AddDays(-10));
        var menuBlanda = NuevoMenuAsignado(blanda.Id, ana.Id, DateTime.UtcNow.AddDays(-9));
        var menuDeOtro = NuevoMenuAsignado(renal.Id, otroPaciente.Id, DateTime.UtcNow.AddDays(-8));

        var antigua = new ValoracionNutricional(
            Guid.NewGuid(), menuRenal.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.Normal.Id,
            DateTime.UtcNow.AddHours(-2));
        var reciente = new ValoracionNutricional(
            Guid.NewGuid(), menuBlanda.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.Buena.Id,
            DateTime.UtcNow.AddHours(-1));
        var deOtroPaciente = new ValoracionNutricional(
            Guid.NewGuid(), menuDeOtro.Id, otroPaciente.Id, Guid.NewGuid(), ResultadoNutricional.MuyMala.Id,
            DateTime.UtcNow);
        _valoraciones.Valoraciones.AddRange([antigua, reciente, deOtroPaciente]);

        var resultado = await ListarPorPaciente().HandleAsync(
            new ListarValoracionesPorPacienteQuery(ana.Id), CancellationToken.None);

        Assert.Equal([reciente.Id, antigua.Id], resultado.Select(v => v.Id));
    }

    [Fact]
    public async Task ListarPorPaciente_incluye_el_nombre_del_nutricionista_y_del_paciente()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var (_, paciente, _) = ValoracionConNombres(dieta.Id);

        var resultado = await ListarPorPaciente().HandleAsync(
            new ListarValoracionesPorPacienteQuery(paciente.Id), CancellationToken.None);

        var valoracion = Assert.Single(resultado);
        Assert.Equal("Lucía Pérez", valoracion.NombreNutricionista);
        Assert.Equal("Ana Gómez", valoracion.NombrePaciente);
    }

    [Fact]
    public async Task ListarPorPaciente_marca_las_que_tienen_una_revalorizacion_pendiente()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var (_, paciente, pendiente) = ValoracionConNombres(dieta.Id);
        var atendida = new ValoracionNutricional(
            Guid.NewGuid(), pendiente.MenuId, paciente.Id, pendiente.NutricionistaId, ResultadoNutricional.Normal.Id,
            DateTime.UtcNow.AddHours(-1));
        var sinRevalorizar = new ValoracionNutricional(
            Guid.NewGuid(), pendiente.MenuId, paciente.Id, pendiente.NutricionistaId, ResultadoNutricional.Mala.Id,
            DateTime.UtcNow.AddHours(-2));
        _valoraciones.Valoraciones.AddRange([atendida, sinRevalorizar]);
        Revalorizar(pendiente, atendida: true);
        Revalorizar(pendiente, atendida: false);
        Revalorizar(atendida, atendida: true);

        var resultado = await ListarPorPaciente().HandleAsync(
            new ListarValoracionesPorPacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Equal(
            [(pendiente.Id, true), (atendida.Id, false), (sinRevalorizar.Id, false)],
            resultado.Select(v => (v.Id, v.RevalorizacionPendiente)));
    }

    [Fact]
    public async Task ListarPorPaciente_de_un_paciente_que_no_existe_es_404()
    {
        var id = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => ListarPorPaciente().HandleAsync(
            new ListarValoracionesPorPacienteQuery(id), CancellationToken.None));

        Assert.Equal("paciente", error.Recurso);
        Assert.Equal(id, error.Id);
    }

    // ---- RF-07: el nutricionista solo ve las valoraciones de las dietas que atiende ----

    [Fact]
    public async Task ListarPorPaciente_el_nutricionista_ve_solo_las_de_las_dietas_que_atiende()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var ana = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(ana);
        var menuRenal = NuevoMenuAsignado(renal.Id, ana.Id, DateTime.UtcNow.AddDays(-10));
        var menuBlanda = NuevoMenuAsignado(blanda.Id, ana.Id, DateTime.UtcNow.AddDays(-9));
        var nutricionista = _banco.AgregarNutricionista(renal.Id); // autorizado solo en renal

        var vRenal = new ValoracionNutricional(
            Guid.NewGuid(), menuRenal.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.Normal.Id,
            DateTime.UtcNow.AddHours(-2));
        var vBlanda = new ValoracionNutricional(
            Guid.NewGuid(), menuBlanda.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.Buena.Id,
            DateTime.UtcNow.AddHours(-1));
        _valoraciones.Valoraciones.AddRange([vRenal, vBlanda]);

        var resultado = await ListarPorPaciente(RolesUsuario.Nutricionista, nutricionista.Id)
            .HandleAsync(new ListarValoracionesPorPacienteQuery(ana.Id), CancellationToken.None);

        Assert.Single(resultado);
        Assert.Equal(vRenal.Id, resultado[0].Id);
        // Se cachea la lista completa del paciente (igual para todos) y el filtro se aplica después (RNF-01).
        Assert.Equal(1, _cache.Escrituras);
        var cacheada = await _cache.ObtenerAsync<List<ValoracionDto>>(
            CacheDeValoracionesRecientes.Clave(ana.Id), CancellationToken.None);
        Assert.Equal(2, cacheada!.Count);
    }

    [Fact]
    public async Task ListarPorPaciente_el_nutricionista_filtra_la_lista_cacheada_sin_leer_valoraciones()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var ana = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(ana);
        var menuRenal = NuevoMenuAsignado(renal.Id, ana.Id, DateTime.UtcNow.AddDays(-10));
        var menuBlanda = NuevoMenuAsignado(blanda.Id, ana.Id, DateTime.UtcNow.AddDays(-9));
        var nutricionista = _banco.AgregarNutricionista(renal.Id);
        var deRenal = new ValoracionDto(Guid.NewGuid(), menuRenal.Id, ana.Id, Guid.NewGuid(),
            ResultadoNutricionalDto.Desde(ResultadoNutricional.Normal), DateTime.UtcNow, "N", "Ana");
        var deBlanda = deRenal with { Id = Guid.NewGuid(), MenuId = menuBlanda.Id };
        await _cache.GuardarAsync(
            CacheDeValoracionesRecientes.Clave(ana.Id), new List<ValoracionDto> { deBlanda, deRenal }, TimeSpan.FromHours(1));

        var resultado = await ListarPorPaciente(RolesUsuario.Nutricionista, nutricionista.Id)
            .HandleAsync(new ListarValoracionesPorPacienteQuery(ana.Id), CancellationToken.None);

        Assert.Equal([deRenal.Id], resultado.Select(v => v.Id));
    }

    [Fact]
    public async Task ListarPorPaciente_el_nutricionista_sin_dietas_obtiene_lista_vacia()
    {
        var renal = _banco.Agregar("Dieta renal");
        var ana = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(ana);
        var menuRenal = NuevoMenuAsignado(renal.Id, ana.Id);
        var nutricionista = _banco.AgregarNutricionista(); // sin dietas autorizadas

        var v = new ValoracionNutricional(
            Guid.NewGuid(), menuRenal.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.Normal.Id, DateTime.UtcNow);
        _valoraciones.Valoraciones.Add(v);

        var resultado = await ListarPorPaciente(RolesUsuario.Nutricionista, nutricionista.Id)
            .HandleAsync(new ListarValoracionesPorPacienteQuery(ana.Id), CancellationToken.None);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task ListarPorPaciente_el_admin_ve_todas_las_dietas()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var ana = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(ana);
        var menuRenal = NuevoMenuAsignado(renal.Id, ana.Id, DateTime.UtcNow.AddDays(-10));
        var menuBlanda = NuevoMenuAsignado(blanda.Id, ana.Id, DateTime.UtcNow.AddDays(-9));
        var vRenal = new ValoracionNutricional(
            Guid.NewGuid(), menuRenal.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.Normal.Id,
            DateTime.UtcNow.AddHours(-2));
        var vBlanda = new ValoracionNutricional(
            Guid.NewGuid(), menuBlanda.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.Buena.Id,
            DateTime.UtcNow.AddHours(-1));
        _valoraciones.Valoraciones.AddRange([vRenal, vBlanda]);

        var resultado = await ListarPorPaciente()
            .HandleAsync(new ListarValoracionesPorPacienteQuery(ana.Id), CancellationToken.None);

        Assert.Equal([vBlanda.Id, vRenal.Id], resultado.Select(v => v.Id));
    }

    [Fact]
    public async Task ListarPorPaciente_una_valoracion_de_un_menu_no_asignado_al_paciente_no_aparece()
    {
        var renal = _banco.Agregar("Dieta renal");
        var ana = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(ana);
        NuevoMenuAsignado(renal.Id, ana.Id);
        var menuOtro = NuevoMenuAsignado(renal.Id, Guid.NewGuid()); // asignado a otro paciente
        var nutricionista = _banco.AgregarNutricionista(renal.Id);

        var v = new ValoracionNutricional(
            Guid.NewGuid(), menuOtro.Id, ana.Id, Guid.NewGuid(), ResultadoNutricional.Normal.Id, DateTime.UtcNow);
        _valoraciones.Valoraciones.Add(v);

        var resultado = await ListarPorPaciente(RolesUsuario.Nutricionista, nutricionista.Id)
            .HandleAsync(new ListarValoracionesPorPacienteQuery(ana.Id), CancellationToken.None);

        Assert.Empty(resultado);
    }

    // ---- Caché (#101) ----

    [Fact]
    public async Task ListarPorPaciente_guarda_el_resultado_en_cache()
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(paciente);

        await ListarPorPaciente().HandleAsync(new ListarValoracionesPorPacienteQuery(paciente.Id), CancellationToken.None);

        Assert.Equal(1, _cache.Escrituras);
    }

    [Fact]
    public async Task ListarPorPaciente_devuelve_el_valor_cacheado_sin_tocar_los_repositorios()
    {
        var pacienteId = Guid.NewGuid();
        var cacheada = new List<ValoracionDto>
        {
            new(Guid.NewGuid(), Guid.NewGuid(), pacienteId, Guid.NewGuid(),
                new ResultadoNutricionalDto(ResultadoNutricional.Buena.Id, "Buena", 4), DateTime.UtcNow,
                "Lucía Pérez", "Ana Gómez"),
        };
        await _cache.GuardarAsync(
            CacheDeValoracionesRecientes.Clave(pacienteId), cacheada, TimeSpan.FromHours(1));

        var resultado = await ListarPorPaciente().HandleAsync(
            new ListarValoracionesPorPacienteQuery(pacienteId), CancellationToken.None);

        Assert.Same(cacheada, resultado);
    }

    [Fact]
    public async Task Registrar_invalida_la_cache_de_valoraciones_recientes_del_paciente()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = _banco.AgregarNutricionista(dieta.Id);
        var paciente = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(paciente);
        var menu = NuevoMenuAsignado(dieta.Id, paciente.Id);
        var clave = CacheDeValoracionesRecientes.Clave(paciente.Id);
        await _cache.GuardarAsync(clave, new List<ValoracionDto>(), TimeSpan.FromHours(1));

        await Registrar(nutricionista.Id).HandleAsync(
            new RegistrarValoracionCommand(menu.Id, paciente.Id, ResultadoNutricional.Buena.Id), CancellationToken.None);

        Assert.Null(await _cache.ObtenerAsync<List<ValoracionDto>>(clave, CancellationToken.None));
    }

    // ---- RF-07: autorización por dieta en valoraciones ----

    [Fact]
    public async Task Registrar_exitoso_quando_el_nutricionista_esta_autorizado_para_la_dieta()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = _banco.AgregarNutricionista(dieta.Id);
        var paciente = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(paciente);
        var menu = NuevoMenuAsignado(dieta.Id, paciente.Id);

        var creada = await Registrar(nutricionista.Id).HandleAsync(
            new RegistrarValoracionCommand(menu.Id, paciente.Id, ResultadoNutricional.Buena.Id),
            CancellationToken.None);

        var valoracion = Assert.Single(_valoraciones.Valoraciones);
        Assert.Equal(nutricionista.Id, valoracion.NutricionistaId);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Registrar_403_quando_el_nutricionista_no_esta_autorizado_para_la_dieta()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var paciente = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        _banco.Pacientes.Add(paciente);
        var menu = NuevoMenuAsignado(dieta.Id, paciente.Id);
        var intruso = Guid.NewGuid(); // no está en el banco de nutricionistas

        var error = await Assert.ThrowsAsync<AccesoDenegadoException>(() => Registrar(intruso).HandleAsync(
            new RegistrarValoracionCommand(menu.Id, paciente.Id, ResultadoNutricional.Buena.Id),
            CancellationToken.None));

        Assert.Equal(MensajeEsperado, error.Message);
        Assert.Empty(_valoraciones.Valoraciones);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task ListarPorDieta_exitoso_quando_el_nutricionista_esta_autorizado()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var nutricionista = _banco.AgregarNutricionista(dieta.Id);
        ValoracionConNombres(dieta.Id);

        var resultado = await ListarPorDieta(nutricionista.Id).HandleAsync(
            new ListarValoracionesPorDietaQuery(dieta.Id), CancellationToken.None);

        Assert.Single(resultado);
    }

    [Fact]
    public async Task ListarPorDieta_403_quando_el_nutricionista_no_esta_autorizado()
    {
        var dieta = _banco.Agregar("Dieta renal");
        ValoracionConNombres(dieta.Id);
        var intruso = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<AccesoDenegadoException>(() => ListarPorDieta(intruso).HandleAsync(
            new ListarValoracionesPorDietaQuery(dieta.Id), CancellationToken.None));

        Assert.Equal(MensajeEsperado, error.Message);
    }

    [Fact]
    public async Task ListarPorDieta_el_admin_lista_cualquier_dieta()
    {
        var dieta = _banco.Agregar("Dieta renal");
        ValoracionConNombres(dieta.Id);

        // Admin pasa: el helper solo restringe al nutricionista.
        var admin = new ListarValoracionesPorDietaHandler(_banco.DietasRepo, _valoraciones, Nombres(),
            new IdentidadFalsa(RolesUsuario.Admin, null), _banco.NutricionistasRepo);
        var porAdmin = await admin.HandleAsync(new ListarValoracionesPorDietaQuery(dieta.Id), CancellationToken.None);
        Assert.Single(porAdmin);
    }

    [Fact]
    public async Task ListarPorDieta_dieta_inexistente_devuelve_404_antes_que_403()
    {
        var id = Guid.NewGuid();
        var intruso = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<NoEncontradoException>(() => ListarPorDieta(intruso).HandleAsync(
            new ListarValoracionesPorDietaQuery(id), CancellationToken.None));

        Assert.Equal("dieta", error.Recurso);
    }

    private const string MensajeEsperado = "Solo puedes acceder a las dietas en las que estás autorizado.";
}
