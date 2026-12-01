using System.Net;
using System.Security.Claims;
using Bunit;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>
/// Pruebas de la página de revalorizaciones pendientes del nutricionista (#392, RF-16): las que le pidieron los
/// pacientes, con la valoración revisada, y el registro de su resultado.
/// </summary>
public sealed class RevalorizacionesPendientesTests : BunitContext
{
    private static readonly Guid Revisada = Guid.NewGuid();

    private readonly RevalorizacionesApiFalsa _revalorizaciones = new();
    private readonly ValoracionesApiFalsa _valoraciones = new();

    public RevalorizacionesPendientesTests()
    {
        Services.AddSingleton<IRevalorizacionesApi>(_revalorizaciones);
        Services.AddSingleton<IValoracionesApi>(_valoraciones);
        _valoraciones.PorId[Revisada] = ValoracionesApiFalsa.Nueva(
            MenusApiFalsa.OtroMenuId, new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc), ValoracionesApiFalsa.Mala);
    }

    private void ComoNutricionista(Guid? entidadId = null)
    {
        var autorizacion = AddAuthorization().SetAuthorized("nutri@centro.test").SetRoles(RolesDeUsuario.Nutricionista);
        if (entidadId is { } id)
        {
            autorizacion.SetClaims(new Claim("entidad_id", id.ToString()));
        }
    }

    private IRenderedComponent<RevalorizacionesPendientes> Render(bool conPendiente = true)
    {
        if (conPendiente)
        {
            _revalorizaciones.Pendientes = [RevalorizacionesApiFalsa.Nueva(Revisada, new DateTime(2026, 11, 28, 14, 0, 0, DateTimeKind.Utc))];
        }

        ComoNutricionista(AdministracionApiFalsa.NutricionistaId);
        return Render<RevalorizacionesPendientes>();
    }

    [Fact]
    public void Lista_las_pendientes_del_nutricionista_de_la_sesion_con_la_valoracion_revisada()
    {
        var cut = Render();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("#revalorizaciones-pendientes .list-row")));
        var fila = cut.Find("#revalorizaciones-pendientes .list-row").TextContent;
        Assert.Contains("Yudivián Almeida", fila);
        Assert.Contains("Solicitada el 28/11/2026", fila);
        Assert.Contains("Mala (2)", fila);
        Assert.Contains("20/11/2026", fila);
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, _revalorizaciones.NutricionistaConsultado);
    }

    [Fact]
    public void Sin_pendientes_muestra_el_estado_vacio()
    {
        var cut = Render(conPendiente: false);

        cut.WaitForAssertion(() => Assert.Contains("No tienes revalorizaciones pendientes.", cut.Markup));
        Assert.Empty(cut.FindAll("#revalorizaciones-pendientes .list-row"));
    }

    [Fact]
    public void Sin_ficha_en_la_sesion_lo_dice_y_no_consulta()
    {
        ComoNutricionista();

        var cut = Render<RevalorizacionesPendientes>();

        cut.WaitForAssertion(() => Assert.Equal(
            "La sesión no identifica al nutricionista.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Null(_revalorizaciones.NutricionistaConsultado);
    }

    [Fact]
    public void Registrar_el_resultado_lo_envia_y_quita_la_solicitud_de_la_lista()
    {
        var cut = Render();
        var pendiente = _revalorizaciones.Pendientes[0].Id;
        Abrir(cut);

        cut.Find("#resultado-revalorizacion").Change(ValoracionesApiFalsa.Buena.Id.ToString());
        cut.Find("#formulario-resultado").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((pendiente, ValoracionesApiFalsa.Buena.Id), _revalorizaciones.UltimoRegistro);
            Assert.Contains("Resultado registrado: se creó la nueva valoración.", cut.Markup);
            Assert.Contains("No tienes revalorizaciones pendientes.", cut.Markup);
        });
    }

    [Fact]
    public void El_selector_ofrece_los_resultados_del_nomenclador()
    {
        var cut = Render();
        Abrir(cut);

        var opciones = cut.FindAll("#resultado-revalorizacion option").Select(o => o.TextContent.Trim()).ToList();

        Assert.Equal(["Elige un resultado", "Mala (2)", "Buena (4)"], opciones);
    }

    [Fact]
    public void Sin_elegir_resultado_avisa_y_no_llama_a_la_api()
    {
        var cut = Render();
        Abrir(cut);

        cut.Find("#formulario-resultado").Submit();

        // Junto al selector, donde lo ve quien está en el formulario, y no en el aviso de arriba de la página.
        cut.WaitForAssertion(() => Assert.Equal(
            "Elige el resultado nutricional.", cut.Find("#formulario-resultado .invalid-feedback").TextContent.Trim()));
        Assert.Contains("is-invalid", cut.Find("#resultado-revalorizacion").ClassName);
        Assert.Empty(cut.FindAll("[role=alert]"));
        Assert.Equal(0, _revalorizaciones.Registros);
    }

    [Fact]
    public void Cancelar_cierra_el_formulario_sin_registrar()
    {
        var cut = Render();
        Abrir(cut);

        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Cancelar").Click();
            Assert.Empty(cut.FindAll("#formulario-resultado"));
        });
        Assert.Equal(0, _revalorizaciones.Registros);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, "La revalorización ya tiene resultado.")]
    [InlineData(HttpStatusCode.UnprocessableEntity, "El resultado nutricional no es válido.")]
    public void Un_error_al_registrar_se_muestra_y_la_solicitud_sigue_en_la_lista(HttpStatusCode estado, string mensaje)
    {
        _revalorizaciones.ErrorAlRegistrar = new ApiException(estado, mensaje);
        var cut = Render();
        Abrir(cut);

        cut.Find("#resultado-revalorizacion").Change(ValoracionesApiFalsa.Buena.Id.ToString());
        cut.Find("#formulario-resultado").Submit();

        cut.WaitForAssertion(() => Assert.Equal(mensaje, cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Single(cut.FindAll("#revalorizaciones-pendientes .list-row"));
        Assert.Equal(ValoracionesApiFalsa.Buena.Id.ToString(), cut.Find("#resultado-revalorizacion").GetAttribute("value"));
    }

    [Fact]
    public void Un_doble_envio_registra_una_sola_vez()
    {
        _revalorizaciones.PausaAlRegistrar = new TaskCompletionSource();
        var cut = Render();
        Abrir(cut);
        cut.Find("#resultado-revalorizacion").Change(ValoracionesApiFalsa.Buena.Id.ToString());

        cut.Find("#formulario-resultado").Submit();
        cut.Find("#formulario-resultado").Submit();
        _revalorizaciones.PausaAlRegistrar.SetResult();

        cut.WaitForAssertion(() => Assert.Contains("Resultado registrado", cut.Markup));
        Assert.Equal(1, _revalorizaciones.Registros);
    }

    [Fact]
    public void Sin_servidor_muestra_el_mensaje_de_conexion()
    {
        _revalorizaciones.ErrorAlListar = new HttpRequestException("sin red");

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Un_error_de_la_api_al_listar_se_muestra()
    {
        _revalorizaciones.ErrorAlListar = new ApiException(HttpStatusCode.Forbidden, "Solo puedes ver las revalorizaciones que te pidieron a ti.");

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal(
            "Solo puedes ver las revalorizaciones que te pidieron a ti.", cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Mientras_carga_usa_el_estado_de_carga_compartido()
    {
        _revalorizaciones.PausaAlListar = new TaskCompletionSource();

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Contains("loading-state", cut.Markup));
        _revalorizaciones.PausaAlListar.SetResult();
        cut.WaitForAssertion(() => Assert.DoesNotContain("loading-state", cut.Markup));
    }

    /// <summary>Espera a que la lista cargue y abre el formulario del resultado de la primera solicitud.</summary>
    private static void Abrir(IRenderedComponent<RevalorizacionesPendientes> cut)
    {
        cut.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("loading-state", cut.Markup);
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Registrar resultado").Click();
            cut.Find("#formulario-resultado");
        });
    }

    [Fact]
    public void Si_falla_la_consulta_de_una_valoracion_revisada_muestra_el_error_sin_romper_la_pagina()
    {
        _valoraciones.ErrorAlListar = new ApiException(HttpStatusCode.Forbidden, "No puedes ver esa valoración.");

        var cut = Render();

        cut.WaitForAssertion(() => Assert.Equal("No puedes ver esa valoración.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Empty(cut.FindAll("#revalorizaciones-pendientes .list-row"));
    }

    [Fact]
    public void Las_valoraciones_revisadas_se_piden_a_la_vez()
    {
        var otraRevisada = Guid.NewGuid();
        _valoraciones.PorId[otraRevisada] = ValoracionesApiFalsa.Nueva(
            MenusApiFalsa.OtroMenuId, new DateTime(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc));
        _valoraciones.PausaAlObtener = new TaskCompletionSource();
        _revalorizaciones.Pendientes =
        [
            RevalorizacionesApiFalsa.Nueva(Revisada, new DateTime(2026, 11, 28, 14, 0, 0, DateTimeKind.Utc)),
            RevalorizacionesApiFalsa.Nueva(otraRevisada, new DateTime(2026, 11, 29, 14, 0, 0, DateTimeKind.Utc)),
        ];

        var cut = Render(conPendiente: false);

        // En serie, la segunda no empezaría hasta que termine la primera, que está en pausa.
        cut.WaitForAssertion(() => Assert.Equal(2, _valoraciones.ObtencionesIniciadas));
        _valoraciones.PausaAlObtener.SetResult();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("#revalorizaciones-pendientes .list-row").Count));
    }
}
