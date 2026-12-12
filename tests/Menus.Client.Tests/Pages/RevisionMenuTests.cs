using System.Net;
using System.Security.Claims;
using Bunit;
using Menus.Client.GestionDeMenus;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de la revisión de menús por un jefe de nutrición (#82).</summary>
public sealed class RevisionMenuTests : BunitContext
{
    private static readonly Guid MenuEnRevision = MenusApiFalsa.MenuId;
    private static readonly Guid OtroPendiente = Guid.Parse("aaaaaaaa-3333-3333-3333-333333333333");

    [Fact]
    public void El_jefe_ve_el_menu_y_puede_aprobarlo()
    {
        var api = new MenusApiFalsa();
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        cut.Find("#observaciones").Change("Conforme a los criterios.");
        Boton(cut, "Aprobar menú").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((MenuEnRevision, true, "Conforme a los criterios."), api.UltimoDictamen);
            Assert.Contains("El menú fue aprobado.", cut.Markup);
        });
    }

    [Fact]
    public void El_jefe_puede_rechazarlo()
    {
        var api = new MenusApiFalsa();
        Servicios(esJefe: true, api);
        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        cut.Find("#observaciones").Change("Falta un grupo requerido.");
        Boton(cut, "Rechazar menú").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((MenuEnRevision, false, "Falta un grupo requerido."), api.UltimoDictamen);
            Assert.Contains("El menú fue rechazado.", cut.Markup);
        });
    }

    [Fact]
    public void Un_no_jefe_ve_el_dictamen_de_un_menu_final()
    {
        var api = new MenusApiFalsa();
        api.Detalle = api.Detalle with
        {
            Estado = "Final",
            Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), new DateTime(2026, 11, 20, 15, 0, 0, DateTimeKind.Utc), true, "Correcto."),
        };
        Servicios(esJefe: false, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Assert.Contains("Aprobado", cut.Markup);
        Assert.Contains("Marta Ruiz", cut.Markup);
        Assert.Contains("20/11/2026", cut.Markup);
        Assert.Contains("Correcto.", cut.Markup);
        Assert.DoesNotContain("Aprobar menú", cut.Markup);
        Assert.DoesNotContain("Rechazar menú", cut.Markup);
        Assert.Equal(0, api.Dictamenes);
    }

    [Fact]
    public void Un_no_jefe_ve_el_dictamen_de_un_menu_rechazado()
    {
        var api = new MenusApiFalsa();
        api.Detalle = api.Detalle with
        {
            Estado = "Rechazado",
            Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), new DateTime(2026, 11, 20, 15, 0, 0, DateTimeKind.Utc), false, "Falta sal."),
        };
        Servicios(esJefe: false, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Assert.Contains("Rechazado", cut.Markup);
        Assert.Contains("Marta Ruiz", cut.Markup);
        Assert.Contains("20/11/2026", cut.Markup);
        Assert.Contains("Falta sal.", cut.Markup);
        Assert.DoesNotContain("Aprobar menú", cut.Markup);
        Assert.DoesNotContain("Rechazar menú", cut.Markup);
        Assert.Equal(0, api.Dictamenes);
    }

    [Fact]
    public void Un_no_jefe_nunca_ve_acciones_de_dictamen_y_no_valida()
    {
        var api = new MenusApiFalsa();
        Servicios(esJefe: false, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Assert.DoesNotContain("Aprobar menú", cut.Markup);
        Assert.DoesNotContain("Rechazar menú", cut.Markup);
        Assert.Empty(cut.FindAll("#observaciones"));
        Assert.Equal(0, api.Dictamenes);
    }

    [Fact]
    public void Un_no_jefe_ve_confeccionar_y_registrar_reemplazo_de_rechazado()
    {
        var api = ConOtroPendiente();
        api.Detalle = api.Detalle with { Estado = "Rechazado", Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), DateTime.UtcNow, false, null) };
        Servicios(esJefe: false, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Confeccionar reemplazo", cut.Markup));
        cut.WaitForElement("#reemplazo");
        var opciones = cut.FindAll("#reemplazo option").Select(o => o.GetAttribute("value")).ToList();
        Assert.Contains(OtroPendiente.ToString(), opciones);
        Assert.DoesNotContain("Aprobar menú", cut.Markup);
        Assert.DoesNotContain("Rechazar menú", cut.Markup);
        Assert.Equal(0, api.Dictamenes);

        cut.Find("#reemplazo").Change(OtroPendiente.ToString());
        Boton(cut, "Registrar reemplazo").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((OtroPendiente, MenuEnRevision), api.UltimoReemplazo);
            Assert.Contains("Reemplazo registrado.", cut.Markup);
        });
    }

    [Fact]
    public void Un_no_jefe_ve_rechazado_ya_reemplazado_sin_acciones()
    {
        var api = ConOtroPendiente();
        api.Detalle = api.Detalle with { Estado = "Rechazado", Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), DateTime.UtcNow, false, null) };
        api.Menus = [.. api.Menus.Select(m => m.Id == OtroPendiente ? m with { ReemplazaA = MenuEnRevision } : m)];
        Servicios(esJefe: false, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Reemplazado por el menú", cut.Markup));
        Assert.Contains("badge-danger", cut.Markup);
        Assert.Empty(cut.FindAll("#reemplazo"));
        Assert.DoesNotContain("Aprobar menú", cut.Markup);
        Assert.DoesNotContain("Rechazar menú", cut.Markup);
        Assert.Equal(0, api.Dictamenes);
    }

    [Fact]
    public void Un_409_al_dictaminar_muestra_el_aviso_y_conserva_el_menu_y_el_formulario()
    {
        var api = new MenusApiFalsa
        {
            ErrorAlValidar = new ApiException(HttpStatusCode.Conflict, "El creador del menú no puede dictaminarlo."),
        };
        Servicios(esJefe: true, api);
        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        cut.Find("#observaciones").Change("Observación escrita.");
        Boton(cut, "Aprobar menú").Click();

        cut.WaitForAssertion(() => Assert.Equal("El creador del menú no puede dictaminarlo.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Contains("Ana Pérez", cut.Markup);
        Assert.Equal("Observación escrita.", cut.Find("#observaciones").GetAttribute("value"));
        Assert.NotNull(Boton(cut, "Aprobar menú"));
    }

    [Fact]
    public void Un_jefe_retirado_despues_de_iniciar_sesion_no_ve_la_accion_de_dictaminar()
    {
        // El token aún dice que es jefe (se fijó al iniciar sesión), pero la base ya no.
        var api = new MenusApiFalsa();
        Servicios(esJefe: true, api, jefeEnApi: false);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Assert.Empty(cut.FindAll("#observaciones"));
        Assert.Empty(cut.FindAll("button.btn-primary"));
        Assert.Equal(0, api.Dictamenes);
    }

    [Fact]
    public void Si_no_se_puede_confirmar_la_jefatura_no_se_ofrece_dictaminar()
    {
        var api = new MenusApiFalsa();
        Servicios(esJefe: true, api, errorAlConsultarNutricionista: new ApiException(HttpStatusCode.InternalServerError, "Error."));

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        cut.WaitForAssertion(() => Assert.Contains("No se pudo confirmar su jefatura", cut.Find(".alert-warning").TextContent));
        Assert.Empty(cut.FindAll("#observaciones"));
        Assert.Empty(cut.FindAll("button.btn-primary"));
        Assert.Equal(0, api.Dictamenes);
    }

    [Fact]
    public void Un_RS03_al_dictaminar_muestra_el_motivo_que_envia_la_API()
    {
        var api = new MenusApiFalsa
        {
            ErrorAlValidar = new ApiException(HttpStatusCode.Conflict, "Solo un jefe de nutrición dictamina un menú."),
        };
        Servicios(esJefe: true, api);
        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        Boton(cut, "Aprobar menú").Click();

        cut.WaitForAssertion(() => Assert.Equal(
            "Solo un jefe de nutrición dictamina un menú.", cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Un_menu_ya_dictaminado_muestra_el_dictamen_y_no_el_formulario()
    {
        var api = new MenusApiFalsa();
        api.Detalle = api.Detalle with
        {
            Estado = "Final",
            Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), new DateTime(2026, 11, 20, 15, 0, 0, DateTimeKind.Utc), true, "Correcto."),
        };
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Marta Ruiz", cut.Markup));
        Assert.Contains("Aprobado", cut.Markup);
        Assert.Contains("Correcto.", cut.Markup);
        Assert.Contains("badge-success", cut.Markup);
        Assert.Empty(cut.FindAll("#observaciones"));
        Assert.Equal(0, api.Dictamenes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Un_error_al_cargar_muestra_el_aviso(bool esSinConexion)
    {
        var api = new MenusApiFalsa
        {
            ErrorAlObtener = esSinConexion
                ? new HttpRequestException("Failed to fetch")
                : new ApiException(HttpStatusCode.NotFound, "El menú no existe."),
        };
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        var esperado = esSinConexion ? MensajesDeConexion.SinServidor : "El menú no existe.";
        cut.WaitForAssertion(() => Assert.Equal(esperado, cut.Find("[role=alert]").TextContent.Trim()));
    }

    [Fact]
    public void Sin_servidor_al_dictaminar_muestra_el_aviso_de_conexion_y_conserva_el_menu()
    {
        var api = new MenusApiFalsa { ErrorAlValidar = new TaskCanceledException() };
        Servicios(esJefe: true, api);
        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        Boton(cut, "Rechazar menú").Click();

        cut.WaitForAssertion(() => Assert.Equal(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent.Trim()));
        Assert.Contains("Ana Pérez", cut.Markup);
    }

    [Fact]
    public void Un_segundo_clic_mientras_dictamina_no_lo_repite()
    {
        var pausa = new TaskCompletionSource();
        var api = new MenusApiFalsa { PausaAlValidar = pausa };
        Servicios(esJefe: true, api);
        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        Boton(cut, "Aprobar menú").Click();
        Boton(cut, "Aprobar menú").Click();
        pausa.SetResult();

        cut.WaitForAssertion(() => Assert.Contains("El menú fue aprobado.", cut.Markup));
        Assert.Equal(1, api.Dictamenes);
    }

    [Fact]
    public void Tras_rechazar_registra_como_reemplazo_un_menu_pendiente_de_la_misma_dieta()
    {
        var api = ConOtroPendiente();
        Servicios(esJefe: true, api);
        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Boton(cut, "Rechazar menú").Click();
        cut.WaitForElement("#reemplazo");

        var opciones = cut.FindAll("#reemplazo option").Select(o => o.GetAttribute("value")).ToList();
        Assert.Contains(OtroPendiente.ToString(), opciones);
        Assert.DoesNotContain(MenuEnRevision.ToString(), opciones);
        Assert.DoesNotContain(MenusApiFalsa.OtroMenuId.ToString(), opciones);

        cut.Find("#reemplazo").Change(OtroPendiente.ToString());
        Boton(cut, "Registrar reemplazo").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((OtroPendiente, MenuEnRevision), api.UltimoReemplazo);
            Assert.Contains("Reemplazo registrado.", cut.Markup);
        });
        Assert.Empty(cut.FindAll("#reemplazo"));
    }

    [Fact]
    public void Un_menu_rechazado_ya_reemplazado_muestra_su_reemplazo_sin_la_accion()
    {
        var api = ConOtroPendiente();
        api.Detalle = api.Detalle with { Estado = "Rechazado", Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), DateTime.UtcNow, false, null) };
        api.Menus = [.. api.Menus.Select(m => m.Id == OtroPendiente ? m with { ReemplazaA = MenuEnRevision } : m)];
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Reemplazado por el menú", cut.Markup));
        Assert.Contains("badge-danger", cut.Markup);
        Assert.Empty(cut.FindAll("#reemplazo"));
    }

    [Fact]
    public void Sin_menus_pendientes_para_reemplazar_lo_avisa()
    {
        var api = new MenusApiFalsa();
        Servicios(esJefe: true, api);
        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        Boton(cut, "Rechazar menú").Click();

        cut.WaitForAssertion(() => Assert.Contains("No hay menús pendientes de esta dieta para registrarlos como reemplazo.", cut.Markup));
    }

    [Fact]
    public void Registrar_reemplazo_sin_elegir_avisa_y_un_409_se_muestra()
    {
        var api = ConOtroPendiente();
        api.ErrorAlReemplazar = new ApiException(HttpStatusCode.Conflict, "El rechazo ya originó otro menú.");
        Servicios(esJefe: true, api);
        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        Boton(cut, "Rechazar menú").Click();
        cut.WaitForElement("#reemplazo");

        // Un repintado tardío deja obsoleto el manejador del botón o del selector: el clic se ignora sin avisar y el
        // cambio lanza UnknownEventHandlerId. Por eso cada acción se repite, junto con su comprobación, hasta que surte efecto.
        cut.WaitForAssertion(() =>
        {
            Boton(cut, "Registrar reemplazo").Click();
            Assert.Contains("Elige el menú que lo reemplaza.", cut.Markup);
        });
        Assert.Null(api.UltimoReemplazo);

        cut.WaitForAssertion(() => cut.Find("#reemplazo").Change(OtroPendiente.ToString()));
        // El envío no es idempotente (cada clic borra el error y vuelve a empezar): solo se pulsa mientras la API no
        // haya recibido la llamada, y el aviso se espera aparte.
        cut.WaitForAssertion(() =>
        {
            if (api.ReemplazosIntentados == 0)
            {
                Boton(cut, "Registrar reemplazo").Click();
            }

            Assert.Equal(1, api.ReemplazosIntentados);
        });
        cut.WaitForAssertion(() => Assert.Equal("El rechazo ya originó otro menú.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.NotEmpty(cut.FindAll("#reemplazo"));
    }

    [Fact]
    public void Un_menu_rechazado_sin_reemplazo_ofrece_confeccionar_reemplazo_vinculado()
    {
        var api = new MenusApiFalsa();
        api.Detalle = api.Detalle with { Estado = "Rechazado", Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), DateTime.UtcNow, false, null) };
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Confeccionar reemplazo", cut.Markup));
        var enlace = cut.Find("a[href*='menuRechazadoId']");
        Assert.Contains($"dietaId={CatalogoApiFalsa.DietaId}", enlace.GetAttribute("href"));
        Assert.Contains($"menuRechazadoId={MenuEnRevision}", enlace.GetAttribute("href"));
    }

    [Fact]
    public void Mientras_carga_usa_el_estado_de_carga_compartido()
    {
        // El detalle no responde hasta después de comprobar: si respondiera antes, el estado de carga ya no estaría.
        var api = new MenusApiFalsa { PausaAlObtener = new TaskCompletionSource() };
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("loading-state", cut.Markup));
        api.PausaAlObtener.SetResult();
        cut.WaitForAssertion(() => Assert.DoesNotContain("loading-state", cut.Markup));
    }

    [Fact]
    public void Un_menu_de_confeccion_manual_lo_indica()
    {
        var api = new MenusApiFalsa();
        api.Detalle = api.Detalle with { EsAutomatico = false };
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Confección manual", cut.Markup));
    }

    [Fact]
    public void Las_proporciones_usan_formato_es_ES_con_espacio_antes_del_porcentaje()
    {
        // Proporcion = 1m (100%) en el fake. En en-US renderizaría "100%"; en es-ES "100 %".
        var api = new MenusApiFalsa();
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("100 %", cut.Markup); // es-ES con espacio
            Assert.DoesNotContain("100%", cut.Markup); // en-US sin espacio
        });
    }

    [Fact]
    public void Busca_el_reemplazo_en_todas_las_paginas_de_la_dieta()
    {
        var api = new MenusApiFalsa { PaginarComoLaApi = true };
        api.Detalle = api.Detalle with { Estado = "Rechazado", Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), DateTime.UtcNow, false, null) };
        api.Menus =
        [
            .. Enumerable.Range(0, 120).Select(i => new MenuResumen(Guid.NewGuid(), CatalogoApiFalsa.DietaId, DateTime.UtcNow.AddMinutes(-i),
                new(Guid.NewGuid(), "Ana Pérez"), true, 4, "Final", null, null)),
            new(OtroPendiente, CatalogoApiFalsa.DietaId, DateTime.UtcNow.AddDays(-30), new(Guid.NewGuid(), "Luis García"), false, 6, "Pendiente", null, MenuEnRevision),
        ];
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("Reemplazado por el menú", cut.Markup));
        Assert.Equal(2, api.UltimaConsulta!.Value.Page);
    }

    [Fact]
    public void Si_la_api_declara_mas_menus_de_los_que_devuelve_no_se_queda_pidiendo_paginas()
    {
        var api = new MenusApiFalsa { PaginarComoLaApi = true, Total = 1000 };
        api.Detalle = api.Detalle with { Estado = "Rechazado", Dictamen = new(new(Guid.NewGuid(), "Marta Ruiz"), DateTime.UtcNow, false, null) };
        Servicios(esJefe: true, api);

        var cut = Render<RevisionMenu>(ps => ps.Add(p => p.Id, MenuEnRevision));

        cut.WaitForAssertion(() => Assert.Contains("No hay menús pendientes de esta dieta", cut.Markup));
        Assert.Equal(2, api.UltimaConsulta!.Value.Page);
    }

    private static MenusApiFalsa ConOtroPendiente()
    {
        var api = new MenusApiFalsa();
        api.Menus =
        [
            .. api.Menus,
            new(OtroPendiente, CatalogoApiFalsa.DietaId, DateTime.UtcNow, new(Guid.NewGuid(), "Luis García"), false, 6, "Pendiente", null, null),
        ];
        return api;
    }

    /// <summary>
    /// Registra la sesión y la API. El claim <c>esJefeNutricion</c> es lo que dice el token al iniciar sesión; <paramref name="jefeEnApi"/>
    /// es lo que dice la base ahora (#558). Por defecto coinciden.
    /// </summary>
    private void Servicios(bool esJefe, IMenusApi api, bool? jefeEnApi = null, ApiException? errorAlConsultarNutricionista = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Role, RolesDeUsuario.Nutricionista),
            new(ClaimsDeSesion.EntidadId, AdministracionApiFalsa.NutricionistaId.ToString()),
        };
        if (esJefe)
        {
            claims.Add(new Claim(RolesDeUsuario.JefeNutricion, bool.TrueString));
        }

        var usuario = new ClaimsPrincipal(new ClaimsIdentity(claims, "prueba"));
        Services.AddSingleton<AuthenticationStateProvider>(new EstadoDeAutenticacionFalso(usuario));
        Services.AddSingleton(api);
        Services.AddSingleton<IAdministracionApi>(new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, jefeEnApi ?? esJefe, [new(CatalogoApiFalsa.DietaId)]),
            Error = errorAlConsultarNutricionista,
        });
    }

    private static AngleSharp.Dom.IElement Boton(IRenderedComponent<RevisionMenu> cut, string texto)
        => cut.FindAll("button").First(b => b.TextContent.Trim() == texto);

    private sealed class EstadoDeAutenticacionFalso(ClaimsPrincipal usuario) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(usuario));
    }
}
