using Menus.Application.Comun;
using Menus.Application.Revalorizaciones.ListarPendientes;
using Menus.Application.Revalorizaciones.RegistrarResultadoRevalorizacion;
using Menus.Application.Revalorizaciones.SolicitarRevalorizacion;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Comun;
using Menus.Application.Tests.Revalorizaciones;
using Menus.Application.Valoraciones;
using Menus.Domain;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Tests.Revalorizaciones;

/// <summary>Pruebas de los manejadores del flujo de revalorización (#87) contra el banco en memoria.</summary>
public sealed class ManejadoresDeRevalorizacionesTests
{
    private readonly RevalorizacionesFalso _banco = new();
    private readonly CacheFalsa _cache = new();

    /// <summary>El manejador de la solicitud, con la identidad de un paciente: por defecto, el de la valoración revisada.</summary>
    private SolicitarRevalorizacionHandler Solicitar(string rol = RolesUsuario.Paciente, Guid? entidadId = null)
        => new(_banco.RevalorizacionesRepo, _banco.ValoracionesRepo, _banco.NutricionistasRepo, _banco.UnidadDeTrabajo,
            new IdentidadFalsa(rol, entidadId ?? RevalorizacionesFalso.Paciente), _cache);

    /// <summary>El listado de pendientes, pedido por el nutricionista <paramref name="entidadId"/>.</summary>
    private ListarRevalorizacionesPendientesHandler Pendientes(Guid entidadId)
        => new(_banco.RevalorizacionesRepo, _banco.NutricionistasRepo, new IdentidadFalsa(RolesUsuario.Nutricionista, entidadId));

    private ObtenerRevalorizacionHandler Obtener(string rol, Guid? entidadId)
        => new(_banco.RevalorizacionesRepo, _banco.ValoracionesRepo, new IdentidadFalsa(rol, entidadId));

    private Revalorizacion NuevaRevalorizacion()
    {
        var revalorizacion = new Revalorizacion(
            Guid.NewGuid(), DateTime.UtcNow, RevalorizacionesFalso.NutricionistaEjecutor, RevalorizacionesFalso.ValoracionRevisada);
        _banco.Revalorizaciones.Add(revalorizacion);
        return revalorizacion;
    }

    // ---- SolicitarRevalorizacion ----

    [Fact]
    public async Task Solicitar_crea_revalorizacion_con_resultado_nulo_y_nutricionista_indicado_y_confirma()
    {
        _banco.Sembrar();
        var comando = new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, RevalorizacionesFalso.NutricionistaEjecutor);
        var handler = Solicitar();

        var creado = await handler.HandleAsync(comando, CancellationToken.None);

        var revalorizacion = Assert.Single(_banco.Revalorizaciones);
        Assert.Equal(creado.Id, revalorizacion.Id);
        Assert.Null(revalorizacion.ValoracionGeneradaId);
        Assert.Equal(RevalorizacionesFalso.NutricionistaEjecutor, revalorizacion.NutricionistaId);
        Assert.Equal(RevalorizacionesFalso.ValoracionRevisada, revalorizacion.ValoracionRevisadaId);
        Assert.Equal(DateTimeKind.Utc, revalorizacion.FechaSolicitud.Kind);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    // ---- Una sola revalorización pendiente por valoración (RS-20, #497) ----

    [Fact]
    public async Task Solicitar_invalida_la_cache_de_valoraciones_del_paciente()
    {
        // Las valoraciones del paciente dicen cuáles tienen una revalorización pendiente (#497)
        _banco.Sembrar();
        var clave = CacheDeValoracionesRecientes.Clave(RevalorizacionesFalso.Paciente);
        await _cache.GuardarAsync(clave, new List<ValoracionDto>(), TimeSpan.FromHours(1));
        var comando = new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, RevalorizacionesFalso.NutricionistaEjecutor);

        await Solicitar().HandleAsync(comando, CancellationToken.None);

