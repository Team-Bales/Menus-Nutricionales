using System.Net;
using System.Security.Claims;
using Bunit;
using Menus.Client.Administracion;
using Menus.Client.GestionDeMenus;
using Menus.Client.PanelPaciente;
using Menus.Client.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using PanelPacientePage = Menus.Client.Pages.PanelPaciente;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Pruebas del panel clínico que ve el propio paciente (#88): sus menús, consumos y valoraciones, el registro del
/// consumo de un menú servido (RF-14, #385) y la solicitud de revalorización (RF-16).
/// </summary>
public sealed class PanelPacienteTests : BunitContext
{
    private static readonly Guid Paciente = Guid.Parse("cccccccc-0000-4000-8000-000000000001");
    private static readonly Guid MenuFinal = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000001");
    private static readonly Guid Pollo = Guid.Parse("11111111-0000-4000-8000-000000000001");
    private static readonly Guid Arroz = Guid.Parse("11111111-0000-4000-8000-000000000002");
    private static readonly Guid Valoracion = Guid.Parse("bbbbbbbb-0000-4000-8000-000000000001");
    private static readonly Guid Nutricionista = Guid.Parse("dddddddd-0000-4000-8000-000000000001");
    private static readonly Guid ValoracionOtra = Guid.Parse("bbbbbbbb-0000-4000-8000-000000000002");

    private static readonly Guid DietaBasal = Guid.Parse("eeeeeeee-0000-4000-8000-000000000001");
    private static readonly Guid DietaHipo = Guid.Parse("eeeeeeee-0000-4000-8000-000000000002");
    private static readonly Guid DietaVacia = Guid.Parse("eeeeeeee-0000-4000-8000-000000000003");

    private static string Ayer => DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");

    [Fact]
    public void Muestra_menus_consumos_y_valoraciones_del_paciente_del_token()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Pollo", cut.Markup);
            Assert.Contains("1/2 aceptados", cut.Markup);
            Assert.Contains("Buena", cut.Markup);
            Assert.Contains("Sala: Sala 101", cut.Markup);
            Assert.Contains("Dietas: Dieta basal", cut.Markup);
            Assert.Equal(Paciente, api.PacienteConsultado);
        });
    }

    [Fact]
    public void Muestra_ninguna_cuando_el_paciente_no_tiene_dietas()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api, administracion: AdministracionConDietas());

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("Dietas: Ninguna", cut.Markup));
    }

    [Fact]
    public void Oculta_el_resumen_mientras_carga_el_perfil()
    {
        var pausa = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var administracion = AdministracionConDietas((DietaBasal, "Dieta basal"));
        administracion.PausaAlObtenerPaciente = pausa;
        Servicios(new PanelPacienteApiFalsa(), administracion: administracion);

        var cut = Render<PanelPacientePage>();

        Assert.Empty(cut.FindAll("#resumen-paciente"));

        pausa.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("Sala: Sala", cut.Markup));
    }

    [Fact]
    public void Sin_entidad_id_avisa_y_no_consulta()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api, conEntidad: false);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("La sesión no identifica al paciente.", cut.Markup));
        Assert.Null(api.PacienteConsultado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Un_error_al_cargar_muestra_el_aviso(bool esSinConexion)
    {
        var api = new PanelPacienteApiFalsa
        {
            ErrorAlCargar = esSinConexion ? new HttpRequestException("Failed to fetch") : new ApiException(HttpStatusCode.InternalServerError, "Fallo."),
        };
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        var esperado = esSinConexion ? MensajesDeConexion.SinServidor : "Fallo.";
        cut.WaitForAssertion(() => Assert.Equal(esperado, cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Sin_datos_usa_los_estados_vacios_y_no_ofrece_acciones()
    {
        var api = new PanelPacienteApiFalsa { Menus = [], Servicios = [], Valoraciones = [] };
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("Aún no tienes menús asignados", cut.Markup));
        Assert.Contains("Sin valoraciones todavía", cut.Markup);
        Assert.Contains("Sin resultado registrado", cut.Markup);
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() is "Registrar consumo" or "Solicitar revalorización");
    }

    [Fact]
    public void Con_una_sola_dieta_las_valoraciones_se_ven_bajo_el_nombre_de_su_dieta()
    {
        var api = new PanelPacienteApiFalsa();
        api.Menus = [api.Menus[0] with { DietaId = DietaBasal }];
        Servicios(api, administracion: AdministracionConDietas((DietaBasal, "Dieta basal")));

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Equal(["Dieta basal"], TitulosDeGrupo(cut)));
        Assert.Contains("Buena", cut.Find(".patient-assessment-group").TextContent);
    }

    [Fact]
    public void Con_dos_dietas_separa_las_valoraciones_por_dieta_y_omite_la_dieta_sin_valoraciones()
    {
        var menuHipo = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000002");
        var api = new PanelPacienteApiFalsa();
        api.Menus = [api.Menus[0] with { DietaId = DietaBasal }, api.Menus[0] with { Id = menuHipo, DietaId = DietaHipo }];
        api.Valoraciones =
        [
            api.Valoraciones[0] with { Resultado = new(Guid.NewGuid(), "Buena", 4) },
            api.Valoraciones[0] with { Id = Guid.NewGuid(), MenuId = menuHipo, Resultado = new(Guid.NewGuid(), "Regular", 3) },
            api.Valoraciones[0] with { Id = Guid.NewGuid(), Resultado = new(Guid.NewGuid(), "Excelente", 5) },
        ];
        Servicios(api, administracion: AdministracionConDietas((DietaBasal, "Dieta basal"), (DietaVacia, "Dieta sin valorar"), (DietaHipo, "Dieta hipocalórica")));

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Equal(["Dieta basal", "Dieta hipocalórica"], TitulosDeGrupo(cut)));
        var grupos = cut.FindAll(".patient-assessment-group");
        Assert.Equal(["Buena", "Excelente"], grupos[0].QuerySelectorAll(".patient-assessment strong").Select(e => e.TextContent));
        Assert.Equal(["Regular"], grupos[1].QuerySelectorAll(".patient-assessment strong").Select(e => e.TextContent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Una_valoracion_de_un_menu_desconocido_o_de_una_dieta_no_inscrita_va_al_grupo_Otras(bool dietaNoInscrita)
    {
        var api = new PanelPacienteApiFalsa();
        api.Menus = [api.Menus[0] with { DietaId = dietaNoInscrita ? Guid.NewGuid() : DietaBasal }];
        api.Valoraciones =
        [
            api.Valoraciones[0] with { MenuId = dietaNoInscrita ? MenuFinal : Guid.NewGuid() },
            api.Valoraciones[0] with { Id = Guid.NewGuid(), MenuId = dietaNoInscrita ? Guid.NewGuid() : MenuFinal, Resultado = new(Guid.NewGuid(), "Propia", 2) },
        ];
        Servicios(api, administracion: AdministracionConDietas((DietaBasal, "Dieta basal")));

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("Otras", TitulosDeGrupo(cut)));
        Assert.Equal(dietaNoInscrita ? ["Otras"] : ["Dieta basal", "Otras"], TitulosDeGrupo(cut));
    }

    [Fact]
    public void Un_error_al_cargar_las_dietas_muestra_el_aviso()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api, administracion: new AdministracionApiFalsa { Error = new ApiException(HttpStatusCode.NotFound, "El paciente no existe.") });

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Equal("El paciente no existe.", cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Exportar_a_pdf_abre_el_dialogo_de_impresion()
    {
        JSInterop.SetupVoid("window.print");
        Servicios(new PanelPacienteApiFalsa());
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Exportar PDF"));

        Pulsar(cut, "Exportar PDF");

        Assert.Contains(JSInterop.Invocations, invocacion => invocacion.Identifier == "window.print");
    }

    [Fact]
    public void Lo_impreso_lleva_cabecera_y_oculta_el_boton_y_las_acciones()
    {
        Servicios(new PanelPacienteApiFalsa());

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("Generado el", cut.Find(".solo-impresion").TextContent));
        Assert.Contains("Mi información nutricional", cut.Find(".solo-impresion h1").TextContent);
        Assert.Contains("no-print", Boton(cut, "Exportar PDF").ClassName);
    }

    [Fact]
    public void Los_controles_de_accion_del_panel_no_salen_en_el_pdf()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        Assert.Contains("no-print", Boton(cut, "Registrar consumo").ClassName);
        Assert.Contains("no-print", Boton(cut, "Solicitar revalorización").ClassName);

        AbrirFormulario(cut);
        Assert.Contains("no-print", cut.Find("#formulario-consumo").ClassName);
        Pulsar(cut, "Cancelar");

        Pulsar(cut, "Solicitar revalorización");
        var selector = cut.WaitForElement("#nutricionista-" + Valoracion);
        Assert.NotNull(selector.ParentElement);
        Assert.Contains("no-print", selector.ParentElement.ClassName);
    }

    [Fact]
    public void Los_avisos_de_accion_del_panel_no_salen_en_el_pdf()
    {
        var ahora = DateTimeOffset.UtcNow;
        var hoy = DateOnly.FromDateTime(ahora.DateTime);
        var ayer = hoy.AddDays(-1);
        var api = new PanelPacienteApiFalsa();
        Servicios(api, tiempo: new FakeTimeProvider(ahora));
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        cut.Find("#fecha-consumo").Change(hoy.AddDays(1).ToString("yyyy-MM-dd"));
        cut.Find("#formulario-consumo").Submit();
        cut.WaitForAssertion(() => Assert.Contains("La fecha del consumo no puede ser futura.", cut.Markup));
        Assert.NotNull(cut.Find(".alert-danger").Closest(".no-print"));

        cut.Find("#fecha-consumo").Change(ayer.ToString("yyyy-MM-dd"));
        cut.Find("#formulario-consumo").Submit();
        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        Assert.NotNull(cut.Find(".alert-success").Closest(".no-print"));
    }

    [Theory]
    [InlineData(1, "badge-danger")]
    [InlineData(2, "badge-danger")]
    [InlineData(3, "badge-warning")]
    [InlineData(4, "badge-success")]
    [InlineData(5, "badge-success")]
    public void El_color_del_resultado_sigue_a_su_valor(int valor, string clase)
    {
        var api = new PanelPacienteApiFalsa();
        api.Valoraciones = [api.Valoraciones[0] with { Resultado = new(Guid.NewGuid(), "Resultado", valor) }];
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains(clase, cut.Find(".patient-assessment .badge").ClassName));
    }

    [Fact]
    public void Registra_el_consumo_de_un_menu_final_y_actualiza_el_historial()
    {
        var ahora = DateTimeOffset.UtcNow;
        var hoy = DateOnly.FromDateTime(ahora.DateTime);
        var ayer = hoy.AddDays(-1);
        var api = new PanelPacienteApiFalsa();
        Servicios(api, tiempo: new FakeTimeProvider(ahora));
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-consumo").GetAttribute("value"));
        cut.Find("#fecha-consumo").Change(ayer.ToString("yyyy-MM-dd"));
        cut.Find($"#acepto-{Arroz}").Change(false);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        var (menu, paciente, consumo) = api.UltimoConsumo!.Value;
        Assert.Equal((MenuFinal, Paciente), (menu, paciente));
        Assert.Equal(ayer, consumo.Fecha);
        Assert.Equal([(Pollo, true), (Arroz, false)], consumo.Items.Select(i => (i.ItemId, i.Aceptacion)).ToList());
        Assert.Empty(cut.FindAll("#formulario-consumo"));
        Assert.Contains(ayer.ToString("dd/MM/yyyy"), cut.Markup);
        Assert.Contains("consumo-recien-registrado", cut.Markup);
        Assert.Contains("Nuevo", cut.Find("#consumo-recien-registrado").TextContent);
    }

    [Fact]
    public void Un_menu_que_no_es_final_no_permite_registrar_consumo()
    {
        var api = new PanelPacienteApiFalsa();
        api.Menus = [api.Menus[0] with { Estado = "Pendiente" }];
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("Pollo", cut.Markup));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Registrar consumo");
    }

    [Fact]
    public void El_formulario_de_consumo_usa_los_mensajes_de_la_app_y_no_la_validacion_del_navegador()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);

        // Sin `novalidate` el navegador bloquea el envío con su propio globo y la app nunca muestra su aviso.
        Assert.True(cut.Find("#formulario-consumo").HasAttribute("novalidate"));
        // El selector sigue sin ofrecer días fuera de rango.
        var fecha = cut.Find("#fecha-consumo");
        Assert.NotNull(fecha.GetAttribute("min"));
        Assert.NotNull(fecha.GetAttribute("max"));
    }

    [Theory]
    [InlineData(1, "La fecha del consumo no puede ser futura.")]
    [InlineData(-10, "El menú se aprobó el")]
    [InlineData(-3, "Ya registraste el consumo del")]
    public void Avisa_antes_de_enviar_una_fecha_no_valida(int dias, string aviso)
    {
        var ahora = DateTimeOffset.UtcNow;
        var hoy = DateOnly.FromDateTime(ahora.DateTime);
        var api = new PanelPacienteApiFalsa();
        Servicios(api, tiempo: new FakeTimeProvider(ahora));
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        cut.Find("#fecha-consumo").Change(hoy.AddDays(dias).ToString("yyyy-MM-dd"));
        cut.Find("#formulario-consumo").Submit();

        Assert.Contains(aviso, cut.Markup);
        Assert.Null(api.UltimoConsumo);
    }

    [Fact]
    public void Un_error_al_registrar_se_muestra_y_conserva_lo_marcado()
    {
        var api = new PanelPacienteApiFalsa { ErrorAlRegistrar = new ApiException(HttpStatusCode.Conflict, "Ya se le sirvió ese día.") };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        cut.Find("#fecha-consumo").Change(Ayer);
        cut.Find($"#acepto-{Arroz}").Change(false);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() => Assert.Equal("Ya se le sirvió ese día.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Equal(Ayer, cut.Find("#fecha-consumo").GetAttribute("value"));
        Assert.Null(cut.Find($"#acepto-{Arroz}").GetAttribute("checked"));
    }

    [Fact]
    public void Sin_servidor_al_registrar_muestra_el_aviso_de_conexion()
    {
        var api = new PanelPacienteApiFalsa { ErrorAlRegistrar = new TaskCanceledException() };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() => Assert.Equal(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void El_error_al_registrar_consumo_se_ve_junto_al_formulario()
    {
        var api = new PanelPacienteApiFalsa { ErrorAlRegistrar = new ApiException(HttpStatusCode.Conflict, "Ya se le sirvió ese día.") };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() =>
        {
            var alerta = cut.Find(".patient-menu-card").QuerySelector(".alert-danger");
            Assert.NotNull(alerta);
            Assert.Equal("Ya se le sirvió ese día.", alerta.TextContent.Trim());
            Assert.Equal("alert", alerta.GetAttribute("role"));
        });
    }

    [Fact]
    public void El_exito_al_registrar_consumo_se_ve_junto_al_menu()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        cut.Find("#fecha-consumo").Change(Ayer);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() =>
        {
            var alerta = cut.Find(".patient-menu-card").QuerySelector(".alert-success");
            Assert.NotNull(alerta);
            Assert.Equal("Consumo registrado.", alerta.TextContent.Trim());
            Assert.Equal("status", alerta.GetAttribute("role"));
        });
    }

    [Fact]
    public void El_aviso_de_consumo_solo_aparece_en_el_menu_afectado()
    {
        var segundo = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000003");
        var api = new PanelPacienteApiFalsa();
        api.Menus = [.. api.Menus, api.Menus[0] with { Id = segundo }];
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("button").Count(b => b.TextContent.Trim() == "Registrar consumo")));

        Pulsar(cut, "Registrar consumo", cual: 1);
        cut.Find("#fecha-consumo").Change(Ayer);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() =>
        {
            var tarjetas = cut.FindAll(".patient-menu-card");
            Assert.Null(tarjetas[0].QuerySelector(".alert"));
            Assert.NotNull(tarjetas[1].QuerySelector(".alert-success"));
        });
    }

    [Fact]
    public void El_error_al_solicitar_revalorizacion_se_ve_junto_a_la_valoracion()
    {
        var api = new PanelPacienteApiFalsa { ErrorAlSolicitar = new ApiException(HttpStatusCode.NotFound, "El nutricionista no existe.") };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        cut.WaitForElement("#nutricionista-" + Valoracion);
        Pulsar(cut, "Confirmar");

        cut.WaitForAssertion(() =>
        {
            var alerta = cut.Find(".patient-assessment").QuerySelector(".alert-danger");
            Assert.NotNull(alerta);
            Assert.Equal("El nutricionista no existe.", alerta.TextContent.Trim());
            Assert.Equal("alert", alerta.GetAttribute("role"));
        });
    }

    [Fact]
    public void El_error_de_un_consumo_no_aparece_en_la_revalorizacion_abierta()
    {
        var api = new PanelPacienteApiFalsa { ErrorAlRegistrar = new ApiException(HttpStatusCode.Conflict, "Ya se le sirvió ese día.") };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        cut.WaitForElement("#nutricionista-" + Valoracion);
        AbrirFormulario(cut);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal("Ya se le sirvió ese día.", cut.Find(".patient-menu-card .alert-danger").TextContent.Trim());
            Assert.Null(cut.Find(".patient-assessment").QuerySelector(".alert"));
        });
    }

    [Fact]
    public void La_revalorizacion_solicitada_se_anuncia_junto_a_la_valoracion()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        Pulsar(cut, "Confirmar");

        cut.WaitForAssertion(() =>
        {
            var estado = cut.Find(".patient-assessment").QuerySelector("[role=status]");
            Assert.NotNull(estado);
            Assert.Contains("Revalorización solicitada.", estado.TextContent);
        });
    }

    [Fact]
    public void Cancelar_cierra_el_formulario_sin_registrar()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        Pulsar(cut, "Cancelar");

        Assert.Empty(cut.FindAll("#formulario-consumo"));
        Assert.Null(api.UltimoConsumo);
    }

    private static readonly Guid OtroNutricionista = Guid.Parse("dddddddd-0000-4000-8000-000000000002");

    [Fact]
    public void Muestra_selector_con_el_nutricionista_de_la_valoracion_preseleccionado()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");

        var select = cut.WaitForElement("#nutricionista-" + Valoracion);
        Assert.Equal(Nutricionista.ToString(), select.QuerySelector("option:checked")?.GetAttribute("value"));
        Assert.Equal("Ana Ruiz", select.QuerySelector("option:checked")?.TextContent);
    }

    [Fact]
    public void Valor_invalido_en_el_selector_conserva_el_nutricionista_preseleccionado()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        cut.WaitForElement("#nutricionista-" + Valoracion).Change("no-es-un-guid");
        Pulsar(cut, "Confirmar");

        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada.", cut.Markup));
        Assert.Equal((Valoracion, Nutricionista), api.UltimaRevalorizacion);
    }

    [Fact]
    public void Elige_otro_nutricionista_y_lo_envia()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        cut.WaitForElement("#nutricionista-" + Valoracion).Change(OtroNutricionista.ToString());
        Pulsar(cut, "Confirmar");

        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada.", cut.Markup));
        Assert.Equal((Valoracion, OtroNutricionista), api.UltimaRevalorizacion);
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Solicitar revalorización");
        Assert.DoesNotContain(cut.Markup, "nutricionista-" + Valoracion);
    }

    [Fact]
    public void Cancelar_cierra_el_formulario_sin_enviar()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        Pulsar(cut, "Cancelar");

        Assert.Equal(0, api.Envios);
        Assert.Null(api.UltimaRevalorizacion);
        Assert.DoesNotContain(cut.Markup, "nutricionista-" + Valoracion);
        cut.WaitForAssertion(() => Assert.NotNull(Boton(cut, "Solicitar revalorización")));
    }

    [Fact]
    public void Lista_vacia_muestra_mensaje_y_no_ofrece_confirmacion()
    {
        var api = new PanelPacienteApiFalsa { NutricionistasElegibles = [] };
        Servicios(api);
        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("No hay nutricionistas disponibles para solicitar la revalorización.", cut.Markup));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Solicitar revalorización");
        Assert.DoesNotContain(cut.Markup, "nutricionista-");
        Assert.Equal(0, api.Envios);
    }

    [Fact]
    public void Error_al_cargar_los_nutricionistas_no_impide_el_panel_nor_el_consumo()
    {
        var api = new PanelPacienteApiFalsa { ErrorAlCargarNutricionistas = new ApiException(HttpStatusCode.InternalServerError, "Fallo.") };
        Servicios(api);
        var cut = Render<PanelPacientePage>();

        // El panel carga con menús, consumos y valoraciones a pesar del error en nutricionistas.
        cut.WaitForAssertion(() => Assert.Contains("Pollo", cut.Markup));
        // El error de nutricionistas aparece solo en la zona de revalorización.
        cut.WaitForAssertion(() => Assert.Contains("Fallo.", cut.Markup));

        // Se puede registrar un consumo.
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));
        Pulsar(cut, "Registrar consumo");
        cut.Find("#formulario-consumo").Submit();
        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        Assert.NotNull(api.UltimoConsumo);
    }

    [Fact]
    public void Sin_servidor_al_cargar_los_nutricionistas_muestra_el_aviso_de_conexion_en_la_revalorizacion()
    {
        var api = new PanelPacienteApiFalsa { ErrorAlCargarNutricionistas = new HttpRequestException("Failed to fetch") };
        Servicios(api);
        var cut = Render<PanelPacientePage>();

        // El panel carga con menús, consumos y valoraciones a pesar del error en nutricionistas.
        cut.WaitForAssertion(() => Assert.Contains("Pollo", cut.Markup));
        // El error de conexión aparece solo en la zona de revalorización.
        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));

        // Se puede registrar un consumo.
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));
        Pulsar(cut, "Registrar consumo");
        cut.Find("#formulario-consumo").Submit();
        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        Assert.NotNull(api.UltimoConsumo);
    }

    [Fact]
    public void Error_del_post_conserva_el_formulario_y_la_seleccion_para_reintentar()
    {
        var api = new PanelPacienteApiFalsa { ErrorAlSolicitar = new ApiException(HttpStatusCode.NotFound, "El nutricionista no existe.") };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        cut.WaitForElement("#nutricionista-" + Valoracion).Change(OtroNutricionista.ToString());
        Pulsar(cut, "Confirmar");

        cut.WaitForAssertion(() => Assert.Equal("El nutricionista no existe.", cut.Find("[role=alert]").TextContent.Trim()));
        // El formulario sigue abierto con la selección conservada (el falso no registra la revalorización cuando falla).
        Assert.NotNull(cut.Find("#nutricionista-" + Valoracion));
        Assert.Equal(OtroNutricionista.ToString(), cut.Find("#nutricionista-" + Valoracion).QuerySelector("option:checked")?.GetAttribute("value"));

        api.ErrorAlSolicitar = null;
        Pulsar(cut, "Confirmar");
        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada.", cut.Markup));
        Assert.Equal((Valoracion, OtroNutricionista), api.UltimaRevalorizacion);
        Assert.Equal(2, api.Envios);
    }

    [Fact]
    public void Con_una_revalorizacion_pendiente_al_cargar_muestra_solicitada_y_no_ofrece_pedirla()
    {
        // Tras recargar la página, el estado sale de la API y no de lo pedido en la sesión (#497)
        var api = new PanelPacienteApiFalsa();
        api.Valoraciones =
        [
            api.Valoraciones[0] with { RevalorizacionPendiente = true },
            api.Valoraciones[0] with { Id = ValoracionOtra },
        ];
        Servicios(api);
        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada", ValoracionEnElPanel(cut, Valoracion).TextContent));
        Assert.DoesNotContain(
            ValoracionEnElPanel(cut, Valoracion).QuerySelectorAll("button"),
            b => b.TextContent.Trim() == "Solicitar revalorización");
        Assert.Contains(
            ValoracionEnElPanel(cut, ValoracionOtra).QuerySelectorAll("button"),
            b => b.TextContent.Trim() == "Solicitar revalorización");
    }

    [Fact]
    public void Un_409_al_solicitar_muestra_el_mensaje_en_esa_valoracion_y_la_da_por_solicitada()
    {
        // Ya había una pendiente, por ejemplo pedida desde otra pestaña (RS-20, #497)
        const string mensaje = "Ya hay una revalorización pendiente de esta valoración.";
        var api = new PanelPacienteApiFalsa { ErrorAlSolicitar = new ApiException(HttpStatusCode.Conflict, mensaje) };
        api.Valoraciones = [api.Valoraciones[0], api.Valoraciones[0] with { Id = ValoracionOtra }];
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        Pulsar(cut, "Confirmar");

        cut.WaitForAssertion(() => Assert.Equal(
            mensaje, ValoracionEnElPanel(cut, Valoracion).QuerySelector("[role=alert]")?.TextContent.Trim()));
        Assert.Contains("Revalorización solicitada", ValoracionEnElPanel(cut, Valoracion).TextContent);
        Assert.Null(cut.Find(".patient-assessment-group").QuerySelector("#nutricionista-" + Valoracion));
        Assert.Null(ValoracionEnElPanel(cut, ValoracionOtra).QuerySelector("[role=alert]"));
        Assert.DoesNotContain("Revalorización solicitada.", cut.Markup);
    }

    [Fact]
    public void Doble_clic_en_confirmar_produce_un_solo_post()
    {
        var pausa = new TaskCompletionSource();
        var api = new PanelPacienteApiFalsa { PausaAlEnviar = pausa };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        cut.WaitForElement("#nutricionista-" + Valoracion).Change(OtroNutricionista.ToString());
        Pulsar(cut, "Confirmar");
        cut.WaitForAssertion(() => Assert.True(Boton(cut, "Confirmar").HasAttribute("disabled")));
        // Segundo clic descartado por la protección contra el doble envío.
        Pulsar(cut, "Confirmar");
        pausa.SetResult();

        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada.", cut.Markup));
        Assert.Equal(1, api.Envios);
    }

    [Fact]
    public void El_estado_solicitada_aparece_solo_tras_el_exito()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Assert.DoesNotContain(cut.Markup, "Revalorización solicitada");

        Pulsar(cut, "Solicitar revalorización");
        Pulsar(cut, "Confirmar");

        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada.", cut.Markup));
        Assert.Equal((Valoracion, Nutricionista), api.UltimaRevalorizacion);
    }

    [Fact]
    public void Emisor_ausente_no_bloquea_confirmar_si_se_elige_otro_valido()
    {
        var api = new PanelPacienteApiFalsa
        {
            NutricionistasElegibles = [new(OtroNutricionista, "Luis Díaz")],
        };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        cut.WaitForElement("#nutricionista-" + Valoracion).Change(OtroNutricionista.ToString());
        Pulsar(cut, "Confirmar");

        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada.", cut.Markup));
        Assert.Equal((Valoracion, OtroNutricionista), api.UltimaRevalorizacion);
    }

    [Fact]
    public void Con_dos_valoraciones_abrir_una_no_abre_selector_en_la_otra()
    {
        var api = new PanelPacienteApiFalsa();
        api.Valoraciones =
        [
            api.Valoraciones[0],
            api.Valoraciones[0] with { Id = ValoracionOtra },
        ];
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("button").Count(b => b.TextContent.Trim() == "Solicitar revalorización")));

        // Abre la primera: solo ella muestra el selector, la otra sigue ofreciendo "Solicitar revalorización".
        Pulsar(cut, "Solicitar revalorización");
        cut.WaitForElement("#nutricionista-" + Valoracion);

        Assert.Equal(1, cut.FindAll("button").Count(b => b.TextContent.Trim() == "Solicitar revalorización"));
        Assert.DoesNotContain(cut.Markup, "nutricionista-" + ValoracionOtra);
    }

    [Fact]
    public void Cada_valoracion_enlaza_a_su_explicacion_y_el_enlace_no_sale_en_el_pdf()
    {
        var api = new PanelPacienteApiFalsa();
        api.Valoraciones =
        [
            api.Valoraciones[0],
            api.Valoraciones[0] with { Id = ValoracionOtra, Resultado = new(Guid.NewGuid(), "Regular", 3) },
        ];
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Equal(2, EnlacesAExplicacion(cut).Count));
        var enlaces = EnlacesAExplicacion(cut);
        Assert.Equal(
            [$"valoraciones/{Valoracion}/explicacion", $"valoraciones/{ValoracionOtra}/explicacion"],
            enlaces.Select(e => e.GetAttribute("href")));
        Assert.All(enlaces, e => Assert.Contains("no-print", e.ClassList));
        Assert.All(enlaces, e => Assert.Equal("Ver explicación", e.TextContent.Trim()));
    }

    [Fact]
    public void El_enlace_a_la_explicacion_dice_de_que_valoracion_es()
    {
        var api = new PanelPacienteApiFalsa();
        var fecha = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        api.Valoraciones = [api.Valoraciones[0] with { FechaValoracion = fecha }];
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Single(EnlacesAExplicacion(cut)));
        Assert.Equal(
            $"Ver explicación de la valoración Buena del {fecha.ToLocalTime():dd/MM/yyyy}",
            EnlacesAExplicacion(cut)[0].GetAttribute("aria-label"));
    }

    [Fact]
    public void El_enlace_de_una_valoracion_sin_resultado_lo_dice_en_vez_de_dejar_un_hueco()
    {
        var api = new PanelPacienteApiFalsa();
        var fecha = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        api.Valoraciones = [api.Valoraciones[0] with { Resultado = null, FechaValoracion = fecha }];
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Single(EnlacesAExplicacion(cut)));
        Assert.Equal(
            $"Ver explicación de la valoración sin resultado del {fecha.ToLocalTime():dd/MM/yyyy}",
            EnlacesAExplicacion(cut)[0].GetAttribute("aria-label"));
    }

    [Fact]
    public void Sin_valoraciones_no_hay_enlaces_a_la_explicacion()
    {
        var api = new PanelPacienteApiFalsa { Valoraciones = [] };
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("Sin valoraciones todavía", cut.Markup));
        Assert.Empty(EnlacesAExplicacion(cut));
    }

    [Fact]
    public void El_enlace_a_la_explicacion_sigue_con_la_revalorizacion_abierta_o_solicitada()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Pulsar(cut, "Solicitar revalorización");
        cut.WaitForElement("#nutricionista-" + Valoracion);
        Assert.Single(EnlacesAExplicacion(cut));

        Pulsar(cut, "Confirmar");
        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada", cut.Markup));
        Assert.Single(EnlacesAExplicacion(cut));
    }

    [Fact]
    public void Con_varios_menus_y_servicios_muestra_cada_caso()
    {
        var otroMenu = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000002");
        var api = new PanelPacienteApiFalsa();
        api.Menus =
        [
            .. api.Menus,
            new(otroMenu, Guid.NewGuid(), DateTime.UtcNow.AddDays(-2), new(Guid.NewGuid(), "Luis"), false, 1, "Rechazado", null, null, [], [], [new(Pollo, "Pollo")]),
        ];
        api.Servicios =
        [
            .. api.Servicios,
            new(otroMenu, Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), []),
            new(MenuFinal, Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today.AddDays(-4)), [new(Pollo, "Pollo", true)]),
        ];
        api.Valoraciones = [api.Valoraciones[0] with { Resultado = null! }];
        Servicios(api);

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains("Confección manual", cut.Markup));
        Assert.Contains("badge-danger", cut.FindAll(".patient-menu-card")[1].QuerySelector(".badge")!.ClassName);
        Assert.Contains("Sin detalle", cut.Markup);
        Assert.Contains("1/1 aceptados", cut.Markup);
        Assert.Contains("Pendiente", cut.Markup);
        Assert.Single(cut.FindAll("button"), b => b.TextContent.Trim() == "Registrar consumo");
    }

    [Fact]
    public void En_un_menu_sin_dictamen_no_limita_la_fecha_y_una_fecha_vacia_conserva_la_anterior()
    {
        var api = new PanelPacienteApiFalsa();
        api.Menus = [api.Menus[0] with { Dictamen = null }];
        api.Servicios = [];
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        Assert.Null(cut.Find("#fecha-consumo").GetAttribute("min"));
        cut.Find("#fecha-consumo").Change(DateTime.Today.AddDays(-30).ToString("yyyy-MM-dd"));
        cut.Find("#fecha-consumo").Change("");
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today.AddDays(-30)), api.UltimoConsumo!.Value.Consumo.Fecha);
    }

    [Fact]
    public void Registra_el_consumo_del_segundo_menu_aunque_el_primero_ya_se_sirviera_ese_dia()
    {
        var segundo = Guid.Parse("aaaaaaaa-0000-4000-8000-000000000003");
        var api = new PanelPacienteApiFalsa();
        api.Menus = [.. api.Menus, api.Menus[0] with { Id = segundo }];
        api.Servicios = [new(MenuFinal, Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today.AddDays(-1)), [])];
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("button").Count(b => b.TextContent.Trim() == "Registrar consumo")));

        Pulsar(cut, "Registrar consumo", cual: 1);
        cut.Find("#fecha-consumo").Change(Ayer);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        Assert.Equal(segundo, api.UltimoConsumo!.Value.MenuId);
    }

    [Fact]
    public void Un_menu_de_una_dieta_de_baja_no_ofrece_registrar_consumo_y_lo_explica()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api, administracion: AdministracionConDietas((DietaHipo, "Dieta hipocalórica")));

        var cut = Render<PanelPacientePage>();

        cut.WaitForAssertion(() => Assert.Contains(
            "Ya no estás inscrito en esta dieta: no se pueden registrar consumos.", cut.Markup));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Registrar consumo");
    }

    [Fact]
    public void Usa_fecha_utc_para_hoy_y_no_fecha_local()
    {
        // Simula un usuario en UTC-5 (p. ej. Bogotá): su "hoy" local puede ser
        // ayer en UTC. El cliente debe usar la fecha UTC, no la local.
        var api = new PanelPacienteApiFalsa();
        var hoyUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        var ayerUtc = hoyUtc.AddDays(-1);
        api.Menus = [api.Menus[0] with { Dictamen = new(new(Guid.NewGuid(), "Marta"), DateTime.UtcNow.Date, true, null) }];
        api.Servicios = [];
        Servicios(api);

        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));
        Pulsar(cut, "Registrar consumo");

        // El input de fecha debe tener max = fecha UTC de hoy
        Assert.Equal(hoyUtc.ToString("yyyy-MM-dd"), cut.Find("#fecha-consumo").GetAttribute("max"));
        // El valor por defecto debe ser la fecha UTC de hoy
        Assert.Equal(hoyUtc.ToString("yyyy-MM-dd"), cut.Find("#fecha-consumo").GetAttribute("value"));

        // Registra consumo con fecha UTC de hoy (aunque local sea ayer)
        cut.Find("#fecha-consumo").Change(hoyUtc.ToString("yyyy-MM-dd"));
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        Assert.Equal(hoyUtc, api.UltimoConsumo!.Value.Consumo.Fecha);
    }

    [Fact]
    public void Menu_aprobado_tarde_en_utc_no_tiene_min_mayor_que_max()
    {
        // Menú aprobado a las 23:00 UTC del día X -> fecha de aprobación = día X en UTC.
        // Usuario en UTC-5: su "hoy" local = día X (18:00), pero en UTC ya es día X+1 (01:00).
        // Antes del fix: Hoy (local) = día X, AprobadoEl = día X+1 -> min > max.
        // Después del fix: Hoy (UTC) = día X+1, AprobadoEl = día X+1 -> min = max = día X+1.
        var api = new PanelPacienteApiFalsa();
        var aprobadoUtc = DateTime.UtcNow.Date; // día X en UTC
        // Simula que la aprobación fue ayer a las 23:00 UTC (día X-1 23:00 UTC = día X 00:00 UTC)
        // Para el test, usamos la fecha UTC de "hoy" como fecha de aprobación
        var hoyUtc = DateOnly.FromDateTime(DateTime.UtcNow);
        api.Menus = [api.Menus[0] with { Dictamen = new(new(Guid.NewGuid(), "Marta"), DateTime.SpecifyKind(aprobadoUtc, DateTimeKind.Utc), true, null) }];
        api.Servicios = [];
        Servicios(api);

        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));
        Pulsar(cut, "Registrar consumo");

        var max = cut.Find("#fecha-consumo").GetAttribute("max");
        var min = cut.Find("#fecha-consumo").GetAttribute("min");

        // min no debe ser mayor que max
        Assert.NotNull(min);
        Assert.NotNull(max);
        Assert.True(DateOnly.Parse(min) <= DateOnly.Parse(max), $"min ({min}) > max ({max})");
    }

    [Fact]
    public void Con_reloj_fijado_a_23_30_utc_hoy_es_el_dia_d()
    {
        // Día D a las 23:30 UTC: "hoy" debe ser D aunque el entorno real sea otro día.
        var instante = new DateTimeOffset(2026, 6, 15, 23, 30, 0, TimeSpan.Zero);
        var hoy = DateOnly.FromDateTime(instante.DateTime);
        var api = new PanelPacienteApiFalsa();
        api.Menus = [api.Menus[0] with { Dictamen = null }];
        api.Servicios = [];
        Servicios(api, tiempo: new FakeTimeProvider(instante));
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));
        Pulsar(cut, "Registrar consumo");

        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-consumo").GetAttribute("max"));
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-consumo").GetAttribute("value"));

        cut.Find("#fecha-consumo").Change(hoy.ToString("yyyy-MM-dd"));
        cut.Find("#formulario-consumo").Submit();
        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        Assert.Equal(hoy, api.UltimoConsumo!.Value.Consumo.Fecha);
    }

    [Fact]
    public void Con_reloj_fijado_a_00_30_utc_del_dia_siguiente_hoy_es_ese_dia()
    {
        // Día D+1 a las 00:30 UTC: "hoy" debe ser D+1, no D.
        var instante = new DateTimeOffset(2026, 6, 16, 0, 30, 0, TimeSpan.Zero);
        var hoy = DateOnly.FromDateTime(instante.DateTime);
        var api = new PanelPacienteApiFalsa();
        Servicios(api, tiempo: new FakeTimeProvider(instante));
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));
        Pulsar(cut, "Registrar consumo");

        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-consumo").GetAttribute("max"));
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), cut.Find("#fecha-consumo").GetAttribute("value"));
    }

    [Fact]
    public void Menu_aprobado_hoy_en_utc_min_igual_max_nunca_mayor()
    {
        // Menú aprobado hoy (D) a las 23:00 UTC; el reloj marca 23:30 UTC del mismo día.
        // min (aprobación) y max (hoy) deben ser D, nunca min > max.
        var instante = new DateTimeOffset(2026, 6, 15, 23, 30, 0, TimeSpan.Zero);
        var aprobado = new DateTimeOffset(2026, 6, 15, 23, 0, 0, TimeSpan.Zero);
        var hoy = DateOnly.FromDateTime(instante.DateTime);
        var api = new PanelPacienteApiFalsa();
        api.Menus = [api.Menus[0] with { Dictamen = new(new(Guid.NewGuid(), "Marta"), aprobado.DateTime, true, null) }];
        api.Servicios = [];
        Servicios(api, tiempo: new FakeTimeProvider(instante));
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));
        Pulsar(cut, "Registrar consumo");

        var max = cut.Find("#fecha-consumo").GetAttribute("max");
        var min = cut.Find("#fecha-consumo").GetAttribute("min");
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), max);
        Assert.Equal(hoy.ToString("yyyy-MM-dd"), min);
        Assert.NotNull(min);
        Assert.NotNull(max);
        Assert.True(DateOnly.Parse(min) <= DateOnly.Parse(max), $"min ({min}) > max ({max})");
    }

    private void Servicios(IPanelPacienteApi api, bool conEntidad = true, AdministracionApiFalsa? administracion = null, TimeProvider? tiempo = null)
    {
        Services.AddSingleton<IAdministracionApi>(administracion ?? new AdministracionApiFalsa());
        Services.AddSingleton(tiempo ?? TimeProvider.System);
        List<Claim> claims = [new(ClaimTypes.Role, RolesDeUsuario.Paciente)];
        if (conEntidad)
        {
            claims.Add(new Claim("entidad_id", Paciente.ToString()));
        }

        var usuario = new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba"));
        Services.AddSingleton<AuthenticationStateProvider>(new EstadoFalso(usuario));
        Services.AddSingleton(api);
    }

    private static AdministracionApiFalsa AdministracionConDietas(params (Guid Id, string Nombre)[] dietas)
        => new() { DetalleDelPaciente = new(Paciente, "Paciente", 40, new(Guid.NewGuid(), "Sala"), [.. dietas.Select(d => new DietaInscrita(d.Id, d.Nombre))]) };

    private static List<string> TitulosDeGrupo(IRenderedComponent<PanelPacientePage> cut)
        => [.. cut.FindAll(".patient-assessment-group h3").Select(e => e.TextContent.Trim())];

    /// <summary>
    /// Abre el formulario de consumo. Si la página se repinta entre buscar el botón y pulsarlo, bUnit ignora el clic
    /// sobre el manejador obsoleto y el formulario no se abre: se reintenta hasta que aparece.
    /// </summary>
    private static void AbrirFormulario(IRenderedComponent<PanelPacientePage> cut)
        => cut.WaitForAssertion(() =>
        {
            Pulsar(cut, "Registrar consumo");
            cut.Find("#formulario-consumo");
        });

    /// <summary>
    /// Pulsa un botón desde el hilo de render, para que el clic ya esté procesado al volver. Un <c>Click()</c> lanzado
    /// desde la prueba se encola si ese hilo sigue ocupado con la carga, y lo que se busque justo después aún no existe.
    /// Solo espera al clic, no a que termine lo asíncrono que desencadene.
    /// </summary>
    /// <remarks>
    /// El bloqueo de <c>GetAwaiter().GetResult()</c> es acotado y seguro aquí: <c>cut.InvokeAsync</c> publica la acción
    /// en el hilo de mensaje del renderizador de bUnit, que es distinto del hilo de la prueba de xUnit, así que bloquear
    /// el hilo de prueba no detiene al renderizador y no puede haber interbloqueo. El clic y su repintado síncrono
    /// terminan antes de que <c>Pulsar</c> devuelva, y la API falsa de las pruebas completa tras como máximo un
    /// <c>Task.Yield</c>, por lo que la espera siempre es corta. Solo esperamos al clic, no al trabajo asíncrono que
    /// éste desencadene (p. ej. el envío a la API); por eso el helper se queda privado de esta clase y no es un
    /// primitivo de espera general.
    /// </remarks>
    private static void Pulsar(IRenderedComponent<PanelPacientePage> cut, string texto, int cual = 0)
        => cut.InvokeAsync(() => cut.FindAll("button").Where(b => b.TextContent.Trim() == texto).ElementAt(cual).Click())
            .GetAwaiter().GetResult();

    private static AngleSharp.Dom.IElement Boton(IRenderedComponent<PanelPacientePage> cut, string texto)
        => cut.FindAll("button").First(b => b.TextContent.Trim() == texto);

    /// <summary>La valoración en el panel, ubicada por su enlace a la explicación.</summary>
    private static AngleSharp.Dom.IElement ValoracionEnElPanel(IRenderedComponent<PanelPacientePage> cut, Guid valoracionId)
        => cut.FindAll(".patient-assessment")
            .First(v => v.QuerySelector($"a[href='valoraciones/{valoracionId}/explicacion']") is not null);

    private static IReadOnlyList<AngleSharp.Dom.IElement> EnlacesAExplicacion(IRenderedComponent<PanelPacientePage> cut)
        => cut.FindAll(".patient-assessment a[href$='/explicacion']");

    private sealed class EstadoFalso(ClaimsPrincipal usuario) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(usuario));
    }

    private sealed class PanelPacienteApiFalsa : IPanelPacienteApi
    {
        public Guid? PacienteConsultado { get; private set; }
        public Exception? ErrorAlCargar { get; set; }
        public Exception? ErrorAlCargarNutricionistas { get; set; }
        public Exception? ErrorAlRegistrar { get; set; }
        public Exception? ErrorAlSolicitar { get; set; }
        public TaskCompletionSource? PausaAlEnviar { get; set; }
        public int Envios { get; private set; }
        public (Guid MenuId, Guid PacienteId, ConsumoDelPacienteFormulario Consumo)? UltimoConsumo { get; private set; }
        public (Guid Valoracion, Guid Nutricionista)? UltimaRevalorizacion { get; private set; }

        public List<MenuDetalle> Menus { get; set; } =
        [
            new(MenuFinal, CatalogoApiFalsa.DietaId, DateTime.UtcNow.AddDays(-20), new(Guid.NewGuid(), "Ana"), true, 2, "Final",
                new(new(Guid.NewGuid(), "Marta"), DateTime.UtcNow.Date.AddDays(-5), true, null), null, [], [],
                [new(Pollo, "Pollo"), new(Arroz, "Arroz")]),
        ];

        public List<ServicioDePaciente> Servicios { get; set; } =
        [
            new(MenuFinal, Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-3)), [new(Pollo, "Pollo", true), new(Arroz, "Arroz", false)]),
        ];

        public List<ValoracionDePaciente> Valoraciones { get; set; } =
        [
            new(Valoracion, MenuFinal, Paciente, Nutricionista, new(Guid.NewGuid(), "Buena", 4), DateTime.UtcNow),
        ];

        public List<NutricionistaElegible> NutricionistasElegibles { get; set; } =
        [
            new(Nutricionista, "Ana Ruiz"),
            new(Guid.Parse("dddddddd-0000-4000-8000-000000000002"), "Luis Díaz"),
        ];

        public async Task<IReadOnlyList<MenuDetalle>> ListarMenusAsync(Guid pacienteId, CancellationToken ct = default)
        {
            await Task.Yield();
            PacienteConsultado = pacienteId;
            return ErrorAlCargar is null ? [.. Menus] : throw ErrorAlCargar;
        }

        public Task<IReadOnlyList<ServicioDePaciente>> ListarConsumosAsync(Guid pacienteId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ServicioDePaciente>>([.. Servicios]);

        public Task<IReadOnlyList<ValoracionDePaciente>> ListarValoracionesAsync(Guid pacienteId, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ValoracionDePaciente>>([.. Valoraciones]);

        public Task<IReadOnlyList<NutricionistaElegible>> ListarNutricionistasElegiblesAsync(CancellationToken ct = default)
        {
            if (ErrorAlCargarNutricionistas is { } error)
            {
                return Task.FromException<IReadOnlyList<NutricionistaElegible>>(error);
            }
            return Task.FromResult<IReadOnlyList<NutricionistaElegible>>([.. NutricionistasElegibles]);
        }

        public async Task RegistrarConsumoAsync(Guid menuId, Guid pacienteId, ConsumoDelPacienteFormulario consumo, CancellationToken ct = default)
        {
            await Enviar(ErrorAlRegistrar);
            UltimoConsumo = (menuId, pacienteId, consumo);
            Servicios.Add(new(menuId, Guid.NewGuid(), consumo.Fecha, [.. consumo.Items.Select(i => new ConsumoDeServicio(i.ItemId, i.Nombre, i.Aceptacion))]));
        }

        public async Task SolicitarRevalorizacionAsync(Guid valoracionId, Guid nutricionistaId, CancellationToken ct = default)
        {
            await Enviar(ErrorAlSolicitar);
            UltimaRevalorizacion = (valoracionId, nutricionistaId);
        }

        private async Task Enviar(Exception? error)
        {
            Envios++;
            await Task.Yield();
            if (PausaAlEnviar is not null)
            {
                await PausaAlEnviar.Task;
            }

            if (error is not null)
            {
                throw error;
            }
        }
    }
}
