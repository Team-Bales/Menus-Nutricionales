using System.Net;
using Bunit;
using Menus.Client.Administracion;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Pruebas de las valoraciones en el detalle del paciente (#391): el historial, de la más reciente a la más antigua, y
/// el registro de una valoración sobre un menú asignado con el nomenclador de resultados (RF-15).
/// </summary>
public sealed class ValoracionesDelPacienteTests : BunitContext
{
    private static readonly Guid PacienteId = AdministracionApiFalsa.PacienteId;
    private static readonly Guid MenuAsignado = MenusApiFalsa.OtroMenuId;
    private static readonly IReadOnlyList<DietaInscrita> DietaBasal = [new(CatalogoApiFalsa.DietaId, "Dieta basal")];

    [Fact]
    public void Lista_las_valoraciones_de_la_mas_reciente_a_la_mas_antigua_con_menu_resultado_y_nutricionista()
    {
        var (valoraciones, _) = Servicios();
        valoraciones.DelPaciente =
        [
            ValoracionesApiFalsa.Nueva(MenuAsignado, new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc), ValoracionesApiFalsa.Mala, "Marta Ruiz"),
            ValoracionesApiFalsa.Nueva(MenuAsignado, new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc)),
        ];

        var cut = Render(puedeRegistrar: false);

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("#valoraciones-del-paciente .list-row").Count));
        var filas = cut.FindAll("#valoraciones-del-paciente .list-row");
        Assert.Contains("Buena (4)", filas[0].TextContent);
        Assert.Contains("20/11/2026", filas[0].TextContent);
        Assert.Contains("Lucía Pérez", filas[0].TextContent);
        Assert.Contains("Dieta basal · 10/01/2026", filas[0].TextContent);
        Assert.Contains("Mala (2)", filas[1].TextContent);
        Assert.Contains("Marta Ruiz", filas[1].TextContent);
    }

    [Fact]
    public void Sin_valoraciones_muestra_el_estado_vacio()
    {
        Servicios();

        var cut = Render(puedeRegistrar: false);

        cut.WaitForAssertion(() => Assert.Contains("Sin valoraciones registradas.", cut.Find("#valoraciones-del-paciente").TextContent));
    }

    [Fact]
    public void Una_valoracion_de_un_menu_que_ya_no_tiene_asignado_lo_dice()
    {
        var (valoraciones, _) = Servicios();
        valoraciones.DelPaciente = [ValoracionesApiFalsa.Nueva(Guid.NewGuid(), DateTime.UtcNow)];

        var cut = Render(puedeRegistrar: false);

        cut.WaitForAssertion(() => Assert.Contains("Menú que ya no tiene asignado", cut.Find("#valoraciones-del-paciente").TextContent));
    }

    [Fact]
    public void Un_menu_de_una_dieta_en_la_que_ya_no_esta_inscrito_lo_dice()
    {
        var (valoraciones, menus) = Servicios();
        menus.MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuAsignado, dieta: Guid.NewGuid())];
        valoraciones.DelPaciente = [ValoracionesApiFalsa.Nueva(MenuAsignado, DateTime.UtcNow)];

        var cut = Render(puedeRegistrar: false);

        cut.WaitForAssertion(() => Assert.Contains(
            "Dieta en la que ya no está inscrito", cut.Find("#valoraciones-del-paciente").TextContent));
    }

    [Fact]
    public void Sin_permiso_no_muestra_el_formulario_ni_pide_los_resultados()
    {
        var (valoraciones, _) = Servicios();

        var cut = Render(puedeRegistrar: false);

        cut.WaitForAssertion(() => Assert.Contains("Sin valoraciones registradas.", cut.Markup));
        Assert.Empty(cut.FindAll("#formulario-valoracion"));
        Assert.Equal(0, valoraciones.ResultadosPedidos);
    }

    [Fact]
    public void Sin_menus_asignados_no_ofrece_el_formulario()
    {
        var (_, menus) = Servicios();
        menus.MenusDelPaciente = [];

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Contains("No tiene menús asignados para valorar.", cut.Markup));
        Assert.Empty(cut.FindAll("#formulario-valoracion"));
    }

    [Fact]
    public void El_formulario_ofrece_los_menus_asignados_y_los_resultados_del_nomenclador()
    {
        Servicios();

        var cut = Render();

        cut.WaitForElement("#formulario-valoracion");
        var menus = cut.FindAll("#menu-a-valorar option").Select(o => o.TextContent.Trim()).ToList();
        Assert.Equal(["Elige un menú", "Dieta basal · 10/01/2026"], menus);
        var resultados = cut.FindAll("#resultado-valoracion option").Select(o => o.TextContent.Trim()).ToList();
        Assert.Equal(["Elige un resultado", "Mala (2)", "Buena (4)"], resultados);
    }

    [Fact]
    public void Registrar_envia_menu_paciente_y_resultado_y_recarga_la_lista()
    {
        var (valoraciones, _) = Servicios();
        var cut = Render();
        Elegir(cut, MenuAsignado, ValoracionesApiFalsa.Buena.Id);

        cut.Find("#formulario-valoracion").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((MenuAsignado, PacienteId, ValoracionesApiFalsa.Buena.Id), valoraciones.UltimoRegistro);
            Assert.Contains("Valoración registrada.", cut.Markup);
            Assert.Contains("Nutricionista actual", cut.Find("#valoraciones-del-paciente").TextContent);
        });
        Assert.Equal(Guid.Empty.ToString(), cut.Find("#resultado-valoracion").GetAttribute("value"));
    }

    [Fact]
    public void Registrar_sin_elegir_menu_avisa_y_no_llama_a_la_api()
    {
        var (valoraciones, _) = Servicios();
        var cut = Render();
        Elegir(cut, Guid.Empty, ValoracionesApiFalsa.Buena.Id);

        cut.Find("#formulario-valoracion").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Elige el menú que se valora.", cut.Markup));
        Assert.Equal(0, valoraciones.Registros);
    }

    [Fact]
    public void Registrar_sin_elegir_resultado_avisa_y_no_llama_a_la_api()
    {
        var (valoraciones, _) = Servicios();
        var cut = Render();
        Elegir(cut, MenuAsignado, Guid.Empty);

        cut.Find("#formulario-valoracion").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Elige el resultado nutricional.", cut.Markup));
        Assert.Equal(0, valoraciones.Registros);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "Ya hay una valoración de ese menú para el paciente.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "El resultado nutricional no es válido.")]
    public void Un_error_al_registrar_se_muestra_y_conserva_lo_elegido(HttpStatusCode estado, string mensaje)
    {
        var (valoraciones, _) = Servicios();
        valoraciones.ErrorAlRegistrar = new ApiException(estado, mensaje);
        var cut = Render();
        Elegir(cut, MenuAsignado, ValoracionesApiFalsa.Buena.Id);

        cut.Find("#formulario-valoracion").Submit();

        cut.WaitForAssertion(() => Assert.Equal(mensaje, cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Equal(MenuAsignado.ToString(), cut.Find("#menu-a-valorar").GetAttribute("value"));
        Assert.Equal(ValoracionesApiFalsa.Buena.Id.ToString(), cut.Find("#resultado-valoracion").GetAttribute("value"));
    }

    [Fact]
    public void Sin_servidor_muestra_el_mensaje_de_conexion()
    {
        var (valoraciones, _) = Servicios();
        valoraciones.ErrorAlListar = new HttpRequestException("sin red");

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Un_doble_envio_registra_una_sola_vez()
    {
        var (valoraciones, _) = Servicios();
        valoraciones.PausaAlRegistrar = new TaskCompletionSource();
        var cut = Render();
        Elegir(cut, MenuAsignado, ValoracionesApiFalsa.Buena.Id);

        cut.Find("#formulario-valoracion").Submit();
        cut.Find("#formulario-valoracion").Submit();
        valoraciones.PausaAlRegistrar.SetResult();

        cut.WaitForAssertion(() => Assert.Contains("Valoración registrada.", cut.Markup));
        Assert.Equal(1, valoraciones.Registros);
    }

    [Fact]
    public void Un_cambio_de_version_vuelve_a_cargar_los_menus_asignados()
    {
        var (_, menus) = Servicios();
        var cut = Render();
        cut.WaitForElement("#formulario-valoracion");
        var nuevo = Guid.NewGuid();
        menus.MenusDelPaciente.Add(MenusApiFalsa.MenuAsignado(nuevo));

        cut.Render(ps => ps.Add(p => p.Version, 1));

        cut.WaitForAssertion(() => Assert.Contains(
            cut.FindAll("#menu-a-valorar option"), o => o.GetAttribute("value") == nuevo.ToString()));
    }

    private (ValoracionesApiFalsa Valoraciones, MenusApiFalsa Menus) Servicios()
    {
        var valoraciones = new ValoracionesApiFalsa();
        var menus = new MenusApiFalsa { MenusDelPaciente = [MenusApiFalsa.MenuAsignado(MenuAsignado)] };
        Services.AddSingleton<IValoracionesApi>(valoraciones);
        Services.AddSingleton<IMenusApi>(menus);
        return (valoraciones, menus);
    }

    private IRenderedComponent<ValoracionesDelPaciente> Render(bool puedeRegistrar = true)
        => Render<ValoracionesDelPaciente>(ps => ps
            .Add(p => p.PacienteId, PacienteId)
            .Add(p => p.Dietas, DietaBasal)
            .Add(p => p.PuedeRegistrar, puedeRegistrar));

    /// <summary>Espera al formulario ya cargado y elige el menú y el resultado.</summary>
    private static void Elegir(IRenderedComponent<ValoracionesDelPaciente> cut, Guid menuId, Guid resultadoId)
    {
        cut.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("loading-state", cut.Markup);
            cut.Find("#formulario-valoracion");
        });
        // Si un repintado tardío deja obsoleto el manejador entre buscar el selector y cambiarlo, el cambio lanza
        // UnknownEventHandlerId: se repite hasta que surte efecto.
        cut.WaitForAssertion(() => cut.Find("#menu-a-valorar").Change(menuId.ToString()));
        cut.WaitForAssertion(() => cut.Find("#resultado-valoracion").Change(resultadoId.ToString()));
    }
}
