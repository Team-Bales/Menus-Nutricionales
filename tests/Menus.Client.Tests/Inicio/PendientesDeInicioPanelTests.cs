using System.Net;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Inicio;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Inicio;

/// <summary>Pruebas del panel de pendientes del inicio y de la insignia de la barra superior (#512).</summary>
public sealed class PendientesDeInicioPanelTests : BunitContext
{
    private readonly PendientesApiFalsa _api = new();
    private readonly AlmacenDeVistosFalso _almacen = new();

    private static Pendiente Nuevo(string titulo, string tipo = "revalorizacion", Guid? referencia = null, int haceHoras = 1)
        => new(tipo, Guid.NewGuid(), referencia, titulo, "Detalle de " + titulo, DateTime.UtcNow.AddHours(-haceHoras));

    private IRenderedComponent<TComponent> RenderComo<TComponent>(string rol)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
    {
        AddAuthorization().SetAuthorized("usuario@centro.test").SetRoles(rol)
            .SetClaims(new System.Security.Claims.Claim("sub", AlmacenDeVistosFalso.Usuario));
        Services.AddSingleton<IPendientesApi>(_api);
        Services.AddSingleton<IAlmacenDeVistos>(_almacen);
        Services.AddScoped<ColaDePendientes>();
        return Render<TComponent>();
    }

    // ---- Panel ----