        Assert.Null(await _cache.ObtenerAsync<List<ValoracionDto>>(clave, CancellationToken.None));
    }

    [Fact]
    public async Task Solicitar_con_una_pendiente_de_la_misma_valoracion_lanza_RS_20_sin_guardar()
    {
        _banco.Sembrar();
        var pendiente = NuevaRevalorizacion();

        var error = await Assert.ThrowsAsync<ReglaDeNegocioException>(() => Solicitar().HandleAsync(
            new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, RevalorizacionesFalso.NutricionistaOtro),
            CancellationToken.None));

        Assert.Equal("RS-20", error.Regla);
        Assert.Equal("Ya hay una revalorización pendiente de esta valoración.", error.Message);
        Assert.Equal([pendiente], _banco.Revalorizaciones);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Solicitar_despues_de_atendida_la_anterior_crea_otra()
    {
        // Una valoración puede revisarse varias veces: el límite es una pendiente a la vez.
        _banco.Sembrar();
        NuevaRevalorizacion().RegistrarValoracionGenerada(Guid.NewGuid());

        var creado = await Solicitar().HandleAsync(
            new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, RevalorizacionesFalso.NutricionistaEjecutor),
            CancellationToken.None);

        Assert.Equal(2, _banco.Revalorizaciones.Count);
        Assert.Null(_banco.Revalorizaciones.Single(r => r.Id == creado.Id).ValoracionGeneradaId);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Solicitar_con_una_pendiente_de_otra_valoracion_si_entra()
    {
        _banco.Sembrar();
        _banco.Revalorizaciones.Add(new Revalorizacion(
            Guid.NewGuid(), DateTime.UtcNow, RevalorizacionesFalso.NutricionistaEjecutor, Guid.NewGuid()));

        await Solicitar().HandleAsync(
            new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, RevalorizacionesFalso.NutricionistaEjecutor),
            CancellationToken.None);

        Assert.Equal(2, _banco.Revalorizaciones.Count);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Solicitar_la_de_otro_paciente_con_una_pendiente_da_403_y_no_revela_que_esta_pendiente()
    {
        _banco.Sembrar();
        NuevaRevalorizacion();

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Solicitar(entidadId: Guid.NewGuid()).HandleAsync(
            new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, RevalorizacionesFalso.NutricionistaEjecutor),
            CancellationToken.None));
    }

    [Fact]
    public async Task Solicitar_con_valoracion_inexistente_lanza_NoEncontrado_sin_confirmar()
    {
        _banco.Sembrar();
        var comando = new SolicitarRevalorizacionCommand(Guid.NewGuid(), RevalorizacionesFalso.NutricionistaEjecutor);
        var handler = Solicitar();

        var ex = await Assert.ThrowsAsync<NoEncontradoException>(() => handler.HandleAsync(comando, CancellationToken.None));

        Assert.Equal("valoración", ex.Recurso);
        Assert.Empty(_banco.Revalorizaciones);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Solicitar_con_nutricionista_inexistente_lanza_NoEncontrado_sin_confirmar()
    {
        _banco.Sembrar();
        var comando = new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, Guid.NewGuid());
        var handler = Solicitar();

        var ex = await Assert.ThrowsAsync<NoEncontradoException>(() => handler.HandleAsync(comando, CancellationToken.None));

        Assert.Equal("nutricionista", ex.Recurso);
        Assert.Empty(_banco.Revalorizaciones);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    // ---- RegistrarResultadoRevalorizacion ----

    [Fact]
    public async Task RegistrarResultado_el_ejecutor_crea_valoracion_con_misma_asignacion_y_nutricionista_actor_y_enlaza_e_invalida_cache()
    {
        _banco.Sembrar();

        // Crear una revalorización pendiente
        var revalorizacion = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, RevalorizacionesFalso.NutricionistaEjecutor, RevalorizacionesFalso.ValoracionRevisada);
        _banco.Revalorizaciones.Add(revalorizacion);

        var comando = new RegistrarResultadoRevalorizacionCommand(revalorizacion.Id, ResultadoNutricional.Buena.Id);
        var handler = new RegistrarResultadoRevalorizacionHandler(_banco.RevalorizacionesRepo, _banco.ValoracionesRepo, _banco.UnidadDeTrabajo, new ActorFalso(RevalorizacionesFalso.NutricionistaEjecutor), new CacheFalso());

        var creado = await handler.HandleAsync(comando, CancellationToken.None);

        // Se crea la nueva valoración
        var nuevaValoracion = Assert.Single(_banco.Valoraciones, v => v.Id != RevalorizacionesFalso.ValoracionRevisada);
        Assert.Equal(creado.Id, nuevaValoracion.Id);
        Assert.Equal(RevalorizacionesFalso.Menu, nuevaValoracion.MenuId); // RS-10: misma asignación
        Assert.Equal(RevalorizacionesFalso.Paciente, nuevaValoracion.PacienteId); // RS-10: misma asignación
        Assert.Equal(RevalorizacionesFalso.NutricionistaEjecutor, nuevaValoracion.NutricionistaId); // RS-10: emitida por el ejecutor
        Assert.Equal(ResultadoNutricional.Buena.Id, nuevaValoracion.ResultadoNutricionalId);
        Assert.Equal(DateTimeKind.Utc, nuevaValoracion.FechaValoracion.Kind);

        // La revalorización queda enlazada
        Assert.Equal(nuevaValoracion.Id, revalorizacion.ValoracionGeneradaId);

        // Se confirma una vez
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task RegistrarResultado_con_revalorizacion_inexistente_lanza_NoEncontrado()
    {
        _banco.Sembrar();
        var comando = new RegistrarResultadoRevalorizacionCommand(Guid.NewGuid(), ResultadoNutricional.Buena.Id);
        var handler = new RegistrarResultadoRevalorizacionHandler(_banco.RevalorizacionesRepo, _banco.ValoracionesRepo, _banco.UnidadDeTrabajo, new ActorFalso(RevalorizacionesFalso.NutricionistaEjecutor), new CacheFalso());

        await Assert.ThrowsAsync<NoEncontradoException>(() => handler.HandleAsync(comando, CancellationToken.None));
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task RegistrarResultado_con_valoracion_revisada_inexistente_lanza_NoEncontrado()
    {
        _banco.Sembrar();
        var revalorizacion = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, RevalorizacionesFalso.NutricionistaEjecutor, Guid.NewGuid()); // Valoración revisada inexistente
        _banco.Revalorizaciones.Add(revalorizacion);

        var comando = new RegistrarResultadoRevalorizacionCommand(revalorizacion.Id, ResultadoNutricional.Buena.Id);
        var handler = new RegistrarResultadoRevalorizacionHandler(_banco.RevalorizacionesRepo, _banco.ValoracionesRepo, _banco.UnidadDeTrabajo, new ActorFalso(RevalorizacionesFalso.NutricionistaEjecutor), new CacheFalso());

        var ex = await Assert.ThrowsAsync<NoEncontradoException>(() => handler.HandleAsync(comando, CancellationToken.None));
        Assert.Equal("valoración", ex.Recurso);
        Assert.DoesNotContain(_banco.Valoraciones, v => v.Id != RevalorizacionesFalso.ValoracionRevisada); // No se crea valoración nueva
        Assert.Null(revalorizacion.ValoracionGeneradaId);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task RegistrarResultado_por_otro_nutricionista_lanza_RK11_sin_crear_valoracion()
    {
        _banco.Sembrar();
        var revalorizacion = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, RevalorizacionesFalso.NutricionistaEjecutor, RevalorizacionesFalso.ValoracionRevisada);
        _banco.Revalorizaciones.Add(revalorizacion);

        var comando = new RegistrarResultadoRevalorizacionCommand(revalorizacion.Id, ResultadoNutricional.Buena.Id);
        var handler = new RegistrarResultadoRevalorizacionHandler(_banco.RevalorizacionesRepo, _banco.ValoracionesRepo, _banco.UnidadDeTrabajo, new ActorFalso(RevalorizacionesFalso.NutricionistaOtro), new CacheFalso());

        var ex = await Assert.ThrowsAsync<ReglaDeNegocioException>(() => handler.HandleAsync(comando, CancellationToken.None));

        Assert.Equal("RK-11", ex.Regla);
        Assert.Single(_banco.Valoraciones); // Solo la valoración revisada original
        Assert.Null(revalorizacion.ValoracionGeneradaId);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task RegistrarResultado_segunda_vez_lanza_ReglaDeNegocioException_sin_crear_valoracion()
    {
        _banco.Sembrar();
        var revalorizacion = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, RevalorizacionesFalso.NutricionistaEjecutor, RevalorizacionesFalso.ValoracionRevisada);
        _banco.Revalorizaciones.Add(revalorizacion);

        // Primera vez
        var comando1 = new RegistrarResultadoRevalorizacionCommand(revalorizacion.Id, ResultadoNutricional.Buena.Id);
        var handler1 = new RegistrarResultadoRevalorizacionHandler(_banco.RevalorizacionesRepo, _banco.ValoracionesRepo, _banco.UnidadDeTrabajo, new ActorFalso(RevalorizacionesFalso.NutricionistaEjecutor), new CacheFalso());
        await handler1.HandleAsync(comando1, CancellationToken.None);

        // Segunda vez
        var comando2 = new RegistrarResultadoRevalorizacionCommand(revalorizacion.Id, ResultadoNutricional.Excelente.Id);
        var handler2 = new RegistrarResultadoRevalorizacionHandler(_banco.RevalorizacionesRepo, _banco.ValoracionesRepo, _banco.UnidadDeTrabajo, new ActorFalso(RevalorizacionesFalso.NutricionistaEjecutor), new CacheFalso());

        var ex = await Assert.ThrowsAsync<ReglaDeNegocioException>(() => handler2.HandleAsync(comando2, CancellationToken.None));

        Assert.Equal("La revalorización ya tiene una valoración generada.", ex.Message);
        Assert.Equal(2, _banco.Valoraciones.Count); // La original + la primera generada
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones); // Solo la primera confirmó
    }

    // ---- ListarPendientes ----

    [Fact]
    public async Task ListarPendientes_devuelve_solo_las_del_nutricionista_sin_valoracion_generada_ordenadas_por_fecha()
    {
        _banco.Sembrar();

        var r1 = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow.AddHours(-2), RevalorizacionesFalso.NutricionistaEjecutor, RevalorizacionesFalso.ValoracionRevisada);
        var r2 = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow.AddHours(-1), RevalorizacionesFalso.NutricionistaEjecutor, RevalorizacionesFalso.ValoracionRevisada);
        var r3 = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, RevalorizacionesFalso.NutricionistaOtro, RevalorizacionesFalso.ValoracionRevisada);
        // r4 ya tiene valoración generada
        var r4 = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow.AddHours(-3), RevalorizacionesFalso.NutricionistaEjecutor, RevalorizacionesFalso.ValoracionRevisada);
        r4.RegistrarValoracionGenerada(Guid.NewGuid());

        _banco.Revalorizaciones.AddRange([r1, r2, r3, r4]);

        var resultado = await Pendientes(RevalorizacionesFalso.NutricionistaEjecutor)
            .HandleAsync(new ListarRevalorizacionesPendientesQuery(RevalorizacionesFalso.NutricionistaEjecutor), CancellationToken.None);

        Assert.Equal(2, resultado.Count);
        Assert.Equal(r1.Id, resultado[0].Id); // Más antigua primero
        Assert.Equal(r2.Id, resultado[1].Id);
        Assert.All(resultado, r => Assert.Null(r.ValoracionGeneradaId));
        Assert.All(resultado, r => Assert.Equal(RevalorizacionesFalso.NutricionistaEjecutor, r.NutricionistaId));
    }

    [Fact]
    public async Task ListarPendientes_con_nutricionista_inexistente_lanza_NoEncontrado()
    {
        _banco.Sembrar();
        var inexistente = Guid.NewGuid();

        await Assert.ThrowsAsync<NoEncontradoException>(
            () => Pendientes(inexistente).HandleAsync(new ListarRevalorizacionesPendientesQuery(inexistente), CancellationToken.None));
    }

    [Fact]
    public async Task ListarPendientes_de_otro_nutricionista_lanza_AccesoDenegado()
    {
        // Cada nutricionista atiende solo las que le pidieron a él (#392): la ruta lleva el id, así que lo comprueba el
        // caso de uso con el token.
        _banco.Sembrar();

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Pendientes(RevalorizacionesFalso.NutricionistaOtro)
            .HandleAsync(new ListarRevalorizacionesPendientesQuery(RevalorizacionesFalso.NutricionistaEjecutor), CancellationToken.None));
    }

    [Fact]
    public async Task ListarPendientes_sin_ficha_en_el_token_lanza_AccesoDenegado()
    {
        _banco.Sembrar();
        var handler = new ListarRevalorizacionesPendientesHandler(
            _banco.RevalorizacionesRepo, _banco.NutricionistasRepo, new IdentidadFalsa(RolesUsuario.Nutricionista, null));

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => handler
            .HandleAsync(new ListarRevalorizacionesPendientesQuery(RevalorizacionesFalso.NutricionistaEjecutor), CancellationToken.None));
    }

    // ---- ObtenerRevalorizacion ----

    [Fact]
    public async Task Obtener_devuelve_el_dto_de_la_revalorizacion()
    {
        _banco.Sembrar();
        var revalorizacion = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, RevalorizacionesFalso.NutricionistaEjecutor, RevalorizacionesFalso.ValoracionRevisada);
        _banco.Revalorizaciones.Add(revalorizacion);

        var handler = Obtener(RolesUsuario.Nutricionista, Guid.NewGuid());
        var dto = await handler.HandleAsync(new ObtenerRevalorizacionQuery(revalorizacion.Id), CancellationToken.None);

        Assert.Equal(revalorizacion.Id, dto.Id);
        Assert.Equal(revalorizacion.FechaSolicitud, dto.FechaSolicitud);
        Assert.Equal(revalorizacion.NutricionistaId, dto.NutricionistaId);
        Assert.Equal(revalorizacion.ValoracionRevisadaId, dto.ValoracionRevisadaId);
        Assert.Null(dto.ValoracionGeneradaId);
    }

    [Fact]
    public async Task Obtener_inexistente_lanza_NoEncontrado()
    {
        _banco.Sembrar();
        var handler = Obtener(RolesUsuario.Nutricionista, Guid.NewGuid());

        var ex = await Assert.ThrowsAsync<NoEncontradoException>(
            () => handler.HandleAsync(new ObtenerRevalorizacionQuery(Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("revalorización", ex.Recurso);
    }

    // ---- RS-09: quién solicita y quién consulta (#267) ----

    [Fact]
    public async Task Solicitar_la_revalorizacion_de_la_valoracion_de_otro_paciente_lanza_AccesoDenegado_y_no_guarda()
    {
        _banco.Sembrar();
        var comando = new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, RevalorizacionesFalso.NutricionistaEjecutor);

        var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => Solicitar(entidadId: Guid.NewGuid()).HandleAsync(comando, CancellationToken.None));

        Assert.Contains("RS-09", ex.Message);
        Assert.Empty(_banco.Revalorizaciones);
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Theory]
    [InlineData(RolesUsuario.Nutricionista)]
    [InlineData(RolesUsuario.Admin)]
    public async Task Solicitar_sin_ser_paciente_lanza_AccesoDenegado_aunque_coincida_la_entidad(string rol)
    {
        _banco.Sembrar();
        var comando = new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, RevalorizacionesFalso.NutricionistaEjecutor);

        await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => Solicitar(rol, RevalorizacionesFalso.Paciente).HandleAsync(comando, CancellationToken.None));
    }

    [Fact]
    public async Task Solicitar_un_paciente_sin_entidad_en_el_token_lanza_AccesoDenegado()
    {
        _banco.Sembrar();
        var comando = new SolicitarRevalorizacionCommand(RevalorizacionesFalso.ValoracionRevisada, RevalorizacionesFalso.NutricionistaEjecutor);
        var handler = new SolicitarRevalorizacionHandler(
            _banco.RevalorizacionesRepo, _banco.ValoracionesRepo, _banco.NutricionistasRepo, _banco.UnidadDeTrabajo,
            new IdentidadFalsa(RolesUsuario.Paciente, null), _cache);

        await Assert.ThrowsAsync<AccesoDenegadoException>(() => handler.HandleAsync(comando, CancellationToken.None));
    }

    [Fact]
    public async Task Solicitar_sobre_una_valoracion_inexistente_da_404_antes_que_403()
    {
        _banco.Sembrar();
        var comando = new SolicitarRevalorizacionCommand(Guid.NewGuid(), RevalorizacionesFalso.NutricionistaEjecutor);

        await Assert.ThrowsAsync<NoEncontradoException>(
            () => Solicitar(entidadId: Guid.NewGuid()).HandleAsync(comando, CancellationToken.None));
    }

    [Fact]
    public async Task Obtener_lo_ve_el_paciente_de_la_valoracion_revisada()
    {
        _banco.Sembrar();
        var revalorizacion = NuevaRevalorizacion();

        var dto = await Obtener(RolesUsuario.Paciente, RevalorizacionesFalso.Paciente)
            .HandleAsync(new ObtenerRevalorizacionQuery(revalorizacion.Id), CancellationToken.None);

        Assert.Equal(revalorizacion.Id, dto.Id);
    }

    [Fact]
    public async Task Obtener_lo_ve_el_administrador()
    {
        _banco.Sembrar();
        var revalorizacion = NuevaRevalorizacion();

        var dto = await Obtener(RolesUsuario.Admin, null)
            .HandleAsync(new ObtenerRevalorizacionQuery(revalorizacion.Id), CancellationToken.None);

        Assert.Equal(revalorizacion.Id, dto.Id);
    }

    [Fact]
    public async Task Obtener_otro_paciente_lanza_AccesoDenegado()
    {
        _banco.Sembrar();
        var revalorizacion = NuevaRevalorizacion();

        await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => Obtener(RolesUsuario.Paciente, Guid.NewGuid())
                .HandleAsync(new ObtenerRevalorizacionQuery(revalorizacion.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Obtener_un_paciente_sin_entidad_en_el_token_lanza_AccesoDenegado()
    {
        _banco.Sembrar();
        var revalorizacion = NuevaRevalorizacion();

        await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => Obtener(RolesUsuario.Paciente, null)
                .HandleAsync(new ObtenerRevalorizacionQuery(revalorizacion.Id), CancellationToken.None));
    }

    [Fact]
    public async Task Obtener_si_falta_la_valoracion_revisada_se_niega_a_un_paciente()
    {
        var revalorizacion = NuevaRevalorizacion(); // sin Sembrar: la valoración revisada no está

        await Assert.ThrowsAsync<AccesoDenegadoException>(
            () => Obtener(RolesUsuario.Paciente, RevalorizacionesFalso.Paciente)
                .HandleAsync(new ObtenerRevalorizacionQuery(revalorizacion.Id), CancellationToken.None));
    }
}
