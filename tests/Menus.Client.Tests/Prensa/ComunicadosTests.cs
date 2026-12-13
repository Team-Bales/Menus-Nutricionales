using System.Net;
using Bunit;
using Menus.Client.Pages;
using Menus.Client.Prensa;
using Menus.Client.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Prensa;

/// <summary>Pruebas de las novedades del inicio, la lista completa y la administración de comunicados (#513).</summary>
public sealed class ComunicadosTests : BunitContext
{
    private readonly ComunicadosApiFalsa _api = new();

    public ComunicadosTests() => Services.AddSingleton<IComunicadosApi>(_api);

    private static ApiException Fallo(string mensaje) => new(HttpStatusCode.InternalServerError, mensaje);

    private static AngleSharp.Dom.IElement Boton<T>(IRenderedComponent<T> cut, string texto)
        where T : IComponent
        => cut.FindAll("button").First(b => b.TextContent.Trim() == texto);

    private IRenderedComponent<AdministrarComunicados> Administracion(params Comunicado[] comunicados)
    {
        _api.Comunicados = [.. comunicados];
        var cut = Render<AdministrarComunicados>();
        cut.WaitForAssertion(() => Assert.DoesNotContain("Cargando comunicados…", cut.Markup));
        return cut;
    }

    // ---- Novedades del inicio ----

