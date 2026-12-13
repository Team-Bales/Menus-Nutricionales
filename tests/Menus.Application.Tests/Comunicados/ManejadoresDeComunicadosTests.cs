using Menus.Application.Comun;
using Menus.Application.Comunicados;
using Menus.Application.Tests.Catalogo;
using Menus.Domain;
using Menus.Domain.Entidades;
using Menus.Domain.Excepciones;

namespace Menus.Application.Tests.Comunicados;

/// <summary>Pruebas de los casos de uso de la prensa interna (#513).</summary>
public sealed class ManejadoresDeComunicadosTests
{
    private readonly BancoDeComunicadosFalso _banco = new();

    private Task<IReadOnlyList<ComunicadoDto>> Vigentes(string rol, int? recientes = null)
        => new ListarComunicadosHandler(_banco, new IdentidadFalsa(rol, null))
            .HandleAsync(new ListarComunicadosQuery(recientes), CancellationToken.None);

    private Task<IReadOnlyList<ComunicadoDto>> Todos()
        => new ListarTodosLosComunicadosHandler(_banco, _banco)
            .HandleAsync(new ListarTodosLosComunicadosQuery(), CancellationToken.None);

    [Theory]
    [InlineData(RolesUsuario.Admin, "Para todos,Para el personal")]
    [InlineData(RolesUsuario.Nutricionista, "Para todos,Para el personal")]
    [InlineData(RolesUsuario.Paciente, "Para todos,Para pacientes")]
    public async Task Cada_rol_recibe_solo_los_dirigidos_a_el(string rol, string titulos)
    {
        _banco.Agregar("Para todos", DestinatarioDeComunicado.Todos, haceDias: 1);
        _banco.Agregar("Para el personal", DestinatarioDeComunicado.Personal, haceDias: 2);
        _banco.Agregar("Para pacientes", DestinatarioDeComunicado.Pacientes, haceDias: 3);

        var lista = await Vigentes(rol);

        Assert.Equal(titulos.Split(','), lista.Select(c => c.Titulo));
    }

    [Fact]
    public async Task Los_vigentes_salen_del_mas_reciente_al_mas_antiguo_sin_los_retirados_ni_el_autor()
    {
        _banco.Agregar("Viejo", haceDias: 10);
        _banco.Agregar("Retirado", haceDias: 1, retirado: true);
        _banco.Agregar("Nuevo");

        var lista = await Vigentes(RolesUsuario.Paciente);

        Assert.Equal(["Nuevo", "Viejo"], lista.Select(c => c.Titulo));
        var nuevo = _banco.Comunicados.Single(c => c.Titulo == "Nuevo");
        Assert.Equal(nuevo.Id, lista[0].Id);
        Assert.Equal(nuevo.FechaPublicacion, lista[0].FechaPublicacion);
        Assert.Null(lista[0].FechaRetiro);
        Assert.All(lista, c => Assert.Null(c.PublicadoPor));
        Assert.Equal("Texto de Nuevo", lista[0].Texto);
        Assert.Equal("Todos", lista[0].Destinatario);
    }

    [Fact]
    public async Task Recientes_devuelve_solo_los_N_mas_recientes_vigentes_del_rol()
    {
        _banco.Agregar("Viejo", haceDias: 10);
        _banco.Agregar("Medio", haceDias: 5);
        _banco.Agregar("Retirado", haceDias: 1, retirado: true);
        _banco.Agregar("Nuevo", haceDias: 1);

        var lista = await Vigentes(RolesUsuario.Paciente, recientes: 2);

        // 3 vigentes, pide 2: se trunca y queda fuera el más antiguo (Viejo); orden descendente.
        Assert.Equal(["Nuevo", "Medio"], lista.Select(c => c.Titulo));
        Assert.DoesNotContain("Viejo", lista.Select(c => c.Titulo));
    }

    [Fact]
    public async Task Un_rol_desconocido_recibe_403()
        => await Assert.ThrowsAsync<AccesoDenegadoException>(() => Vigentes("Visitante"));

    [Fact]
    public async Task La_lista_de_administracion_trae_todo_con_el_correo_de_quien_publico()
    {
        var admin = Usuario.Crear(Guid.NewGuid(), "admin@centro.test", "hash", RolesUsuario.Admin, null);
        _banco.Usuarios.Add(admin);
        _banco.Agregar("Retirado", DestinatarioDeComunicado.Pacientes, haceDias: 5, retirado: true, publicadoPor: admin.Id);
        _banco.Agregar("Vigente", DestinatarioDeComunicado.Personal, publicadoPor: admin.Id);
        _banco.Agregar("De una cuenta que ya no está", haceDias: 2);

        var lista = await Todos();

        Assert.Equal(["Vigente", "De una cuenta que ya no está", "Retirado"], lista.Select(c => c.Titulo));
        Assert.Equal("admin@centro.test", lista[0].PublicadoPor);
        Assert.Null(lista[1].PublicadoPor);
        Assert.NotNull(lista[2].FechaRetiro);
    }

