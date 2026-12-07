using Menus.Application.Comun;
using Menus.Application.Inicio;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Application.Tests.Revalorizaciones;
using Menus.Application.Tests.Salas;
using Menus.Application.Tests.Valoraciones;
using Menus.Domain;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Tests.Inicio;

/// <summary>Pruebas del resumen del inicio según el rol (#511).</summary>
public sealed class ResumenDeInicioTests
{
    private readonly BancoDeDietasFalso _banco = new();
    private readonly BancoFalso _catalogo = new();
    private readonly BancoDeSalasFalso _salas = new();
    private readonly RevalorizacionesFalso _revalorizaciones = new();
    private readonly ValoracionesFalsas _valoraciones;

    public ResumenDeInicioTests() => _valoraciones = new ValoracionesFalsas(_banco);

    private static decimal? Valor(ResumenDeInicioDto resumen, string clave)
        => resumen.Metricas.Single(m => m.Clave == clave).Valor;

    private static string? Texto(ResumenDeInicioDto resumen, string clave)
        => resumen.Metricas.Single(m => m.Clave == clave).Texto;

    private ObtenerResumenDeInicioHandler Handler(string rol, Guid? entidadId = null)
        => new(
            new MetricasDeAdmin(
                _catalogo.AlimentosRepo, _catalogo.PlatosRepo, _banco.DietasRepo, _banco.NutricionistasRepo,
                _salas.SalasRepo, _banco.PacientesRepo),
            new MetricasDeNutricionista(
                _banco.NutricionistasRepo, _banco.PacientesRepo, _revalorizaciones.RevalorizacionesRepo,
                _valoraciones, _banco.MenusRepo),
            new MetricasDePaciente(_valoraciones, _banco.MenusRepo),
            new IdentidadFalsa(rol, entidadId));

    private Task<ResumenDeInicioDto> Pedir(string rol, Guid? entidadId = null)
        => Handler(rol, entidadId).HandleAsync(new ObtenerResumenDeInicioQuery(), CancellationToken.None);

    private Menu NuevoMenu(Guid dietaId, Guid? pacienteId = null, bool aprobado = true, int diasDeAntiguedad = 20)
    {
        var menu = new Menu(
            Guid.NewGuid(), dietaId, Guid.NewGuid(), DateTime.UtcNow.AddDays(-diasDeAntiguedad), 1, true,
            [(TipoPreparacion.PlatoFuerte.Id, 1m)], [BancoDeDietasFalso.GrupoCereales]);
        if (aprobado)
        {
            menu.Aprobar(Guid.NewGuid(), menu.FechaCreacion.AddHours(1));
        }

        if (pacienteId is { } paciente)
        {
            menu.AsignarPaciente(paciente);
        }

        _banco.Menus.Add(menu);
        return menu;
    }

    private Paciente NuevoPaciente(params Guid[] dietas)
    {
        var paciente = new Paciente(Guid.NewGuid(), "Ana", 30, Guid.NewGuid());
        foreach (var dieta in dietas)
        {
            paciente.InscribirDieta(dieta);
        }

        _banco.Pacientes.Add(paciente);
        return paciente;
    }

    private ValoracionNutricional NuevaValoracion(Menu menu, Guid pacienteId, ResultadoNutricional resultado, DateTime fecha)
    {
        var valoracion = new ValoracionNutricional(
            Guid.NewGuid(), menu.Id, pacienteId, Guid.NewGuid(), resultado.Id, fecha);
        _valoraciones.Valoraciones.Add(valoracion);
        return valoracion;
    }

    // ---- Admin ----

    [Fact]
    public async Task El_admin_recibe_los_totales_del_catalogo_las_personas_y_las_salas()
    {
        var arroz = _catalogo.Agregar("Arroz");
        _catalogo.Agregar("Pollo");
        _catalogo.AgregarPlato("Guiso", arroz);
        _banco.Agregar("Dieta renal");
        _banco.Agregar("Dieta blanda");
        _banco.AgregarNutricionista();
        _salas.Agregar("Sala A");
        NuevoPaciente();
        NuevoPaciente();
        NuevoPaciente();

        var resumen = await Pedir(RolesUsuario.Admin);

        Assert.Equal(
            ["alimentos", "platos", "dietas", "nutricionistas", "salas", "pacientes"],
            resumen.Metricas.Select(m => m.Clave));
        Assert.Equal(2m, Valor(resumen, "alimentos"));
        Assert.Equal(1m, Valor(resumen, "platos"));
        Assert.Equal(2m, Valor(resumen, "dietas"));
        Assert.Equal(1m, Valor(resumen, "nutricionistas"));
        Assert.Equal(1m, Valor(resumen, "salas"));
        Assert.Equal(3m, Valor(resumen, "pacientes"));
    }

