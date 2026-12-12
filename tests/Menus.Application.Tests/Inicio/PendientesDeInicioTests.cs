using Menus.Application.Comun;
using Menus.Application.Inicio;
using Menus.Application.Tests.Catalogo;
using Menus.Application.Tests.Catalogo.Dietas;
using Menus.Application.Tests.Revalorizaciones;
using Menus.Application.Tests.Valoraciones;
using Menus.Application.Valoraciones;
using Menus.Domain;
using Menus.Domain.Entidades;
using Menus.Domain.Nomenclators;

namespace Menus.Application.Tests.Inicio;

/// <summary>Pruebas de la cola de pendientes del inicio según el rol (#512).</summary>
public sealed class PendientesDeInicioTests
{
    private readonly BancoDeDietasFalso _banco = new();
    private readonly RevalorizacionesFalso _revalorizaciones = new();
    private readonly ValoracionesFalsas _valoraciones;

    public PendientesDeInicioTests() => _valoraciones = new ValoracionesFalsas(_banco);

    private Task<PendientesDeInicioDto> Pedir(string rol, Guid? entidadId = null)
    {
        var nombres = new NombresDeValoraciones(_banco.NutricionistasRepo, _banco.PacientesRepo);
        var handler = new ObtenerPendientesDeInicioHandler(
            new PendientesDeNutricionista(
                _banco.NutricionistasRepo, _revalorizaciones.RevalorizacionesRepo, _valoraciones, _banco.MenusRepo,
                _banco.DietasRepo, nombres),
            new PendientesDePaciente(_valoraciones, nombres),
            new PendientesDeAdmin(_banco.PacientesRepo, _banco.NutricionistasRepo, _banco.DietasRepo, _banco.MenusRepo),
            new IdentidadFalsa(rol, entidadId));
        return handler.HandleAsync(new ObtenerPendientesDeInicioQuery(), CancellationToken.None);
    }

