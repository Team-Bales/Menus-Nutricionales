using System.Net;
using Bunit;
using Menus.Client.Administracion;
using Menus.Client.GestionDeMenus;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Pruebas de los menús asignados en el detalle del paciente (#390): asignar menús finales (RF-13) y registrar sus
/// servicios con la aceptación de cada ítem (RF-14).
/// </summary>
public sealed class MenusDelPacienteTests : BunitContext
{
    private static readonly Guid PacienteId = AdministracionApiFalsa.PacienteId;
    private static readonly Guid MenuFinal = MenusApiFalsa.OtroMenuId;
    private static readonly IReadOnlyList<DietaInscrita> DietaBasal = [new(CatalogoApiFalsa.DietaId, "Dieta basal")];

    private static string Ayer => DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");

    [Fact]
    public void Lista_los_menus_asignados_con_su_dieta_y_los_dias_servidos()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        api.ServiciosDelPaciente = [new(MenuFinal, CatalogoApiFalsa.DietaId, new DateOnly(2026, 11, 25), [new(CatalogoApiFalsa.AlimentoId, "Avena", true)])];

        var cut = Render(puedeGestionar: false);

        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Find("#menus-asignados").TextContent));
        Assert.Contains("Avena", cut.Markup);
        Assert.Contains("Guiso", cut.Markup);
        Assert.Contains("25/11/2026", cut.Markup);
    }

    [Fact]
    public void Un_menu_de_una_dieta_de_baja_no_ofrece_registrar_servicio()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];

        // El paciente ya no está inscrito en ninguna dieta (RS-04).
        var cut = Render<MenusDelPaciente>(ps => ps.Add(p => p.PacienteId, PacienteId).Add(p => p.PuedeGestionar, true));

        cut.WaitForAssertion(() => Assert.Contains("Dieta en la que ya no está inscrito", cut.Markup));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Registrar servicio");
    }

    [Fact]
    public void Sin_menus_asignados_usa_el_estado_vacio()
    {
        Servicios();

        var cut = Render(puedeGestionar: false);

        cut.WaitForAssertion(() => Assert.Contains("No tiene menús asignados.", cut.Find(".empty-state").TextContent));
    }

    [Fact]
    public void El_admin_ve_los_menus_sin_acciones_ni_consultas_de_menus_por_dieta()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];

        var cut = Render(puedeGestionar: false);

        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.Empty(cut.FindAll("#menu-a-asignar"));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() is "Asignar" or "Registrar servicio");
        Assert.Empty(api.DietasConsultadas);
    }

    [Fact]
    public void Solo_ofrece_menus_finales_de_sus_dietas_que_aun_no_tiene()
    {
        var api = Servicios();
        var yaAsignado = Guid.NewGuid();
        api.Menus =
        [
            .. api.Menus,
            new(yaAsignado, CatalogoApiFalsa.DietaId, DateTime.UtcNow, new(Guid.NewGuid(), "Ana Pérez"), true, 4, "Final", null, null),
        ];
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(yaAsignado)];

        var cut = Render();

        cut.WaitForAssertion(() => { Assert.DoesNotContain("loading-state", cut.Markup); cut.Find("#menu-a-asignar"); });
        var opciones = cut.FindAll("#menu-a-asignar option").Select(o => o.GetAttribute("value")).ToList();
        Assert.Contains(MenuFinal.ToString(), opciones);
        Assert.DoesNotContain(MenusApiFalsa.MenuId.ToString(), opciones);
        Assert.DoesNotContain(yaAsignado.ToString(), opciones);
        Assert.Equal([CatalogoApiFalsa.DietaId], api.DietasConsultadas);
    }

    [Fact]
    public void Sin_menus_finales_para_asignar_lo_avisa()
    {
        var api = Servicios();
        api.Menus = [.. api.Menus.Where(m => m.Estado != "Final")];

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Contains("No hay menús finales para asignar.", cut.Markup));
        Assert.Empty(cut.FindAll("#menu-a-asignar"));
    }

    [Fact]
    public void Asignar_envia_el_menu_y_el_paciente_y_lo_muestra_asignado()
    {
        var api = Servicios();
        var cut = Render();
        cut.WaitForAssertion(() => { Assert.DoesNotContain("loading-state", cut.Markup); cut.Find("#menu-a-asignar"); });

        cut.Find("#menu-a-asignar").Change(MenuFinal.ToString());
        Boton(cut, "Asignar").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((MenuFinal, PacienteId), api.UltimaAsignacion);
            Assert.Contains("Menú asignado.", cut.Markup);
            Assert.Contains("Avena", cut.Find("#menus-asignados").TextContent);
        });
    }

    [Fact]
    public void Asignar_sin_elegir_un_menu_avisa_y_no_llama_a_la_api()
    {
        var api = Servicios();
        var cut = Render();
        cut.WaitForAssertion(() => { Assert.DoesNotContain("loading-state", cut.Markup); cut.Find("#menu-a-asignar"); });

        Boton(cut, "Asignar").Click();

        cut.WaitForAssertion(() => Assert.Contains("Elige un menú.", cut.Markup));
        Assert.Null(api.UltimaAsignacion);
    }

    [Fact]
    public void Un_409_al_asignar_se_muestra_con_el_mensaje_de_la_api()
    {
        var api = Servicios();
        api.ErrorAlAsignar = new ApiException(HttpStatusCode.Conflict, "El paciente no está inscrito en la dieta del menú.");
        var cut = Render();
        cut.WaitForAssertion(() => { Assert.DoesNotContain("loading-state", cut.Markup); cut.Find("#menu-a-asignar"); });

        cut.Find("#menu-a-asignar").Change(MenuFinal.ToString());
        Boton(cut, "Asignar").Click();

        cut.WaitForAssertion(() => Assert.Equal("El paciente no está inscrito en la dieta del menú.", cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Registrar_un_servicio_envia_la_fecha_y_la_aceptacion_de_cada_item()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        var cut = Render();
        AbrirServicio(cut);
        cut.Find("#fecha-servicio").Change(Ayer);
        cut.Find($"#acepto-{CatalogoApiFalsa.PlatoId}").Change(false);
        cut.Find("#formulario-servicio").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Servicio registrado.", cut.Markup));
        var (menu, paciente, servicio) = api.UltimoServicio!.Value;
        Assert.Equal((MenuFinal, PacienteId), (menu, paciente));
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today.AddDays(-1)), servicio.Fecha);
        Assert.Equal(
            [(CatalogoApiFalsa.AlimentoId, true), (CatalogoApiFalsa.PlatoId, false)],
            servicio.Consumos.Select(c => (c.ItemId, c.Aceptacion)).ToList());
        Assert.Empty(cut.FindAll("#formulario-servicio"));
        Assert.Contains(DateTime.Today.AddDays(-1).ToString("dd/MM/yyyy"), cut.Markup);
    }

    [Fact]
    public void Por_defecto_cada_item_esta_aceptado_y_la_fecha_es_hoy()
    {
        var instante = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
        var hoy = DateOnly.FromDateTime(instante.DateTime);
        var api = Servicios(new FakeTimeProvider(instante));
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        var cut = Render();
        AbrirServicio(cut);

        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-servicio").GetAttribute("value"));
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-servicio").GetAttribute("max"));
        Assert.NotNull(cut.Find($"#acepto-{CatalogoApiFalsa.AlimentoId}").GetAttribute("checked"));
    }

    [Fact]
    public void Una_fecha_futura_se_avisa_y_no_llama_a_la_api()
    {
        var instante = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
        var hoy = DateOnly.FromDateTime(instante.DateTime);
        var api = Servicios(new FakeTimeProvider(instante));
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        var cut = Render();
        AbrirServicio(cut);
        cut.Find("#fecha-servicio").Change(hoy.AddDays(1).ToString("yyyy-MM-dd"));
        cut.Find("#formulario-servicio").Submit();

        cut.WaitForAssertion(() => Assert.Contains("La fecha del servicio no puede ser futura.", cut.Markup));
        Assert.Null(api.UltimoServicio);
    }

    [Fact]
    public void Un_error_al_registrar_el_servicio_se_muestra_y_conserva_lo_marcado()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        api.ErrorAlRegistrarServicio = new ApiException(HttpStatusCode.Conflict, "Ya se le sirvió ese día.");
        var cut = Render();
        AbrirServicio(cut);
        cut.Find("#fecha-servicio").Change(Ayer);
        cut.Find($"#acepto-{CatalogoApiFalsa.PlatoId}").Change(false);
        cut.Find("#formulario-servicio").Submit();

        cut.WaitForAssertion(() => Assert.Equal("Ya se le sirvió ese día.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Equal(Ayer, cut.Find("#fecha-servicio").GetAttribute("value"));
        Assert.Null(cut.Find($"#acepto-{CatalogoApiFalsa.PlatoId}").GetAttribute("checked"));
    }

    [Fact]
    public void Cancelar_cierra_el_formulario_sin_registrar()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        var cut = Render();
        AbrirServicio(cut);
        Boton(cut, "Cancelar").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#formulario-servicio")));
        Assert.Null(api.UltimoServicio);
    }

    [Fact]
    public void Un_menu_asignado_que_ya_no_es_final_no_permite_registrar_servicios()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal, estado: "Rechazado")];

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Contains("Avena", cut.Markup));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Registrar servicio");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Un_error_al_cargar_muestra_el_aviso(bool esSinConexion)
    {
        var api = Servicios();
        api.ErrorAlListarDelPaciente = esSinConexion
            ? new HttpRequestException("Failed to fetch")
            : new ApiException(HttpStatusCode.InternalServerError, "No se pudieron cargar los menús.");

        var cut = Render();

        var esperado = esSinConexion ? MensajesDeConexion.SinServidor : "No se pudieron cargar los menús.";
        cut.WaitForAssertion(() => Assert.Equal(esperado, cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Sin_servidor_al_asignar_muestra_el_aviso_de_conexion()
    {
        var api = Servicios();
        api.ErrorAlAsignar = new TaskCanceledException();
        var cut = Render();
        cut.WaitForAssertion(() => { Assert.DoesNotContain("loading-state", cut.Markup); cut.Find("#menu-a-asignar"); });

        cut.Find("#menu-a-asignar").Change(MenuFinal.ToString());
        Boton(cut, "Asignar").Click();

        cut.WaitForAssertion(() => Assert.Equal(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Mientras_carga_usa_el_estado_de_carga_compartido()
    {
        var pausa = new TaskCompletionSource();
        var api = Servicios();
        api.PausaAlListarDelPaciente = pausa;

        var cut = Render();

        Assert.Contains("loading-state", cut.Markup);
        pausa.SetResult();
        cut.WaitForAssertion(() => Assert.DoesNotContain("loading-state", cut.Markup));
    }

    [Fact]
    public void Volver_a_marcar_un_item_lo_registra_como_aceptado()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        var cut = Render();
        AbrirServicio(cut);
        cut.Find($"#acepto-{CatalogoApiFalsa.PlatoId}").Change(false);
        cut.Find($"#acepto-{CatalogoApiFalsa.PlatoId}").Change(true);
        cut.Find("#formulario-servicio").Submit();

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimoServicio));
        Assert.All(api.UltimoServicio!.Value.Servicio.Consumos, c => Assert.True(c.Aceptacion));
    }

    [Fact]
    public void Una_fecha_vacia_conserva_la_anterior()
    {
        var instante = new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
        var hoy = DateOnly.FromDateTime(instante.DateTime);
        var api = Servicios(new FakeTimeProvider(instante));
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        var cut = Render();
        AbrirServicio(cut);
        cut.Find("#fecha-servicio").Change("");
        cut.Find("#formulario-servicio").Submit();

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimoServicio));
        Assert.Equal(hoy, api.UltimoServicio!.Value.Servicio.Fecha);
    }

    [Fact]
    public void Un_segundo_clic_mientras_asigna_no_repite_la_asignacion()
    {
        var pausa = new TaskCompletionSource();
        var api = Servicios();
        api.PausaAlAsignar = pausa;
        var cut = Render();
        cut.WaitForAssertion(() => { Assert.DoesNotContain("loading-state", cut.Markup); cut.Find("#menu-a-asignar"); });
        cut.Find("#menu-a-asignar").Change(MenuFinal.ToString());

        Boton(cut, "Asignar").Click();
        Boton(cut, "Asignar").Click();
        pausa.SetResult();

        cut.WaitForAssertion(() => Assert.Contains("Menú asignado.", cut.Markup));
        Assert.Equal(1, api.Asignaciones);
    }

    [Fact]
    public void Volver_a_pintar_con_el_mismo_paciente_no_repite_las_consultas()
    {
        var api = Servicios();
        var cut = Render(puedeGestionar: false);
        cut.WaitForAssertion(() => Assert.Contains("No tiene menús asignados.", cut.Markup));

        cut.Render(ps => ps
            .Add(p => p.PacienteId, PacienteId)
            .Add(p => p.Dietas, DietaBasal)
            .Add(p => p.DietasAsignables, (IReadOnlyList<DietaInscrita>)[])
            .Add(p => p.PuedeGestionar, false));

        Assert.Equal(1, api.ListadosDelPaciente);
    }

    [Fact]
    public void Si_cambian_sus_dietas_o_el_paciente_vuelve_a_cargar()
    {
        var api = Servicios();
        var cut = Render(puedeGestionar: false);
        cut.WaitForAssertion(() => Assert.Equal(1, api.ListadosDelPaciente));

        cut.Render(ps => ps
            .Add(p => p.PacienteId, PacienteId)
            .Add(p => p.Dietas, (IReadOnlyList<DietaInscrita>)[.. DietaBasal])
            .Add(p => p.DietasAsignables, (IReadOnlyList<DietaInscrita>)[])
            .Add(p => p.PuedeGestionar, false));
        cut.WaitForAssertion(() => Assert.Equal(2, api.ListadosDelPaciente));

        cut.Render(ps => ps
            .Add(p => p.PacienteId, Guid.NewGuid())
            .Add(p => p.Dietas, DietaBasal)
            .Add(p => p.DietasAsignables, (IReadOnlyList<DietaInscrita>)[])
            .Add(p => p.PuedeGestionar, false));
        cut.WaitForAssertion(() => Assert.Equal(3, api.ListadosDelPaciente));
    }

    [Fact]
    public void Un_menu_de_una_dieta_en_la_que_ya_no_esta_inscrito_lo_dice()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal, dieta: Guid.NewGuid())];

        var cut = Render(puedeGestionar: false);

        cut.WaitForAssertion(() => Assert.StartsWith(
            "Dieta en la que ya no está inscrito ·",
            cut.Find("#menus-asignados .list-row-title").TextContent.Trim()));
    }

    [Fact]
    public void Un_dia_anterior_a_la_aprobacion_se_avisa_y_no_llama_a_la_api()
    {
        var aprobado = DateTime.UtcNow.Date.AddDays(-2);
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal, aprobadoEl: aprobado)];
        var cut = Render();
        AbrirServicio(cut);
        Assert.Equal(aprobado.ToString("yyyy-MM-dd"), cut.Find("#fecha-servicio").GetAttribute("min"));
        Assert.Equal("ayuda-fecha-servicio", cut.Find("#fecha-servicio").GetAttribute("aria-describedby"));
        Assert.Contains("UTC", cut.Find("#ayuda-fecha-servicio").TextContent);
        cut.Find("#fecha-servicio").Change(aprobado.AddDays(-1).ToString("yyyy-MM-dd"));
        cut.Find("#formulario-servicio").Submit();

        cut.WaitForAssertion(() => Assert.Contains($"El menú se aprobó el {aprobado:dd/MM/yyyy}: no puede servirse antes.", cut.Markup));
        Assert.Null(api.UltimoServicio);
    }

    [Fact]
    public void Un_menu_sin_dictamen_no_muestra_la_ayuda_de_la_aprobacion()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        var cut = Render();
        AbrirServicio(cut);

        Assert.Empty(cut.FindAll("#ayuda-fecha-servicio"));
        Assert.Null(cut.Find("#fecha-servicio").GetAttribute("aria-describedby"));
    }

    [Fact]
    public void Un_dia_ya_servido_se_avisa_y_no_llama_a_la_api()
    {
        var api = Servicios();
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        var ayer = DateOnly.FromDateTime(DateTime.Today.AddDays(-1));
        api.ServiciosDelPaciente = [new(MenuFinal, CatalogoApiFalsa.DietaId, ayer, [])];
        var cut = Render();
        AbrirServicio(cut);
        cut.Find("#fecha-servicio").Change(Ayer);
        cut.Find("#formulario-servicio").Submit();

        cut.WaitForAssertion(() => Assert.Contains($"Ya hay un servicio registrado el {ayer:dd/MM/yyyy}.", cut.Markup));
        Assert.Null(api.UltimoServicio);
    }

    [Fact]
    public void Ofrece_los_menus_finales_de_todas_las_paginas_de_la_dieta()
    {
        var api = Servicios();
        api.PaginarComoLaApi = true;
        api.Menus = [.. Enumerable.Range(0, 130).Select(i => new MenuResumen(
            Guid.NewGuid(), CatalogoApiFalsa.DietaId, DateTime.UtcNow.AddMinutes(-i), new(Guid.NewGuid(), "Ana Pérez"),
            true, 4, "Final", null, null))];

        var cut = Render();

        cut.WaitForAssertion(() => { Assert.DoesNotContain("loading-state", cut.Markup); cut.Find("#menu-a-asignar"); });
        Assert.Equal(130, cut.FindAll("#menu-a-asignar option").Count - 1);
        Assert.Equal(2, api.UltimaConsulta!.Value.Page);
    }

    [Fact]
    public void Un_dia_valido_tras_la_aprobacion_se_registra_aunque_haya_otros_servicios()
    {
        var api = Servicios();
        var otroMenu = Guid.NewGuid();
        var ayer = DateOnly.FromDateTime(DateTime.Today.AddDays(-1));
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal, aprobadoEl: DateTime.UtcNow.Date.AddDays(-5))];
        api.ServiciosDelPaciente =
        [
            new(MenuFinal, CatalogoApiFalsa.DietaId, ayer.AddDays(-1), []),
            new(otroMenu, CatalogoApiFalsa.DietaId, ayer, []),
        ];
        var cut = Render();
        AbrirServicio(cut);
        cut.Find("#fecha-servicio").Change(Ayer);
        cut.Find("#formulario-servicio").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Servicio registrado.", cut.Markup));
        Assert.Equal(ayer, api.UltimoServicio!.Value.Servicio.Fecha);
    }

    [Fact]
    public void Si_la_api_declara_mas_menus_de_los_que_devuelve_no_se_queda_pidiendo_paginas()
    {
        var api = Servicios();
        api.PaginarComoLaApi = true;
        api.Total = 1000;

        var cut = Render();

        cut.WaitForAssertion(() => { Assert.DoesNotContain("loading-state", cut.Markup); cut.Find("#menu-a-asignar"); });
        Assert.Equal(2, api.UltimaConsulta!.Value.Page);
    }

    [Fact]
    public void Usa_fecha_utc_para_hoy_y_no_fecha_local_en_servicios()
    {
        // Igual que en PanelPaciente: el cliente debe usar fecha UTC para "Hoy"
        var api = Servicios();
        var hoyUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal, aprobadoEl: DateTime.UtcNow.Date.AddDays(-1))];
        var cut = Render();
        AbrirServicio(cut);

        // El input de fecha debe tener max = fecha UTC de hoy
        Assert.Equal(hoyUtc.ToString("yyyy-MM-dd"), cut.Find("#fecha-servicio").GetAttribute("max"));
        // El valor por defecto debe ser la fecha UTC de hoy
        Assert.Equal(hoyUtc.ToString("yyyy-MM-dd"), cut.Find("#fecha-servicio").GetAttribute("value"));

        // Registra servicio con fecha UTC de hoy
        cut.Find("#fecha-servicio").Change(hoyUtc.ToString("yyyy-MM-dd"));
        cut.Find("#formulario-servicio").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Servicio registrado.", cut.Markup));
        Assert.Equal(hoyUtc, api.UltimoServicio!.Value.Servicio.Fecha);
    }

    [Fact]
    public void Menu_aprobado_tarde_en_utc_no_tiene_min_mayor_que_max_en_servicios()
    {
        // Mismo caso que en PanelPaciente: menú aprobado tarde en UTC
        var api = Servicios();
        var aprobadoUtc = DateTime.UtcNow.Date;
        var hoyUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal, aprobadoEl: aprobadoUtc)];
        var cut = Render();
        AbrirServicio(cut);

        var max = cut.Find("#fecha-servicio").GetAttribute("max");
        var min = cut.Find("#fecha-servicio").GetAttribute("min");

        // min no debe ser mayor que max
        Assert.NotNull(min);
        Assert.NotNull(max);
        Assert.True(DateOnly.Parse(min) <= DateOnly.Parse(max), $"min ({min}) > max ({max})");
    }

    [Fact]
    public void Con_reloj_fijado_a_23_30_utc_hoy_es_el_dia_d_en_servicios()
    {
        // Día D a las 23:30 UTC: "hoy" debe ser D aunque el entorno real sea otro día.
        var instante = new DateTimeOffset(2026, 6, 15, 23, 30, 0, TimeSpan.Zero);
        var hoy = DateOnly.FromDateTime(instante.DateTime);
        var api = Servicios(new FakeTimeProvider(instante));
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal, aprobadoEl: hoy.AddDays(-1).ToDateTime(TimeOnly.MinValue))];
        var cut = Render();
        AbrirServicio(cut);

        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-servicio").GetAttribute("max"));
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-servicio").GetAttribute("value"));

        cut.Find("#fecha-servicio").Change(hoy.ToString("yyyy-MM-dd"));
        cut.Find("#formulario-servicio").Submit();
        cut.WaitForAssertion(() => Assert.Contains("Servicio registrado.", cut.Markup));
        Assert.Equal(hoy, api.UltimoServicio!.Value.Servicio.Fecha);
    }

    [Fact]
    public void Con_reloj_fijado_a_00_30_utc_del_dia_siguiente_hoy_es_ese_dia_en_servicios()
    {
        // Día D+1 a las 00:30 UTC: "hoy" debe ser D+1, no D.
        var instante = new DateTimeOffset(2026, 6, 16, 0, 30, 0, TimeSpan.Zero);
        var hoy = DateOnly.FromDateTime(instante.DateTime);
        var api = Servicios(new FakeTimeProvider(instante));
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal)];
        var cut = Render();
        AbrirServicio(cut);

        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-servicio").GetAttribute("max"));
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-servicio").GetAttribute("value"));
    }

    [Fact]
    public void Menu_aprobado_hoy_en_utc_min_igual_max_nunca_mayor_en_servicios()
    {
        // Menú aprobado hoy (D) a las 23:00 UTC; el reloj marca 23:30 UTC del mismo día.
        // min (aprobación) y max (hoy) deben ser D, nunca min > max.
        var instante = new DateTimeOffset(2026, 6, 15, 23, 30, 0, TimeSpan.Zero);
        var aprobado = DateOnly.FromDateTime(instante.DateTime);
        var hoy = DateOnly.FromDateTime(instante.DateTime);
        var api = Servicios(new FakeTimeProvider(instante));
        api.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuFinal, aprobadoEl: aprobado.ToDateTime(TimeOnly.MinValue))];
        var cut = Render();
        AbrirServicio(cut);

        var max = cut.Find("#fecha-servicio").GetAttribute("max");
        var min = cut.Find("#fecha-servicio").GetAttribute("min");
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), max);
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), min);
        Assert.NotNull(min);
        Assert.NotNull(max);
        Assert.True(DateOnly.Parse(min) <= DateOnly.Parse(max), $"min ({min}) > max ({max})");
    }

    private MenusApiFalsa Servicios(TimeProvider? tiempo = null)
    {
        var api = new MenusApiFalsa();
        Services.AddSingleton<IMenusApi>(api);
        Services.AddSingleton(tiempo ?? TimeProvider.System);
        return api;
    }

    private IRenderedComponent<MenusDelPaciente> Render(bool puedeGestionar = true)
        => Render<MenusDelPaciente>(ps => ps
            .Add(p => p.PacienteId, PacienteId)
            .Add(p => p.Dietas, DietaBasal)
            .Add(p => p.DietasAsignables, puedeGestionar ? DietaBasal : [])
            .Add(p => p.PuedeGestionar, puedeGestionar));

    /// <summary>
    /// Abre el formulario del servicio con la sección ya cargada: el falso responde de forma asíncrona, como la API, y
    /// un clic antes de que termine de pintar puede llegar a un manejador que ya no existe (#366/#369).
    /// </summary>
    private static void AbrirServicio(IRenderedComponent<MenusDelPaciente> cut)
    {
        cut.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("loading-state", cut.Markup);
            Assert.NotNull(Boton(cut, "Registrar servicio"));
        });
        Boton(cut, "Registrar servicio").Click();
        cut.WaitForElement("#formulario-servicio");
    }

    private static AngleSharp.Dom.IElement Boton(IRenderedComponent<MenusDelPaciente> cut, string texto)
        => cut.FindAll("button").First(b => b.TextContent.Trim() == texto);
}