    [Fact]
    public void El_inicio_muestra_los_tres_mas_recientes_y_enlaza_a_todos()
    {
        _api.Comunicados = [.. Enumerable.Range(1, 4).Select(i => ComunicadosApiFalsa.Nuevo($"Aviso {i}"))];

        var cut = Render<NovedadesDelInicio>();

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".comunicado").Count));
        Assert.Contains("Aviso 1", cut.Markup);
        Assert.Contains("Texto de Aviso 1", cut.Markup);
        Assert.Contains("05/12/2026", cut.Markup);
        Assert.DoesNotContain("Aviso 4", cut.Markup);
        Assert.Equal("comunicados", cut.Find("a.panel-link").GetAttribute("href"));
        Assert.Equal(["vigentes"], _api.Llamadas);
    }

    [Fact]
    public void Sin_comunicados_el_inicio_lo_dice_y_no_ofrece_ver_todos()
    {
        var cut = Render<NovedadesDelInicio>();

        cut.WaitForAssertion(() => Assert.Contains("No hay novedades.", cut.Markup));
        Assert.Empty(cut.FindAll("a.panel-link"));
    }

    [Fact]
    public void Mientras_carga_el_inicio_muestra_el_estado_de_carga()
    {
        _api.PausaAlListar = new TaskCompletionSource();

        var cut = Render<NovedadesDelInicio>();

        Assert.Contains("Cargando novedades…", cut.Markup);
        _api.PausaAlListar.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("No hay novedades.", cut.Markup));
    }

    [Fact]
    public void Un_error_en_las_novedades_se_muestra_sin_decir_que_no_hay()
    {
        _api.Error = Fallo("No se pudieron cargar.");

        var cut = Render<NovedadesDelInicio>();

        cut.WaitForAssertion(() => Assert.Equal("No se pudieron cargar.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.DoesNotContain("No hay novedades.", cut.Markup);
    }

    // ---- Lista completa ----

    [Fact]
    public void La_pagina_de_comunicados_muestra_todos_los_vigentes()
    {
        _api.Comunicados = [.. Enumerable.Range(1, 5).Select(i => ComunicadosApiFalsa.Nuevo($"Aviso {i}"))];

        var cut = Render<ListaDeComunicados>();

        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".comunicado").Count));
        Assert.Equal(["vigentes"], _api.Llamadas);
    }

    [Fact]
    public void La_pagina_de_comunicados_cubre_la_carga_y_el_estado_vacio()
    {
        _api.PausaAlListar = new TaskCompletionSource();

        var cut = Render<ListaDeComunicados>();

        Assert.Contains("Cargando comunicados…", cut.Markup);
        _api.PausaAlListar.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("No hay comunicados.", cut.Markup));
    }

    [Fact]
    public void Un_error_en_la_pagina_de_comunicados_se_muestra()
    {
        _api.Error = Fallo("Fallo.");

        var cut = Render<ListaDeComunicados>();

        cut.WaitForAssertion(() => Assert.Equal("Fallo.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.DoesNotContain("No hay comunicados.", cut.Markup);
    }

    // ---- Administración ----

    [Fact]
    public void La_administracion_muestra_destinatario_autor_y_estado_y_no_deja_tocar_lo_retirado()
    {
        var cut = Administracion(
            ComunicadosApiFalsa.Nuevo("Vigente", "Personal", publicadoPor: "admin@centro.test"),
            ComunicadosApiFalsa.Nuevo("Viejo", "Pacientes", retirado: true));

        var filas = cut.FindAll(".comunicado");
        Assert.Equal(2, filas.Count);
        Assert.Contains("Para: Personal", filas[0].TextContent);
        Assert.Contains("admin@centro.test", filas[0].TextContent);
        Assert.Equal(2, filas[0].QuerySelectorAll("button").Length);
        Assert.Contains("Retirado el 06/12/2026", filas[1].TextContent);
        Assert.Empty(filas[1].QuerySelectorAll("button"));
        Assert.Equal(["todos"], _api.Llamadas);
    }

    [Fact]
    public void La_administracion_cubre_la_carga_y_el_estado_vacio()
    {
        _api.PausaAlListar = new TaskCompletionSource();

        var cut = Render<AdministrarComunicados>();

        Assert.Contains("Cargando comunicados…", cut.Markup);
        _api.PausaAlListar.SetResult();
        cut.WaitForAssertion(() => Assert.Contains("No hay comunicados.", cut.Markup));
    }

    [Fact]
    public void Un_error_al_listar_en_la_administracion_se_muestra()
    {
        _api.Error = Fallo("Fallo.");

        var cut = Render<AdministrarComunicados>();

        cut.WaitForAssertion(() => Assert.Equal("Fallo.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.DoesNotContain("No hay comunicados.", cut.Markup);
    }

    [Fact]
    public void Publicar_envia_el_formulario_recarga_y_lo_vacia()
    {
        var cut = Administracion();

        cut.Find("#titulo").Change("Nuevo horario");
        cut.Find("#texto").Change("Se abre a las 8.");
        cut.Find("#destinatario").Change("Pacientes");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Comunicado publicado.", cut.Markup));
        Assert.Equal(["todos", "publicar", "todos"], _api.Llamadas);
        Assert.Equal("Nuevo horario", _api.Enviado!.Titulo);
        Assert.Equal("Se abre a las 8.", _api.Enviado.Texto);
        Assert.Equal("Pacientes", _api.Enviado.Destinatario);
        Assert.Equal("", cut.Find("#titulo").GetAttribute("value") ?? "");
    }

    [Fact]
    public void Sin_titulo_ni_texto_no_se_envia_y_se_avisa_en_cada_campo()
    {
        var cut = Administracion();

        cut.Find("form").Submit();

        Assert.Contains("El título es obligatorio.", cut.Markup);
        Assert.Contains("El texto es obligatorio.", cut.Markup);
        Assert.DoesNotContain("publicar", _api.Llamadas);
    }

    [Fact]
    public void El_formulario_limita_la_longitud()
    {
        var cut = Administracion();

        cut.Find("#titulo").Change(new string('a', 121));
        cut.Find("#texto").Change(new string('b', 2001));
        cut.Find("form").Submit();

        Assert.Contains("El título no puede exceder 120 caracteres.", cut.Markup);
        Assert.Contains("El texto no puede exceder 2000 caracteres.", cut.Markup);
        Assert.DoesNotContain("publicar", _api.Llamadas);
    }

    [Fact]
    public void Mientras_se_publica_el_boton_queda_deshabilitado()
    {
        _api.Pausa = new TaskCompletionSource();
        var cut = Administracion();
        cut.Find("#titulo").Change("T");
        cut.Find("#texto").Change("X");

        cut.Find("form").Submit();

        Assert.True(cut.Find("button[type=submit]").HasAttribute("disabled"));
        _api.Pausa.SetResult();
        cut.WaitForAssertion(() => Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled")));
    }

    [Fact]
    public void Editar_carga_los_datos_y_guarda_sobre_ese_comunicado()
    {
        var comunicado = ComunicadosApiFalsa.Nuevo("Original", "Personal");
        var cut = Administracion(comunicado);

        Boton(cut, "Editar").Click();
        Assert.Equal("Original", cut.Find("#titulo").GetAttribute("value"));
        cut.Find("#titulo").Change("Corregido");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Comunicado actualizado.", cut.Markup));
        Assert.Contains($"editar:{comunicado.Id}", _api.Llamadas);
        Assert.Equal("Corregido", _api.Enviado!.Titulo);
        Assert.Equal("Personal", _api.Enviado.Destinatario);
        Assert.Contains("Nuevo comunicado", cut.Markup);
    }

    [Fact]
    public void Editar_lleva_el_foco_al_formulario_que_puede_estar_fuera_de_la_vista()
    {
        var cut = Administracion(ComunicadosApiFalsa.Nuevo("Original"));

        Boton(cut, "Editar").Click();

        JSInterop.VerifyFocusAsyncInvoke();
    }

    [Fact]
    public void Cancelar_la_edicion_vuelve_al_alta()
    {
        var cut = Administracion(ComunicadosApiFalsa.Nuevo("Original"));
        Boton(cut, "Editar").Click();

        Boton(cut, "Cancelar").Click();

        Assert.Contains("Nuevo comunicado", cut.Markup);
        Assert.Equal("", cut.Find("#titulo").GetAttribute("value") ?? "");
    }

    [Fact]
    public void Retirar_pide_confirmacion_antes_de_llamar_a_la_api()
    {
        var comunicado = ComunicadosApiFalsa.Nuevo("Aviso");
        var cut = Administracion(comunicado);

        Boton(cut, "Retirar").Click();
        Boton(cut, "No retirar").Click();
        Assert.DoesNotContain($"retirar:{comunicado.Id}", _api.Llamadas);
        Boton(cut, "Retirar").Click();
        Boton(cut, "Confirmar retiro").Click();

        cut.WaitForAssertion(() => Assert.Contains("Comunicado retirado.", cut.Markup));
        Assert.Contains($"retirar:{comunicado.Id}", _api.Llamadas);
    }

    [Fact]
    public void Retirar_el_que_se_estaba_editando_vacia_el_formulario()
    {
        var cut = Administracion(ComunicadosApiFalsa.Nuevo("Aviso"));
        Boton(cut, "Editar").Click();

        Boton(cut, "Retirar").Click();
        Boton(cut, "Confirmar retiro").Click();

        cut.WaitForAssertion(() => Assert.Contains("Nuevo comunicado", cut.Markup));
    }

    [Fact]
    public void Un_error_al_guardar_se_muestra_y_conserva_lo_escrito()
    {
        var cut = Administracion();
        _api.Error = Fallo("No se pudo guardar.");

        cut.Find("#titulo").Change("T");
        cut.Find("#texto").Change("X");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("No se pudo guardar.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Equal("T", cut.Find("#titulo").GetAttribute("value"));
        Assert.DoesNotContain("Comunicado publicado.", cut.Markup);
    }

    [Fact]
    public void Si_falla_la_recarga_tras_publicar_el_exito_lo_explica()
    {
        var cut = Administracion();
        _api.ErrorAlListar = Fallo("No se pudieron cargar.");

        cut.Find("#titulo").Change("T");
        cut.Find("#texto").Change("X");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("No se pudieron cargar.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Equal(
            "Comunicado publicado. Falta actualizar la lista: recarga la página.", cut.Find("[role=status]").TextContent.Trim());
    }

    [Fact]
    public void Un_error_al_retirar_se_muestra()
    {
        var cut = Administracion(ComunicadosApiFalsa.Nuevo("Aviso"));
        _api.Error = Fallo("El comunicado ya está retirado.");

        Boton(cut, "Retirar").Click();
        Boton(cut, "Confirmar retiro").Click();

        cut.WaitForAssertion(() => Assert.Equal("El comunicado ya está retirado.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.DoesNotContain("Comunicado retirado.", cut.Markup);
    }
}