    private Menu NuevoMenu(Guid dietaId, Guid? pacienteId = null, bool aprobado = true)
    {
        var menu = new Menu(
            Guid.NewGuid(), dietaId, Guid.NewGuid(), DateTime.UtcNow.AddDays(-20), 1, true,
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

    private Paciente NuevoPaciente(string nombre = "Ana")
    {
        var paciente = new Paciente(Guid.NewGuid(), nombre, 30, Guid.NewGuid());
        _banco.Pacientes.Add(paciente);
        return paciente;
    }

    private ValoracionNutricional NuevaValoracion(
        Menu menu, Guid pacienteId, Guid? nutricionistaId = null, double haceDias = 1, ResultadoNutricional? resultado = null)
    {
        var valoracion = new ValoracionNutricional(
            Guid.NewGuid(), menu.Id, pacienteId, nutricionistaId ?? Guid.NewGuid(),
            (resultado ?? ResultadoNutricional.Buena).Id, DateTime.UtcNow.AddDays(-haceDias));
        _valoraciones.Valoraciones.Add(valoracion);
        return valoracion;
    }

    // ---- Admin ----

    [Fact]
    public async Task El_admin_sin_nada_que_atender_no_tiene_cola()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var paciente = NuevoPaciente();
        paciente.InscribirDieta(dieta.Id);
        _banco.AgregarNutricionista(dieta.Id);
        NuevoMenu(dieta.Id);

        var resumen = await Pedir(RolesUsuario.Admin);

        Assert.Equal(0, resumen.Total);
        Assert.Empty(resumen.Elementos);
    }

    [Fact]
    public async Task El_admin_ve_los_pacientes_sin_dieta_con_su_nombre()
    {
        var ana = NuevoPaciente("Ana Gómez");

        var resumen = await Pedir(RolesUsuario.Admin);

        var pendiente = Assert.Single(resumen.Elementos);
        Assert.Equal(TiposDePendiente.PacienteSinDieta, pendiente.Tipo);
        Assert.Equal(ana.Id, pendiente.Id);
        Assert.Contains("Ana Gómez", pendiente.Titulo);
    }

    [Fact]
    public async Task El_admin_ve_los_nutricionistas_sin_dietas_autorizadas()
    {
        var sin = _banco.AgregarNutricionista();

        var resumen = await Pedir(RolesUsuario.Admin);

        var pendiente = Assert.Single(resumen.Elementos);
        Assert.Equal(TiposDePendiente.NutricionistaSinDietas, pendiente.Tipo);
        Assert.Equal(sin.Id, pendiente.Id);
        Assert.Contains(sin.Nombre, pendiente.Titulo);
    }

    [Fact]
    public async Task El_admin_ve_las_dietas_sin_menus()
    {
        var sinMenus = _banco.Agregar("Dieta hiposódica");
        var conMenus = _banco.Agregar("Dieta renal");
        NuevoMenu(conMenus.Id);

        var resumen = await Pedir(RolesUsuario.Admin);

        var pendiente = Assert.Single(resumen.Elementos);
        Assert.Equal(TiposDePendiente.DietaSinMenus, pendiente.Tipo);
        Assert.Equal(sinMenus.Id, pendiente.Id);
        Assert.Contains("Dieta hiposódica", pendiente.Titulo);
    }

    // ---- Nutricionista ----

    [Fact]
    public async Task El_nutricionista_ve_las_revalorizaciones_que_le_pidieron_con_el_nombre_del_paciente()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var yo = _banco.AgregarNutricionista(dieta.Id);
        var otro = _banco.AgregarNutricionista(dieta.Id);
        var ana = NuevoPaciente("Ana Gómez");
        var menu = NuevoMenu(dieta.Id, ana.Id);
        var valoracion = NuevaValoracion(menu, ana.Id, yo.Id, haceDias: 30);
        var mia = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow.AddHours(-2), yo.Id, valoracion.Id);
        _revalorizaciones.Revalorizaciones.AddRange(
            [mia, new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow, otro.Id, valoracion.Id)]);

        var resumen = await Pedir(RolesUsuario.Nutricionista, yo.Id);

        var pendiente = Assert.Single(resumen.Elementos);
        Assert.Equal(TiposDePendiente.Revalorizacion, pendiente.Tipo);
        Assert.Equal(mia.Id, pendiente.Id);
        Assert.Equal(ana.Id, pendiente.ReferenciaId);
        Assert.Contains("Ana Gómez", pendiente.Titulo);
        Assert.Equal(1, resumen.Total);
    }

    [Fact]
    public async Task El_nutricionista_ve_las_valoraciones_nuevas_de_sus_dietas_hechas_por_otros()
    {
        var renal = _banco.Agregar("Dieta renal");
        var ajena = _banco.Agregar("Dieta ajena");
        var yo = _banco.AgregarNutricionista(renal.Id);
        var ana = NuevoPaciente("Ana Gómez");
        var menuRenal = NuevoMenu(renal.Id, ana.Id);
        var menuAjeno = NuevoMenu(ajena.Id, ana.Id);
        var nueva = NuevaValoracion(menuRenal, ana.Id, haceDias: 2);
        NuevaValoracion(menuRenal, ana.Id, haceDias: 10); // vieja
        NuevaValoracion(menuRenal, ana.Id, yo.Id, haceDias: 1); // la registré yo
        NuevaValoracion(menuAjeno, ana.Id, haceDias: 1); // dieta ajena

        var resumen = await Pedir(RolesUsuario.Nutricionista, yo.Id);

        var pendiente = Assert.Single(resumen.Elementos);
        Assert.Equal(TiposDePendiente.ValoracionDePaciente, pendiente.Tipo);
        Assert.Equal(nueva.Id, pendiente.Id);
        Assert.Equal(ana.Id, pendiente.ReferenciaId);
        Assert.Contains("Ana Gómez", pendiente.Titulo);
    }

    [Fact]
    public async Task La_ventana_de_novedad_del_nutricionista_incluye_6_dias_23_horas_y_excluye_7_dias_1_hora()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var yo = _banco.AgregarNutricionista(dieta.Id);
        var ana = NuevoPaciente("Ana");
        var menu = NuevoMenu(dieta.Id, ana.Id);
        var dentro = NuevaValoracion(menu, ana.Id, haceDias: 6 + 23d / 24);
        NuevaValoracion(menu, ana.Id, haceDias: 7 + 1d / 24); // justo fuera de la ventana

        var resumen = await Pedir(RolesUsuario.Nutricionista, yo.Id);

        Assert.Equal(dentro.Id, Assert.Single(resumen.Elementos).Id);
    }

    [Fact]
    public async Task Un_nutricionista_sin_dietas_autorizadas_solo_ve_sus_revalorizaciones_y_no_falla()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var otro = _banco.AgregarNutricionista(dieta.Id);
        var yo = _banco.AgregarNutricionista(); // sin dietas autorizadas
        var ana = NuevoPaciente("Ana");
        var menu = NuevoMenu(dieta.Id, ana.Id);
        NuevaValoracion(menu, ana.Id, haceDias: 1); // de una dieta que no es suya
        var valoracion = NuevaValoracion(menu, ana.Id, otro.Id, haceDias: 30);
        var mia = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow.AddHours(-1), yo.Id, valoracion.Id);
        _revalorizaciones.Revalorizaciones.Add(mia);

        var resumen = await Pedir(RolesUsuario.Nutricionista, yo.Id);

        var pendiente = Assert.Single(resumen.Elementos);
        Assert.Equal(TiposDePendiente.Revalorizacion, pendiente.Tipo);
        Assert.Equal(mia.Id, pendiente.Id);
    }

    [Fact]
    public async Task Los_menus_por_dictaminar_solo_los_ve_el_jefe_y_de_sus_dietas()
    {
        var renal = _banco.Agregar("Dieta renal");
        var ajena = _banco.Agregar("Dieta ajena");
        var jefe = _banco.AgregarNutricionista(renal.Id);
        jefe.DesignarJefe();
        var comun = _banco.AgregarNutricionista(renal.Id);
        var pendiente = NuevoMenu(renal.Id, aprobado: false);
        NuevoMenu(renal.Id); // ya dictaminado
        NuevoMenu(ajena.Id, aprobado: false);

        var delJefe = await Pedir(RolesUsuario.Nutricionista, jefe.Id);
        var delComun = await Pedir(RolesUsuario.Nutricionista, comun.Id);

        var elemento = Assert.Single(delJefe.Elementos);
        Assert.Equal(TiposDePendiente.MenuPorDictaminar, elemento.Tipo);
        Assert.Equal(pendiente.Id, elemento.Id);
        Assert.Contains("Dieta renal", elemento.Titulo);
        Assert.Empty(delComun.Elementos);
    }

    [Fact]
    public async Task El_permiso_de_revision_de_RS_03_es_EsJefe_no_la_autorizacion_por_dieta()
    {
        // Informe §2.1 (RD-18, RS-03): el revisor es el nutricionista jefe autorizado en la dieta; no hay otro permiso.
        var renal = _banco.Agregar("Dieta renal");
        var nutricionista = _banco.AgregarNutricionista(renal.Id);
        var pendiente = NuevoMenu(renal.Id, aprobado: false);

        var sinJefatura = await Pedir(RolesUsuario.Nutricionista, nutricionista.Id);
        Assert.Empty(sinJefatura.Elementos);

        nutricionista.DesignarJefe();
        var conJefatura = await Pedir(RolesUsuario.Nutricionista, nutricionista.Id);
        var elemento = Assert.Single(conJefatura.Elementos);
        Assert.Equal(TiposDePendiente.MenuPorDictaminar, elemento.Tipo);
        Assert.Equal(pendiente.Id, elemento.Id);

        nutricionista.RetirarJefe();
        var despues = await Pedir(RolesUsuario.Nutricionista, nutricionista.Id);
        Assert.Empty(despues.Elementos);
    }

    [Fact]
    public async Task La_cola_va_de_lo_mas_reciente_a_lo_mas_antiguo_mezclando_los_tipos()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var yo = _banco.AgregarNutricionista(dieta.Id);
        var ana = NuevoPaciente();
        var menu = NuevoMenu(dieta.Id, ana.Id);
        var valoracion = NuevaValoracion(menu, ana.Id, yo.Id, haceDias: 40);
        var revalorizacion = new Revalorizacion(Guid.NewGuid(), DateTime.UtcNow.AddDays(-3), yo.Id, valoracion.Id);
        _revalorizaciones.Revalorizaciones.Add(revalorizacion);
        var reciente = NuevaValoracion(menu, ana.Id, haceDias: 1);
        var antigua = NuevaValoracion(menu, ana.Id, haceDias: 5);

        var resumen = await Pedir(RolesUsuario.Nutricionista, yo.Id);

        Assert.Equal([reciente.Id, revalorizacion.Id, antigua.Id], resumen.Elementos.Select(e => e.Id));
    }

    [Fact]
    public async Task La_lista_se_recorta_pero_el_total_cuenta_todos()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var jefe = _banco.AgregarNutricionista(dieta.Id);
        jefe.DesignarJefe();
        for (var i = 0; i < ObtenerPendientesDeInicioHandler.MaximoDeElementos + 2; i++)
        {
            NuevoMenu(dieta.Id, aprobado: false);
        }

        var resumen = await Pedir(RolesUsuario.Nutricionista, jefe.Id);

        Assert.Equal(ObtenerPendientesDeInicioHandler.MaximoDeElementos + 2, resumen.Total);
        Assert.Equal(ObtenerPendientesDeInicioHandler.MaximoDeElementos, resumen.Elementos.Count);
    }

    [Fact]
    public async Task Un_nutricionista_sin_ficha_recibe_la_cola_vacia()
    {
        var resumen = await Pedir(RolesUsuario.Nutricionista, Guid.NewGuid());

        Assert.Equal(0, resumen.Total);
        Assert.Empty(resumen.Elementos);
    }

    // ---- Paciente ----

    [Fact]
    public async Task El_paciente_ve_solo_sus_valoraciones_nuevas()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var ana = NuevoPaciente("Ana");
        var luis = NuevoPaciente("Luis");
        var menu = NuevoMenu(dieta.Id, ana.Id);
        var suya = NuevaValoracion(menu, ana.Id, haceDias: 2, resultado: ResultadoNutricional.Excelente);
        NuevaValoracion(menu, ana.Id, haceDias: 12); // vieja
        NuevaValoracion(menu, luis.Id, haceDias: 1); // de otro paciente

        var resumen = await Pedir(RolesUsuario.Paciente, ana.Id);

        var pendiente = Assert.Single(resumen.Elementos);
        Assert.Equal(TiposDePendiente.ValoracionPropia, pendiente.Tipo);
        Assert.Equal(suya.Id, pendiente.Id);
        Assert.Equal(ana.Id, pendiente.ReferenciaId);
        Assert.Contains(ResultadoNutricional.Excelente.Nombre, pendiente.Titulo);
    }

    [Fact]
    public async Task La_ventana_de_novedad_del_paciente_incluye_6_dias_23_horas_y_excluye_7_dias_1_hora()
    {
        var dieta = _banco.Agregar("Dieta renal");
        var ana = NuevoPaciente("Ana");
        var menu = NuevoMenu(dieta.Id, ana.Id);
        var dentro = NuevaValoracion(menu, ana.Id, haceDias: 6 + 23d / 24);
        NuevaValoracion(menu, ana.Id, haceDias: 7 + 1d / 24); // justo fuera de la ventana

        var resumen = await Pedir(RolesUsuario.Paciente, ana.Id);

        Assert.Equal(dentro.Id, Assert.Single(resumen.Elementos).Id);
    }

    [Fact]
    public async Task Un_paciente_sin_ficha_recibe_la_cola_vacia()
    {
        var resumen = await Pedir(RolesUsuario.Paciente);

        Assert.Equal(0, resumen.Total);
        Assert.Empty(resumen.Elementos);
    }

    [Fact]
    public async Task Un_nutricionista_cuyo_token_no_trae_ficha_recibe_la_cola_vacia()
    {
        var cola = await Pedir(RolesUsuario.Nutricionista);

        Assert.Equal(0, cola.Total);
        Assert.Empty(cola.Elementos);
    }

    // ---- Despacho por rol ----

    [Fact]
    public async Task Un_rol_desconocido_recibe_403()
    {
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => Pedir("Visitante"));
    }
}