    [Fact]
    public async Task Publicar_crea_el_comunicado_a_nombre_del_usuario_con_la_fecha_de_ahora()
    {
        var identidad = new IdentidadFalsa(RolesUsuario.Admin, null);
        var antes = DateTime.UtcNow;

        var creado = await new PublicarComunicadoHandler(_banco, identidad, _banco.UnidadDeTrabajo)
            .HandleAsync(new PublicarComunicadoCommand("Aviso", "Texto", "Pacientes"), CancellationToken.None);

        var comunicado = Assert.Single(_banco.Comunicados);
        Assert.Equal(creado.Id, comunicado.Id);
        Assert.Equal(identidad.UsuarioId, comunicado.PublicadoPor);
        Assert.Equal(DestinatarioDeComunicado.Pacientes, comunicado.Destinatario);
        Assert.InRange(comunicado.FechaPublicacion, antes, DateTime.UtcNow);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Editar_cambia_el_comunicado_y_confirma()
    {
        var comunicado = _banco.Agregar("Antes");

        await new EditarComunicadoHandler(_banco, _banco.UnidadDeTrabajo)
            .HandleAsync(new EditarComunicadoCommand(comunicado.Id, "Después", "Otro texto", "Personal"), CancellationToken.None);

        Assert.Equal("Después", comunicado.Titulo);
        Assert.Equal(DestinatarioDeComunicado.Personal, comunicado.Destinatario);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Retirar_marca_el_comunicado_sin_borrarlo()
    {
        var comunicado = _banco.Agregar("Aviso");

        await new RetirarComunicadoHandler(_banco, _banco.UnidadDeTrabajo)
            .HandleAsync(new RetirarComunicadoCommand(comunicado.Id), CancellationToken.None);

        Assert.False(Assert.Single(_banco.Comunicados).EstaVigente);
        Assert.Equal(1, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Fact]
    public async Task Editar_o_retirar_uno_que_no_existe_da_404()
    {
        await Assert.ThrowsAsync<NoEncontradoException>(() => new EditarComunicadoHandler(_banco, _banco.UnidadDeTrabajo)
            .HandleAsync(new EditarComunicadoCommand(Guid.NewGuid(), "T", "X", "Todos"), CancellationToken.None));
        await Assert.ThrowsAsync<NoEncontradoException>(() => new RetirarComunicadoHandler(_banco, _banco.UnidadDeTrabajo)
            .HandleAsync(new RetirarComunicadoCommand(Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task Editar_uno_retirado_viola_la_regla_y_no_confirma()
    {
        var comunicado = _banco.Agregar("Aviso", retirado: true);

        await Assert.ThrowsAsync<ReglaDeNegocioException>(() => new EditarComunicadoHandler(_banco, _banco.UnidadDeTrabajo)
            .HandleAsync(new EditarComunicadoCommand(comunicado.Id, "T", "X", "Todos"), CancellationToken.None));
        Assert.Equal(0, _banco.UnidadDeTrabajo.Confirmaciones);
    }

    [Theory]
    [InlineData("", "Texto", "Todos", "El título es obligatorio.")]
    [InlineData("T", "", "Todos", "El texto es obligatorio.")]
    [InlineData("T", "Texto", "Nadie", "El destinatario debe ser Todos, Personal o Pacientes.")]
    [InlineData("T", "Texto", "1", "El destinatario debe ser Todos, Personal o Pacientes.")]
    public void Los_validadores_rechazan_la_entrada_incompleta(string titulo, string texto, string destinatario, string mensaje)
    {
        var alta = new PublicarComunicadoValidator().Validate(new PublicarComunicadoCommand(titulo, texto, destinatario));
        var edicion = new EditarComunicadoValidator().Validate(new EditarComunicadoCommand(Guid.NewGuid(), titulo, texto, destinatario));

        Assert.Contains(alta.Errors, e => e.ErrorMessage == mensaje);
        Assert.Contains(edicion.Errors, e => e.ErrorMessage == mensaje);
    }

    [Fact]
    public void Los_validadores_limitan_la_longitud()
    {
        var largo = new PublicarComunicadoCommand(
            new string('a', Comunicado.TituloMaximo + 1), new string('b', Comunicado.TextoMaximo + 1), "Todos");

        var errores = new PublicarComunicadoValidator().Validate(largo).Errors.Select(e => e.ErrorMessage);

        Assert.Equal(["El título no puede exceder 120 caracteres.", "El texto no puede exceder 2000 caracteres."], errores);
    }

    [Fact]
    public void Los_validadores_miden_el_largo_ya_recortado_como_el_dominio()
    {
        // 118 caracteres + 5 espacios al final: lo que se guardaría (recortado) cabe, y no se debe rechazar.
        var titulo = new string('a', Comunicado.TituloMaximo - 2) + "     ";
        var texto = new string('b', Comunicado.TextoMaximo - 2) + "     ";

        var alta = new PublicarComunicadoValidator().Validate(new PublicarComunicadoCommand(titulo, texto, "Todos"));
        var edicion = new EditarComunicadoValidator().Validate(new EditarComunicadoCommand(Guid.NewGuid(), titulo, texto, "Todos"));

        Assert.True(alta.IsValid, string.Join(" | ", alta.Errors.Select(e => e.ErrorMessage)));
        Assert.True(edicion.IsValid, string.Join(" | ", edicion.Errors.Select(e => e.ErrorMessage)));
    }

    [Fact]
    public void Los_validadores_siguen_rechazando_lo_que_recortado_excede_el_maximo()
    {
        var titulo = "  " + new string('a', Comunicado.TituloMaximo + 1) + "  ";
        var texto = "  " + new string('b', Comunicado.TextoMaximo + 1) + "  ";

        var errores = new PublicarComunicadoValidator().Validate(new PublicarComunicadoCommand(titulo, texto, "Todos"))
            .Errors.Select(e => e.ErrorMessage);

        Assert.Equal(["El título no puede exceder 120 caracteres.", "El texto no puede exceder 2000 caracteres."], errores);
    }
}
