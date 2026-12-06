using Menus.Application.Comun;
using Menus.Application.GestionDeMenus;
using Menus.Domain;
using Menus.Domain.Abstractions.Repositories;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;
using Moq;

namespace Menus.Application.Tests.GestionDeMenus;

/// <summary>Pruebas de <see cref="AutorizacionPorPaciente"/>: quién puede gestionar el consentimiento de IA de un paciente.</summary>
public sealed class AutorizacionPorPacienteTests
{
    private readonly Guid _pacienteId = Guid.NewGuid();
    private readonly Guid _nutriId = Guid.NewGuid();
    private readonly Guid _otroNutriId = Guid.NewGuid();

    private static IdentidadFalsa Admin() => new(RolesUsuario.Admin, null);
    private static IdentidadFalsa Nutri(Guid? entidadId = null) => new(RolesUsuario.Nutricionista, entidadId);
    private static IdentidadFalsa Paciente() => new(RolesUsuario.Paciente, Guid.NewGuid());

    /// <summary>Menús asignados al paciente (el repositorio ya filtró por paciente).</summary>
    private static IMenuRepository MenusCon(params Menu[] menus)
    {
        var repositorio = new Mock<IMenuRepository>();
        repositorio
            .Setup(m => m.GetByPacienteAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(menus);
        return repositorio.Object;
    }

    /// <summary>Valoraciones del paciente (el repositorio ya filtró por paciente).</summary>
    private static IValoracionRepository ValoracionesCon(params ValoracionNutricional[] valoraciones)
    {
        var repositorio = new Mock<IValoracionRepository>();
        repositorio
            .Setup(v => v.GetByPacienteAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(valoraciones);
        return repositorio.Object;
    }

    [Fact]
    public async Task El_admin_pasa_sin_que_importen_las_relaciones_del_paciente()
    {
        // El administrador nunca consulta menús ni valoraciones: siempre puede.
        await AutorizacionPorPaciente.ComprobarAsync(Admin(), MenusCon(), ValoracionesCon(), _pacienteId, CancellationToken.None);
    }

    [Fact]
    public async Task El_nutricionista_que_creo_un_menu_asignado_al_paciente_pasa()
    {
        var menu = new Menu(
            Guid.NewGuid(), Guid.NewGuid(), _nutriId, DateTime.UtcNow, 5, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [Guid.NewGuid()]);

        await AutorizacionPorPaciente.ComprobarAsync(
            Nutri(_nutriId), MenusCon(menu), ValoracionesCon(), _pacienteId, CancellationToken.None);
    }

    [Fact]
    public async Task El_nutricionista_que_emitio_una_valoracion_del_paciente_pasa()
    {
        var valoracion = new ValoracionNutricional(
            Guid.NewGuid(), Guid.NewGuid(), _pacienteId, _nutriId, ResultadoNutricional.Normal.Id, DateTime.UtcNow);

        await AutorizacionPorPaciente.ComprobarAsync(
            Nutri(_nutriId), MenusCon(), ValoracionesCon(valoracion), _pacienteId, CancellationToken.None);
    }

    [Fact]
    public async Task El_nutricionista_sin_relacion_con_el_paciente_recibe_403()
    {
        // Sin menús asignados a este paciente creados por él, ni valoraciones suyas: no atiende.
        var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            AutorizacionPorPaciente.ComprobarAsync(Nutri(_nutriId), MenusCon(), ValoracionesCon(), _pacienteId, CancellationToken.None));

        Assert.Equal(AutorizacionPorPaciente.Mensaje, ex.Message);
    }

    [Fact]
    public async Task El_nutricionista_que_solo_creo_menus_de_otros_pacientes_recibe_403()
    {
        // Otro nutricionista es el que creó el menú asignado a este paciente.
        var menus = MenusCon(new Menu(
            Guid.NewGuid(), Guid.NewGuid(), _otroNutriId, DateTime.UtcNow, 5, false,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [Guid.NewGuid()]));

        var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            AutorizacionPorPaciente.ComprobarAsync(Nutri(_nutriId), menus, ValoracionesCon(), _pacienteId, CancellationToken.None));

        Assert.Equal(AutorizacionPorPaciente.Mensaje, ex.Message);
    }

    [Fact]
    public async Task Un_paciente_recibe_403()
    {
        var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            AutorizacionPorPaciente.ComprobarAsync(Paciente(), MenusCon(), ValoracionesCon(), _pacienteId, CancellationToken.None));

        Assert.Equal(AutorizacionPorPaciente.Mensaje, ex.Message);
    }

    [Fact]
    public async Task Un_nutricionista_sin_entidad_id_recibe_403()
    {
        var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() =>
            AutorizacionPorPaciente.ComprobarAsync(Nutri(null), MenusCon(), ValoracionesCon(), _pacienteId, CancellationToken.None));

        Assert.Equal(AutorizacionPorPaciente.Mensaje, ex.Message);
    }

    /// <summary>Identidad de prueba del token.</summary>
    private sealed class IdentidadFalsa(string rol, Guid? entidadId) : IIdentidadAutenticada
    {
        public Guid UsuarioId { get; } = Guid.NewGuid();
        public Guid? EntidadId { get; } = entidadId;
        public string Rol { get; } = rol;
    }
}