    // ---- Nutricionista ----

    [Fact]
    public async Task El_nutricionista_cuenta_solo_sus_revalorizaciones_pendientes()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var yo = _banco.AgregarNutricionista(dieta.Id);
        var otro = _banco.AgregarNutricionista(dieta.Id);
        var valoracionId = Guid.NewGuid();
        _revalorizaciones.Revalorizaciones.AddRange(
        [
            new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, yo.Id, valoracionId),
            new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, yo.Id, valoracionId),
            new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, otro.Id, valoracionId),
        ]);

        var resumen = await Pedir(RolesUsuario.Nutricionista, yo.Id);

        Assert.Equal(2m, Valor(resumen, "revalorizaciones-pendientes"));
    }

    [Fact]
    public async Task El_nutricionista_cuenta_una_vez_a_los_pacientes_de_sus_dietas_y_no_los_de_otras()
    {
        var renal = _banco.Agregar("Dieta renal");
        var blanda = _banco.Agregar("Dieta blanda");
        var ajena = _banco.Agregar("Dieta ajena");
        var yo = _banco.AgregarNutricionista(renal.Id, blanda.Id);
        NuevoPaciente(renal.Id, blanda.Id); // en las dos: cuenta una vez
        NuevoPaciente(renal.Id);
        NuevoPaciente(ajena.Id);

        var resumen = await Pedir(RolesUsuario.Nutricionista, yo.Id);

        Assert.Equal(2m, Valor(resumen, "pacientes-atendidos"));
    }

    [Fact]
    public async Task El_nutricionista_recibe_el_promedio_de_las_valoraciones_de_sus_dietas()
    {
        var renal = _banco.Agregar("Dieta renal");
        var ajena = _banco.Agregar("Dieta ajena");
        var yo = _banco.AgregarNutricionista(renal.Id);
        var ana = NuevoPaciente(renal.Id);
        var menuRenal = NuevoMenu(renal.Id, ana.Id);
        var menuAjeno = NuevoMenu(ajena.Id, ana.Id);
        NuevaValoracion(menuRenal, ana.Id, ResultadoNutricional.Buena, DateTime.UtcNow.AddDays(-3)); // 4
        NuevaValoracion(menuRenal, ana.Id, ResultadoNutricional.Normal, DateTime.UtcNow.AddDays(-2)); // 3
        NuevaValoracion(menuRenal, ana.Id, ResultadoNutricional.Normal, DateTime.UtcNow.AddDays(-1)); // 3
        NuevaValoracion(menuAjeno, ana.Id, ResultadoNutricional.Excelente, DateTime.UtcNow); // no cuenta

        var resumen = await Pedir(RolesUsuario.Nutricionista, yo.Id);

        Assert.Equal(3.3m, Valor(resumen, "valoracion-promedio"));
    }

    [Fact]
    public async Task Sin_valoraciones_el_promedio_queda_vacio()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var yo = _banco.AgregarNutricionista(dieta.Id);

        var resumen = await Pedir(RolesUsuario.Nutricionista, yo.Id);

        Assert.Null(Valor(resumen, "valoracion-promedio"));
    }

    [Fact]
    public async Task Los_menus_por_dictaminar_solo_los_recibe_el_jefe_y_de_sus_dietas()
    {
        var renal = _banco.Agregar("Dieta renal");
        var ajena = _banco.Agregar("Dieta ajena");
        var jefe = _banco.AgregarNutricionista(renal.Id);
        jefe.DesignarJefe();
        var comun = _banco.AgregarNutricionista(renal.Id);
        NuevoMenu(renal.Id, aprobado: false);
        NuevoMenu(renal.Id, aprobado: false);
        NuevoMenu(renal.Id); // ya dictaminado
        NuevoMenu(ajena.Id, aprobado: false); // otra dieta

        var delJefe = await Pedir(RolesUsuario.Nutricionista, jefe.Id);
        var delComun = await Pedir(RolesUsuario.Nutricionista, comun.Id);

        Assert.Equal(2m, Valor(delJefe, "menus-por-dictaminar"));
        Assert.DoesNotContain(delComun.Metricas, m => m.Clave == "menus-por-dictaminar");
    }

    [Fact]
    public async Task Un_nutricionista_sin_ficha_recibe_las_metricas_en_cero()
    {
        var resumen = await Pedir(RolesUsuario.Nutricionista, Guid.NewGuid());

        Assert.Equal(0m, Valor(resumen, "revalorizaciones-pendientes"));
        Assert.Equal(0m, Valor(resumen, "pacientes-atendidos"));
        Assert.Null(Valor(resumen, "valoracion-promedio"));
    }

    // ---- Paciente ----

    [Fact]
    public async Task El_paciente_ve_el_resultado_de_su_ultima_valoracion()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var ana = NuevoPaciente(dieta.Id);
        var menu = NuevoMenu(dieta.Id, ana.Id);
        NuevaValoracion(menu, ana.Id, ResultadoNutricional.Mala, DateTime.UtcNow.AddDays(-5));
        NuevaValoracion(menu, ana.Id, ResultadoNutricional.Buena, DateTime.UtcNow.AddDays(-1));

        var resumen = await Pedir(RolesUsuario.Paciente, ana.Id);

        Assert.Equal(ResultadoNutricional.Buena.Nombre, Texto(resumen, "ultima-valoracion"));
        Assert.Equal(4m, Valor(resumen, "ultima-valoracion"));
    }

    [Fact]
    public async Task El_paciente_cuenta_sus_menus_asignados_y_los_servicios_de_la_ultima_semana()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var ana = NuevoPaciente(dieta.Id);
        var activo = NuevoMenu(dieta.Id, ana.Id);
        NuevoMenu(dieta.Id); // sin asignar al paciente
        var otro = NuevoPaciente(dieta.Id);
        NuevoMenu(dieta.Id, otro.Id); // de otro paciente
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        activo.RegistrarServicio(ana.Id, hoy);
        activo.RegistrarServicio(ana.Id, hoy.AddDays(-6));
        activo.RegistrarServicio(ana.Id, hoy.AddDays(-7)); // fuera de la semana

        var resumen = await Pedir(RolesUsuario.Paciente, ana.Id);

        Assert.Equal(1m, Valor(resumen, "menus-asignados"));
        Assert.Equal(2m, Valor(resumen, "consumos-semana"));
    }

    [Fact]
    public async Task Un_paciente_sin_valoraciones_ni_menus_recibe_ceros_y_la_valoracion_vacia()
    {
        var resumen = await Pedir(RolesUsuario.Paciente, Guid.NewGuid());

        Assert.Null(Valor(resumen, "ultima-valoracion"));
        Assert.Null(Texto(resumen, "ultima-valoracion"));
        Assert.Equal(0m, Valor(resumen, "menus-asignados"));
        Assert.Equal(0m, Valor(resumen, "consumos-semana"));
    }

    // ---- Token sin ficha ----

    [Fact]
    public async Task Un_nutricionista_cuyo_token_no_trae_ficha_recibe_las_metricas_en_cero()
    {
        var resumen = await Pedir(RolesUsuario.Nutricionista);

        Assert.Equal(0m, Valor(resumen, "revalorizaciones-pendientes"));
        Assert.Equal(0m, Valor(resumen, "pacientes-atendidos"));
        Assert.Null(Valor(resumen, "valoracion-promedio"));
        Assert.DoesNotContain(resumen.Metricas, m => m.Clave == "menus-por-dictaminar");
    }

    [Fact]
    public async Task Un_paciente_cuyo_token_no_trae_ficha_recibe_ceros_y_la_valoracion_vacia()
    {
        var resumen = await Pedir(RolesUsuario.Paciente);

        Assert.Null(Valor(resumen, "ultima-valoracion"));
        Assert.Equal(0m, Valor(resumen, "menus-asignados"));
        Assert.Equal(0m, Valor(resumen, "consumos-semana"));
    }

    // ---- Despacho por rol ----

    [Fact]
    public async Task Un_rol_desconocido_recibe_403()
    {
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Pedir("Visitante"));
    }
}