    [Fact]
    public void El_nutricionista_ve_sus_pendientes_con_titulo_detalle_y_enlace_a_su_pantalla()
    {
        var paciente = Guid.NewGuid();
        _api.Resultado = new(2,
        [
            Nuevo("Revalorización solicitada por Ana"),
            Nuevo("Valoración Buena de Luis", "valoracion-de-paciente", paciente),
        ]);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".list-row").Count));
        Assert.Contains("Revalorización solicitada por Ana", cut.Markup);
        Assert.Contains("Detalle de Valoración Buena de Luis", cut.Markup);
        var enlaces = cut.FindAll(".list-row a").Select(a => a.GetAttribute("href")).ToList();
        Assert.Contains("revalorizaciones", enlaces);
        Assert.Contains($"admin/pacientes/{paciente}", enlaces);
    }

    [Fact]
    public void El_paciente_ve_sus_valoraciones_y_va_a_mi_atencion()
    {
        _api.Resultado = new(1, [Nuevo("Nueva valoración: Buena", "valoracion-propia")]);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Paciente);

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".list-row")));
        Assert.Equal("mi-atencion", cut.Find(".list-row a").GetAttribute("href"));
    }

    [Fact]
    public void El_admin_ve_lo_que_le_falta_al_catalogo_con_enlace_a_la_accion_y_sin_fecha()
    {
        var paciente = Nuevo("Ana no está inscrita en ninguna dieta", "paciente-sin-dieta");
        _api.Resultado = new(1, [paciente]);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Admin);

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".list-row")));
        Assert.Equal($"admin/pacientes/{paciente.Id}", cut.Find(".list-row a").GetAttribute("href"));
        Assert.DoesNotContain(DateTime.UtcNow.ToLocalTime().ToString("dd/MM/yyyy"), cut.Find(".list-row-sub").TextContent);
    }

    [Fact]
    public void Un_paciente_sin_dieta_ofrece_el_boton_Inscribir_hacia_su_ficha()
    {
        var paciente = Nuevo("Ana no está inscrita en ninguna dieta", "paciente-sin-dieta");
        _api.Resultado = new(1, [paciente]);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Admin);

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".list-row")));
        var boton = cut.Find(".list-row a.btn");
        Assert.Equal("Inscribir", boton.TextContent.Trim());
        Assert.Equal($"admin/pacientes/{paciente.Id}", boton.GetAttribute("href"));
    }

    [Theory]
    [InlineData("nutricionista-sin-dietas")]
    [InlineData("dieta-sin-menus")]
    [InlineData("revalorizacion")]
    public void Los_demas_pendientes_no_llevan_boton_de_accion(string tipo)
    {
        _api.Resultado = new(1, [Nuevo("Algo pendiente", tipo)]);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Admin);

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".list-row")));
        Assert.Empty(cut.FindAll(".list-row a.btn"));
    }

    [Fact]
    public void Sin_pendientes_muestra_el_estado_vacio()
    {
        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Contains("No tienes pendientes.", cut.Markup));
        Assert.Empty(cut.FindAll(".list-row"));
    }

    [Fact]
    public void Mientras_carga_muestra_el_estado_de_carga_compartido()
    {
        _api.Pausa = new TaskCompletionSource();

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Contains("Cargando pendientes…", cut.Markup));
        Assert.NotEmpty(cut.FindAll(".loading-state"));

        _api.Pausa.SetResult();

        cut.WaitForAssertion(() => Assert.Contains("No tienes pendientes.", cut.Markup));
        Assert.Empty(cut.FindAll(".loading-state"));
    }

    [Fact]
    public void Un_error_usa_el_aviso_compartido_y_no_muestra_el_estado_vacio()
    {
        _api.Error = new ApiException(HttpStatusCode.InternalServerError, "No se pudo cargar la cola.");

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal("No se pudo cargar la cola.", cut.Find("[role=alert]").TextContent.Trim()));
        Assert.DoesNotContain("No tienes pendientes.", cut.Markup);
    }

    [Fact]
    public void Los_no_vistos_llevan_un_punto_y_los_vistos_no()
    {
        var visto = Nuevo("Ya visto");
        var nuevo = Nuevo("Sin ver");
        _api.Resultado = new(2, [nuevo, visto]);
        _almacen.Guardado.Add(visto.Clave);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".list-row").Count));
        Assert.Contains("pendiente-nuevo", cut.FindAll(".list-row")[0].ClassName);
        Assert.DoesNotContain("pendiente-nuevo", cut.FindAll(".list-row")[1].ClassName);
        Assert.Contains("Sin ver", cut.FindAll(".list-row")[0].TextContent);
    }

    [Fact]
    public void Abrir_un_pendiente_lo_marca_como_visto()
    {
        var pendiente = Nuevo("Abrir");
        _api.Resultado = new(1, [pendiente]);
        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".list-row a")));

        cut.Find(".list-row a").Click();

        cut.WaitForAssertion(() => Assert.Contains(pendiente.Clave, _almacen.Guardado));
        Assert.DoesNotContain("pendiente-nuevo", cut.Find(".list-row").ClassName);
    }

    [Fact]
    public void Marcar_todo_como_visto_deja_todos_sin_punto_y_oculta_el_boton()
    {
        _api.Resultado = new(2, [Nuevo("Uno"), Nuevo("Dos")]);
        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".list-row").Count));

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Marcar todo como visto").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".pendiente-nuevo")));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Marcar todo como visto");
        Assert.Equal(2, _almacen.Guardado.Count);
    }

    [Fact]
    public void Con_mas_de_cinco_muestra_cinco_y_ver_todas_despliega_el_resto()
    {
        _api.Resultado = new(7, [.. Enumerable.Range(1, 7).Select(i => Nuevo($"Pendiente {i}", haceHoras: i))]);
        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);
        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".list-row").Count));

        cut.FindAll("button").Single(b => b.TextContent.Contains("Ver todas (7)")).Click();

        cut.WaitForAssertion(() => Assert.Equal(7, cut.FindAll(".list-row").Count));
        cut.FindAll("button").Single(b => b.TextContent.Contains("Ver menos")).Click();
        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".list-row").Count));
    }

    [Fact]
    public void Con_cinco_o_menos_no_hay_ver_todas()
    {
        _api.Resultado = new(5, [.. Enumerable.Range(1, 5).Select(i => Nuevo($"Pendiente {i}"))]);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal(5, cut.FindAll(".list-row").Count));
        Assert.DoesNotContain("Ver todas", cut.Markup);
    }

    [Fact]
    public void Si_el_total_supera_la_lista_lo_dice()
    {
        _api.Resultado = new(60, [.. Enumerable.Range(1, 6).Select(i => Nuevo($"Pendiente {i}"))]);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Contains("Ver todas (6 de 60)", cut.Markup));
        cut.FindAll("button").Single(b => b.TextContent.Contains("Ver todas")).Click();
        cut.WaitForAssertion(() => Assert.Contains("Se muestran los 6 más recientes de 60.", cut.Markup));
    }

    [Theory]
    [InlineData("paciente-sin-dieta", "users")]
    [InlineData("nutricionista-sin-dietas", "users")]
    [InlineData("dieta-sin-menus", "clipboard")]
    [InlineData("valoracion-propia", "activity")]
    public void Cada_pendiente_del_admin_lleva_su_icono(string tipo, string icono)
    {
        _api.Resultado = new(1, [Nuevo("Algo por atender", tipo)]);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Admin);

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".list-row")));
        Assert.Equal(icono, cut.FindComponents<Menus.Client.Shared.Icon>().Single().Instance.Name);
    }

    [Fact]
    public void Un_menu_por_dictaminar_lleva_su_icono_y_enlaza_a_la_revision()
    {
        var menu = Nuevo("Menú de Renal por dictaminar", "menu-por-dictaminar") with { Detalle = null };
        _api.Resultado = new(1, [menu]);

        var cut = RenderComo<PendientesDeInicioPanel>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal($"menus/{menu.Id}/revision", cut.Find(".list-row a").GetAttribute("href")));
        Assert.Equal("check", cut.FindComponents<Menus.Client.Shared.Icon>().Single().Instance.Name);
        Assert.DoesNotContain("·", cut.Find(".list-row-sub").TextContent);
    }

    // ---- Insignia ----

    [Fact]
    public void La_insignia_muestra_cuantos_pendientes_hay_sin_ver_y_lo_anuncia()
    {
        var visto = Nuevo("Visto");
        _api.Resultado = new(3, [Nuevo("Uno"), Nuevo("Dos"), visto]);
        _almacen.Guardado.Add(visto.Clave);

        var cut = RenderComo<InsigniaDePendientes>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal("2", cut.Find(".topbar-badge").TextContent.Trim()));
        Assert.Equal("2 pendientes sin ver", cut.Find("a").GetAttribute("aria-label"));
    }

    [Fact]
    public void La_insignia_lleva_al_inicio_donde_esta_el_panel()
    {
        _api.Resultado = new(1, [Nuevo("Uno")]);

        var cut = RenderComo<InsigniaDePendientes>(RolesDeUsuario.Nutricionista);

        Assert.Equal("/", cut.Find("a.topbar-pendientes").GetAttribute("href"));
    }

    [Fact]
    public void Con_la_lista_recortada_y_todos_vistos_la_insignia_no_muestra_numero()
    {
        var uno = Nuevo("Uno");
        var dos = Nuevo("Dos");
        _api.Resultado = new(53, [uno, dos]);
        _almacen.Guardado.UnionWith([uno.Clave, dos.Clave]);

        var cut = RenderComo<InsigniaDePendientes>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal("Sin pendientes por ver", cut.Find("a").GetAttribute("aria-label")));
        Assert.Empty(cut.FindAll(".topbar-badge"));
        Assert.Equal(53, _api.Resultado.Total);
    }

    [Fact]
    public void Con_un_solo_pendiente_el_texto_va_en_singular()
    {
        _api.Resultado = new(1, [Nuevo("Uno")]);

        var cut = RenderComo<InsigniaDePendientes>(RolesDeUsuario.Paciente);

        cut.WaitForAssertion(() => Assert.Equal("1 pendiente sin ver", cut.Find("a").GetAttribute("aria-label")));
    }

    [Fact]
    public void Sin_pendientes_por_ver_la_insignia_no_muestra_numero()
    {
        var visto = Nuevo("Visto");
        _api.Resultado = new(1, [visto]);
        _almacen.Guardado.Add(visto.Clave);

        var cut = RenderComo<InsigniaDePendientes>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal("Sin pendientes por ver", cut.Find("a").GetAttribute("aria-label")));
        Assert.Empty(cut.FindAll(".topbar-badge"));
    }

    [Fact]
    public void La_insignia_se_actualiza_al_marcar_un_pendiente_como_visto()
    {
        var uno = Nuevo("Uno");
        _api.Resultado = new(1, [uno]);
        var cut = RenderComo<InsigniaDePendientes>(RolesDeUsuario.Nutricionista);
        cut.WaitForAssertion(() => Assert.Equal("1", cut.Find(".topbar-badge").TextContent.Trim()));

        cut.InvokeAsync(() => Services.GetRequiredService<ColaDePendientes>().MarcarVistoAsync(uno));

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".topbar-badge")));
    }

    [Fact]
    public void Un_error_al_cargar_deja_la_insignia_sin_numero()
    {
        _api.Error = new ApiException(HttpStatusCode.InternalServerError, "Fallo.");

        var cut = RenderComo<InsigniaDePendientes>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal("No se pudieron cargar los pendientes", cut.Find("a").GetAttribute("aria-label")));
        Assert.Empty(cut.FindAll(".topbar-badge"));
    }

    [Fact]
    public void Mientras_carga_la_insignia_no_afirma_que_no_hay_pendientes()
    {
        _api.Pausa = new TaskCompletionSource();

        var cut = RenderComo<InsigniaDePendientes>(RolesDeUsuario.Nutricionista);

        cut.WaitForAssertion(() => Assert.Equal("Cargando pendientes", cut.Find("a").GetAttribute("aria-label")));
        _api.Pausa.SetResult();
        cut.WaitForAssertion(() => Assert.Equal("Sin pendientes por ver", cut.Find("a").GetAttribute("aria-label")));
    }

    [Fact]
    public void El_admin_tambien_ve_la_insignia_con_sus_pendientes()
    {
        _api.Resultado = new(1, [Nuevo("Dieta renal no tiene menús", "dieta-sin-menus")]);

        var cut = RenderComo<InsigniaDePendientes>(RolesDeUsuario.Admin);

        cut.WaitForAssertion(() => Assert.Equal("1 pendiente sin ver", cut.Find("a").GetAttribute("aria-label")));
    }
}
