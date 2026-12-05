using Bunit;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas del detalle y la edición de relaciones de una dieta del issue #66.</summary>
public sealed class DetalleDietaTests : BunitContext
{
    /// <summary>Las páginas del catálogo exigen un rol; las pruebas entran como Admin.</summary>
    public DetalleDietaTests()
    {
        AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);
        Services.AddSingleton<IValoracionesApi>(_valoraciones);
    }

    private readonly ValoracionesApiFalsa _valoraciones = new();

    [Fact]
    public void Muestra_las_valoraciones_de_la_dieta()
    {
        _valoraciones.DeLaDieta = [ValoracionesApiFalsa.Nueva(Guid.NewGuid(), DateTime.UtcNow)];
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));

        cut.WaitForAssertion(() => Assert.Contains("Yudivián Almeida", cut.Find("#valoraciones-de-la-dieta").TextContent));
    }

    [Fact]
    public void Muestra_la_disponibilidad_calorica_de_la_dieta()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("#disponibilidad-calorica tbody tr").Count));
        Assert.Contains("Disponibilidad calórica", cut.Find("#disponibilidad-calorica").TextContent);
        Assert.Equal([CatalogoApiFalsa.DietaId], api.ConsultasDeDisponibilidad);
    }

    [Fact]
    public void Agregar_o_quitar_grupos_y_restricciones_recalcula_la_disponibilidad_sin_recargar()
    {
        var grupoNuevo = Guid.NewGuid();
        var restriccionNueva = Guid.NewGuid();
        var api = new CatalogoApiFalsa
        {
            Grupos = [new(CatalogoApiFalsa.Grupo, "Cereales"), new(grupoNuevo, "Lácteos")],
            Restricciones = [new(CatalogoApiFalsa.Restriccion, "Sin gluten"), new(restriccionNueva, "Sin lactosa")],
        };
        Services.AddSingleton<ICatalogoApi>(api);
        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));
        cut.WaitForAssertion(() => Assert.Equal("20", BancoDelNivelBajo(cut)));

        // Un grupo restringido saca ítems del banco: la API ya devuelve otra cifra.
        api.Disponibilidad = ConBancoBajo(api, 12);
        cut.Find("#grupo").Change(grupoNuevo.ToString());
        cut.Find("#tipo-cobertura").Change(TipoCobertura.Restringido.ToString());
        cut.Find(".col-sm-2 button").Click();
        cut.WaitForAssertion(() => Assert.Equal("12", BancoDelNivelBajo(cut)));

        api.Disponibilidad = ConBancoBajo(api, 13);
        cut.FindAll("tbody tr").First(f => f.TextContent.Contains("Cereales")).QuerySelector("button")!.Click();
        cut.WaitForAssertion(() => Assert.Equal("13", BancoDelNivelBajo(cut)));

        api.Disponibilidad = ConBancoBajo(api, 9);
        cut.Find("#restriccion").Change(restriccionNueva.ToString());
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Agregar" && b.ClassList.Contains("btn-primary") && b.ParentElement!.ClassList.Contains("col-auto")).Click();
        cut.WaitForAssertion(() => Assert.Equal("9", BancoDelNivelBajo(cut)));

        api.Disponibilidad = ConBancoBajo(api, 11);
        cut.FindAll("tbody tr").First(f => f.TextContent.Contains("Sin gluten")).QuerySelector("button")!.Click();
        cut.WaitForAssertion(() => Assert.Equal("11", BancoDelNivelBajo(cut)));

        Assert.Equal(5, api.ConsultasDeDisponibilidad.Count);
    }

    [Fact]
    public void Un_cambio_que_falla_o_editar_el_nombre_no_vuelven_a_consultar_la_disponibilidad()
    {
        var api = new CatalogoApiFalsa { ErrorAlEliminarDieta = ErrorDePrueba.Conflicto("El grupo no puede quitarse.") };
        Services.AddSingleton<ICatalogoApi>(api);
        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));
        cut.WaitForAssertion(() => Assert.Equal("20", BancoDelNivelBajo(cut)));

        cut.FindAll("tbody tr").First(f => f.TextContent.Contains("Cereales")).QuerySelector("button")!.Click();
        cut.WaitForAssertion(() => Assert.Contains("El grupo no puede quitarse.", cut.Markup));

        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Editar").Click();
            cut.Find("#nombre-edicion").Change("Dieta basal nueva");
        });
        cut.Find("#formulario-edicion-dieta").Submit();
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal nueva", cut.Markup));

        Assert.Single(api.ConsultasDeDisponibilidad);
    }

    private static DisponibilidadCalorica ConBancoBajo(CatalogoApiFalsa api, int banco)
        => api.Disponibilidad with { PorNivel = [api.Disponibilidad.PorNivel[0] with { ItemsDelBanco = banco }, .. api.Disponibilidad.PorNivel.Skip(1)] };

    private static string BancoDelNivelBajo(IRenderedComponent<DetalleDieta> cut)
        => cut.FindAll("#disponibilidad-calorica tbody tr")[0].QuerySelectorAll("td")[1].TextContent.Trim();

    [Fact]
    public void Muestra_los_grupos_y_las_restricciones_de_la_dieta()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Dieta basal", cut.Markup);
            Assert.Contains("Cereales", cut.Markup);
            Assert.Contains("Sin gluten", cut.Markup);
        });
    }

    [Fact]
    public void Agregar_grupo_llama_a_la_api_y_recarga_sin_navegar()
    {
        var grupoNuevo = Guid.NewGuid();
        var api = new CatalogoApiFalsa
        {
            Grupos = [new(grupoNuevo, "Leguminosas")]
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.Find("#grupo").Change(grupoNuevo.ToString());
        cut.Find(".col-sm-2 button").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimoGrupoDeDietaAgregado);
            Assert.Equal(CatalogoApiFalsa.DietaId, api.UltimoGrupoDeDietaAgregado!.Value.DietaId);
            Assert.Equal(grupoNuevo, api.UltimoGrupoDeDietaAgregado.Value.GrupoId);
            Assert.Equal(TipoCobertura.Requerido, api.UltimoGrupoDeDietaAgregado.Value.Tipo);
        });
    }

    [Fact]
    public void Error_al_modificar_muestra_el_mensaje_de_la_api()
    {
        var api = new CatalogoApiFalsa
        {
            ErrorAlEliminarDieta = ErrorDePrueba.Conflicto("El grupo no puede quitarse.")
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.FindAll("button").First(button => button.TextContent == "Quitar").Click();

        cut.WaitForAssertion(() => Assert.Contains("El grupo no puede quitarse.", cut.Markup));
    }

    [Fact]
    public void Agregar_sin_elegir_grupo_muestra_el_error_de_validacion()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.Find(".col-sm-2 button").Click();

        cut.WaitForAssertion(() => Assert.Contains("Selecciona un grupo nutricional.", cut.Markup));
        Assert.Null(api.UltimoGrupoDeDietaAgregado);
    }

    [Fact]
    public void Agregar_y_quitar_restriccion_llaman_a_la_api_con_los_ids_correctos()
    {
        var restriccionNueva = Guid.NewGuid();
        var api = new CatalogoApiFalsa
        {
            Restricciones = [new(restriccionNueva, "Sin lactosa")]
        };
        Services.AddSingleton<ICatalogoApi>(api);

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.Find("#restriccion").Change(restriccionNueva.ToString());
        cut.Find(".col-auto button").Click();
        cut.WaitForAssertion(() => Assert.Equal((CatalogoApiFalsa.DietaId, restriccionNueva), api.UltimaRestriccionAgregada));

        cut.InvokeAsync(() => cut.FindAll("button").Last(button => button.TextContent == "Quitar").Click());
        cut.WaitForAssertion(() => Assert.Equal((CatalogoApiFalsa.DietaId, CatalogoApiFalsa.Restriccion), api.UltimaRestriccionQuitada));
    }

    [Fact]
    public void Error_al_cargar_la_dieta_se_muestra_de_forma_legible()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa
        {
            ErrorAlCargarDieta = ErrorDePrueba.Conflicto("No se pudo cargar la dieta.")
        });

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));

        cut.WaitForAssertion(() => Assert.Contains("No se pudo cargar la dieta.", cut.Markup));
    }

    [Fact]
    public void Muestra_el_tipo_restringido_y_vuelve_al_catalogo()
    {
        var api = new CatalogoApiFalsa
        {
            DietaDetalle = new(
                CatalogoApiFalsa.DietaId,
                "Dieta basal",
                CatalogoApiFalsa.Programa,
                [new(CatalogoApiFalsa.Grupo, TipoCobertura.Restringido)],
                [])
        };
        Services.AddSingleton<ICatalogoApi>(api);
        var nav = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));
        cut.WaitForAssertion(() => Assert.Contains("Restringido", cut.Markup));

        cut.ClicHastaNavegar("Volver a dietas", nav, "/catalogo/dietas");
    }

    [Fact]
    public void Agregar_sin_elegir_restriccion_muestra_el_error_de_validacion()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());

        var cut = Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));
        cut.WaitForAssertion(() => Assert.Contains("Dieta basal", cut.Markup));

        cut.Find(".col-auto button").Click();

        cut.WaitForAssertion(() => Assert.Contains("Selecciona una restricción alimentaria.", cut.Markup));
    }

    // ---- Edición y baja (#425) ----

    private static IRenderedComponent<DetalleDieta> Abrir(BunitContext ctx)
    {
        var cut = ctx.Render<DetalleDieta>(ps => ps.Add(p => p.Id, CatalogoApiFalsa.DietaId));
        cut.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("loading-state", cut.Markup);
            Assert.Contains("Dieta basal", cut.Markup);
        });
        return cut;
    }

    [Fact]
    public void Editar_envia_el_nombre_y_el_programa_y_recarga_el_detalle()
    {
        var api = new CatalogoApiFalsa { Programas = [new(CatalogoApiFalsa.Programa, "Atención primaria"), new(Otro, "Pediatría")] };
        Services.AddSingleton<ICatalogoApi>(api);
        var cut = Abrir(this);

        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Editar").Click();
            cut.Find("#formulario-edicion-dieta");
        });
        cut.Find("#nombre-edicion").Change("Dieta blanda");
        cut.Find("#programa-edicion").Change(Otro.ToString());
        cut.Find("#formulario-edicion-dieta").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((CatalogoApiFalsa.DietaId, "Dieta blanda", Otro), api.UltimaDietaActualizada);
            Assert.Contains("Dieta blanda", cut.Find("h1").TextContent);
            Assert.Contains("Pediatría", cut.Markup);
            Assert.Empty(cut.FindAll("#formulario-edicion-dieta"));
        });
    }

    private static readonly Guid Otro = Guid.Parse("88888888-0000-0000-0000-000000000002");

    [Fact]
    public void Editar_sin_nombre_avisa_y_no_llama_a_la_api()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);
        var cut = Abrir(this);
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Editar").Click();
            cut.Find("#formulario-edicion-dieta");
        });

        cut.Find("#nombre-edicion").Change("");
        cut.Find("#formulario-edicion-dieta").Submit();

        cut.WaitForAssertion(() => Assert.Contains("El nombre es obligatorio.", cut.Markup));
        Assert.Null(api.UltimaDietaActualizada);
    }

    [Fact]
    public void Cancelar_la_edicion_cierra_el_formulario()
    {
        Services.AddSingleton<ICatalogoApi>(new CatalogoApiFalsa());
        var cut = Abrir(this);
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Editar").Click();
            cut.Find("#formulario-edicion-dieta");
        });

        cut.WaitForAssertion(() =>
        {
            cut.FindAll("#formulario-edicion-dieta button").Single(b => b.TextContent.Trim() == "Cancelar").Click();
            Assert.Empty(cut.FindAll("#formulario-edicion-dieta"));
        });
    }

    [Fact]
    public void Dar_de_baja_pide_confirmacion_y_vuelve_al_listado()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);
        var nav = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        var cut = Abrir(this);

        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Dar de baja").Click();
            Assert.Contains("¿Dar de baja la dieta «Dieta basal»?", cut.Markup);
        });
        Assert.Null(api.UltimaDietaDadaDeBaja);

        cut.ClicHastaNavegar("Sí, dar de baja", nav, "/catalogo/dietas");

        Assert.Equal(CatalogoApiFalsa.DietaId, api.UltimaDietaDadaDeBaja);
    }

    [Fact]
    public void Una_dieta_en_uso_no_se_da_de_baja_y_se_explica()
    {
        var api = new CatalogoApiFalsa { ErrorAlDarDeBajaDieta = ErrorDePrueba.Conflicto("La dieta tiene menús generados.") };
        Services.AddSingleton<ICatalogoApi>(api);
        var cut = Abrir(this);
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Dar de baja").Click();
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Sí, dar de baja");
        });

        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Sí, dar de baja").Click();

        cut.WaitForAssertion(() => Assert.Contains("La dieta tiene menús generados.", cut.Find("[role=alert]").TextContent));
        Assert.Contains("Dieta basal", cut.Find("h1").TextContent);
    }

    [Fact]
    public void Cancelar_la_baja_no_la_envia()
    {
        var api = new CatalogoApiFalsa();
        Services.AddSingleton<ICatalogoApi>(api);
        var cut = Abrir(this);
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Dar de baja").Click();
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "No, conservarla");
        });

        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "No, conservarla").Click();
            Assert.DoesNotContain("¿Dar de baja", cut.Markup);
        });
        Assert.Null(api.UltimaDietaDadaDeBaja);
    }

    [Fact]
    public void Un_doble_envio_de_la_edicion_la_guarda_una_vez()
    {
        var api = new CatalogoApiFalsa { PausaAlActualizarDieta = new TaskCompletionSource() };
        Services.AddSingleton<ICatalogoApi>(api);
        var cut = Abrir(this);
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Editar").Click();
            cut.Find("#formulario-edicion-dieta");
        });

        cut.Find("#formulario-edicion-dieta").Submit();
        cut.Find("#formulario-edicion-dieta").Submit();
        api.PausaAlActualizarDieta.SetResult();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#formulario-edicion-dieta")));
        Assert.Equal(1, api.DietasActualizadas);
    }

    [Fact]
    public void Un_doble_clic_en_dar_de_baja_la_envia_una_vez()
    {
        var api = new CatalogoApiFalsa { PausaAlDarDeBaja = new TaskCompletionSource() };
        Services.AddSingleton<ICatalogoApi>(api);
        var nav = Services.GetRequiredService<Bunit.TestDoubles.BunitNavigationManager>();
        var cut = Abrir(this);
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Dar de baja").Click();
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Sí, dar de baja");
        });

        var confirmar = cut.FindAll("button").Single(b => b.TextContent.Trim() == "Sí, dar de baja");
        confirmar.Click();
        cut.WaitForAssertion(() => Assert.True(
            cut.FindAll("button").Single(b => b.TextContent.Trim() == "Sí, dar de baja").HasAttribute("disabled")));
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Sí, dar de baja").Click();
        api.PausaAlDarDeBaja.SetResult();

        cut.WaitForAssertion(() => Assert.EndsWith("/catalogo/dietas", nav.Uri));
        Assert.Equal(1, api.DietasDadasDeBaja);
    }
}
