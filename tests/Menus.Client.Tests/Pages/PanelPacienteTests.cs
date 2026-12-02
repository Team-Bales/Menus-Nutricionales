using System.Net;
using System.Security.Claims;
using Bunit;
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
            Assert.Equal(Paciente, api.PacienteConsultado);
        });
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
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        Assert.Equal(DateTime.Today.ToString("yyyy-MM-dd"), cut.Find("#fecha-consumo").GetAttribute("value"));
        cut.Find("#fecha-consumo").Change(Ayer);
        cut.Find($"#acepto-{Arroz}").Change(false);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        var (menu, paciente, consumo) = api.UltimoConsumo!.Value;
        Assert.Equal((MenuFinal, Paciente), (menu, paciente));
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today.AddDays(-1)), consumo.Fecha);
        Assert.Equal([(Pollo, true), (Arroz, false)], consumo.Items.Select(i => (i.ItemId, i.Aceptacion)).ToList());
        Assert.Empty(cut.FindAll("#formulario-consumo"));
        Assert.Contains(DateTime.Today.AddDays(-1).ToString("dd/MM/yyyy"), cut.Markup);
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

    [Theory]
    [InlineData(1, "La fecha del consumo no puede ser futura.")]
    [InlineData(-10, "El menú se aprobó el")]
    [InlineData(-3, "Ya registraste el consumo del")]
    public void Avisa_antes_de_enviar_una_fecha_no_valida(int dias, string aviso)
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        cut.Find("#fecha-consumo").Change(DateTime.Today.AddDays(dias).ToString("yyyy-MM-dd"));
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
    public void Cancelar_cierra_el_formulario_sin_registrar()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Registrar consumo"));

        AbrirFormulario(cut);
        Boton(cut, "Cancelar").Click();

        Assert.Empty(cut.FindAll("#formulario-consumo"));
        Assert.Null(api.UltimoConsumo);
    }

    [Fact]
    public void Solicita_la_revalorizacion_al_nutricionista_que_hizo_la_valoracion()
    {
        var api = new PanelPacienteApiFalsa();
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Boton(cut, "Solicitar revalorización").Click();

        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada.", cut.Markup));
        Assert.Equal((Valoracion, Nutricionista), api.UltimaRevalorizacion);
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Solicitar revalorización");
    }

    [Fact]
    public void Un_error_al_solicitar_la_revalorizacion_se_muestra_y_permite_reintentar()
    {
        var api = new PanelPacienteApiFalsa { ErrorAlSolicitar = new ApiException(HttpStatusCode.NotFound, "El nutricionista no existe.") };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Boton(cut, "Solicitar revalorización").Click();

        cut.WaitForAssertion(() => Assert.Equal("El nutricionista no existe.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.NotNull(Boton(cut, "Solicitar revalorización"));
    }

    [Fact]
    public void Un_segundo_clic_mientras_registra_no_lo_repite()
    {
        var pausa = new TaskCompletionSource();
        var api = new PanelPacienteApiFalsa { PausaAlEnviar = pausa };
        Servicios(api);
        var cut = Render<PanelPacientePage>();
        cut.WaitForAssertion(() => Boton(cut, "Solicitar revalorización"));

        Boton(cut, "Solicitar revalorización").Click();
        // El primer clic deshabilita el botón y repinta la página: el segundo se hace sobre el botón ya repintado, para
        // que llegue al manejador vigente y sea la protección contra el doble envío la que lo descarte.
        cut.WaitForAssertion(() => Assert.True(Boton(cut, "Solicitar revalorización").HasAttribute("disabled")));
        Boton(cut, "Solicitar revalorización").Click();
        pausa.SetResult();

        cut.WaitForAssertion(() => Assert.Contains("Revalorización solicitada.", cut.Markup));
        Assert.Equal(1, api.Envios);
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

        cut.FindAll("button").Where(b => b.TextContent.Trim() == "Registrar consumo").ElementAt(1).Click();
        cut.Find("#fecha-consumo").Change(Ayer);
        cut.Find("#formulario-consumo").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Consumo registrado.", cut.Markup));
        Assert.Equal(segundo, api.UltimoConsumo!.Value.MenuId);
    }

    private void Servicios(IPanelPacienteApi api, bool conEntidad = true)
    {
        List<Claim> claims = [new(ClaimTypes.Role, RolesDeUsuario.Paciente)];
        if (conEntidad)
        {
            claims.Add(new Claim("entidad_id", Paciente.ToString()));
        }

        var usuario = new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba"));
        Services.AddSingleton<AuthenticationStateProvider>(new EstadoFalso(usuario));
        Services.AddSingleton(api);
    }

    /// <summary>
    /// Abre el formulario de consumo. Si la página se repinta entre buscar el botón y pulsarlo, bUnit ignora el clic
    /// sobre el manejador obsoleto y el formulario no se abre: se reintenta hasta que aparece.
    /// </summary>
    private static void AbrirFormulario(IRenderedComponent<PanelPacientePage> cut)
        => cut.WaitForAssertion(() =>
        {
            Boton(cut, "Registrar consumo").Click();
            cut.Find("#formulario-consumo");
        });

    private static AngleSharp.Dom.IElement Boton(IRenderedComponent<PanelPacientePage> cut, string texto)
        => cut.FindAll("button").First(b => b.TextContent.Trim() == texto);

    private sealed class EstadoFalso(ClaimsPrincipal usuario) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(usuario));
    }

    private sealed class PanelPacienteApiFalsa : IPanelPacienteApi
    {
        public Guid? PacienteConsultado { get; private set; }
        public Exception? ErrorAlCargar { get; set; }
        public Exception? ErrorAlRegistrar { get; set; }
        public Exception? ErrorAlSolicitar { get; set; }
        public TaskCompletionSource? PausaAlEnviar { get; set; }
        public int Envios { get; private set; }
        public (Guid MenuId, Guid PacienteId, ConsumoDelPacienteFormulario Consumo)? UltimoConsumo { get; private set; }
        public (Guid Valoracion, Guid Nutricionista)? UltimaRevalorizacion { get; private set; }

        public List<MenuDetalle> Menus { get; set; } =
        [
            new(MenuFinal, Guid.NewGuid(), DateTime.UtcNow.AddDays(-20), new(Guid.NewGuid(), "Ana"), true, 2, "Final",
                new(new(Guid.NewGuid(), "Marta"), DateTime.UtcNow.Date.AddDays(-5), true, null), null, [], [],
                [new(Pollo, "Pollo"), new(Arroz, "Arroz")]),
        ];

        public List<ServicioDePaciente> Servicios { get; set; } =
        [
            new(MenuFinal, Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today.AddDays(-3)), [new(Pollo, "Pollo", true), new(Arroz, "Arroz", false)]),
        ];

        public List<ValoracionDePaciente> Valoraciones { get; set; } =
        [
            new(Valoracion, MenuFinal, Paciente, Nutricionista, new(Guid.NewGuid(), "Buena", 4), DateTime.UtcNow),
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
