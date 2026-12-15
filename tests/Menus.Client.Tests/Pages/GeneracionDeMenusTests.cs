using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Administracion;
using Menus.Client.Catalogo;
using Menus.Client.GestionDeMenus;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de la generación y el listado de menús (#81).</summary>
public sealed class GeneracionDeMenusTests : BunitContext
{
    /// <summary>La API de menús es solo para nutricionistas (ADR-016).</summary>
    public GeneracionDeMenusTests()
    {
        AddAuthorization().SetAuthorized("nutri@centro.test")
            .SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims(new Claim("entidad_id", AdministracionApiFalsa.NutricionistaId.ToString()));
    }

    [Fact]
    public void Generar_envia_la_dieta_la_cantidad_las_proporciones_y_los_grupos()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        CompletarFormulario(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            var solicitud = Assert.IsType<SolicitudDeGeneracion>(api.UltimaSolicitud);
            Assert.Equal(CatalogoApiFalsa.DietaId, solicitud.DietaId);
            Assert.Equal(12, solicitud.CantidadTotalAlimentos);
            var proporcion = Assert.Single(solicitud.Distribucion);
            Assert.Equal(CatalogoApiFalsa.Tipo, proporcion.TipoPreparacionId);
            Assert.Equal(1m, proporcion.Proporcion);
            Assert.Equal([CatalogoApiFalsa.Grupo], solicitud.GruposNutricionalesIds);
            Assert.Contains("Menú generado correctamente.", cut.Markup);
        });
    }

    [Fact]
    public void Generar_envia_la_estrategia_elegida()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        CompletarFormulario(cut);
        cut.Find("#estrategia").Change(EstrategiasDeGeneracion.EquilibradaPorNivelCalorico);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(
            EstrategiasDeGeneracion.EquilibradaPorNivelCalorico, Assert.IsType<SolicitudDeGeneracion>(api.UltimaSolicitud).Estrategia));
    }

    [Fact]
    public void Por_defecto_la_estrategia_es_la_aleatoria()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        CompletarFormulario(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(
            EstrategiasDeGeneracion.Aleatoria, Assert.IsType<SolicitudDeGeneracion>(api.UltimaSolicitud).Estrategia));
    }

    [Theory]
    [InlineData("#cantidad", "abc", "La cantidad total tiene que ser un número entero.")]
    [InlineData("#cantidad", "", "La cantidad total tiene que ser un número entero.")]
    [InlineData("#cantidad", "12.5", "La cantidad total tiene que ser un número entero.")]
    [InlineData("#porcentaje-0", "abc", "El porcentaje tiene que ser un número entero.")]
    [InlineData("#porcentaje-0", "", "El porcentaje tiene que ser un número entero.")]
    public void Un_valor_que_no_es_un_numero_entero_no_genera_el_menu_y_avisa_en_espanol(string campo, string valor, string aviso)
    {
        // #516: si el texto no se convierte, el campo conservaba el valor anterior y se generaba con él.
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        CompletarFormulario(cut);

        cut.WaitForAssertion(() => cut.Find(campo).Change(valor));
        cut.WaitForAssertion(() => cut.Find("form").Submit());

        // El aviso sale junto al campo, no solo en el resumen de arriba.
        cut.WaitForAssertion(() => Assert.Contains(aviso, cut.Find(campo).ParentElement!.TextContent));
        Assert.Null(api.UltimaSolicitud);
        Assert.DoesNotContain("must be a number", cut.Markup);
        // Sin la validación del navegador, que avisaría en su idioma («Please enter a number.») antes que Blazor.
        Assert.True(cut.Find(campo).Closest("form")!.HasAttribute("novalidate"));
    }

    [Fact]
    public void El_listado_muestra_creador_fecha_origen_estado_y_parametros()
    {
        var (api, _) = Servicios();

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ana Pérez", cut.Markup);
            Assert.Contains("Luis García", cut.Markup);
            var fechaEsperada = api.Menus[0].FechaCreacion.ToLocalTime().ToString("dd/MM/yyyy HH:mm");
            Assert.Equal(fechaEsperada, cut.Find("tbody tr td").TextContent.Trim());
            Assert.DoesNotContain("1/15/2026", cut.Markup);
            Assert.Contains("Automático", cut.Markup);
            Assert.Contains("Manual", cut.Markup);
            Assert.Contains("Cantidad total: 12", cut.Markup);
            Assert.Contains("Plato fuerte", cut.Markup);
            Assert.Contains("Cereales", cut.Markup);
            Assert.Equal(CatalogoApiFalsa.DietaId, api.UltimaConsulta!.Value.DietaId);
            Assert.Equal(2, api.DetallesPedidos.Count);
        });
    }

    [Fact]
    public void No_envia_si_los_porcentajes_no_suman_cien()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        cut.Find("#cantidad").Change("12");
        cut.Find("#grupo-0").Change(true);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Los porcentajes deben sumar 100.", cut.Markup));
        Assert.Null(api.UltimaSolicitud);
    }

    [Fact]
    public void No_envia_si_no_se_selecciona_un_grupo()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        cut.Find("#cantidad").Change("12");
        cut.Find("#porcentaje-0").Change("100");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Selecciona al menos un grupo nutricional.", cut.Markup));
        Assert.Null(api.UltimaSolicitud);
    }

    [Fact]
    public void Generar_con_cantidad_total_no_numerica_no_envia_la_solicitud_y_muestra_el_aviso_en_espanol()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        cut.Find("#cantidad").Change("abc");
        cut.Find("#porcentaje-0").Change("100");
        cut.Find("#grupo-0").Change(true);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("La cantidad total tiene que ser un número entero.", cut.Markup);
            Assert.Null(api.UltimaSolicitud);
        });
    }

    [Fact]
    public void Generar_con_porcentaje_no_numerico_no_envia_la_solicitud_y_muestra_el_aviso_en_espanol()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        cut.WaitForAssertion(() => cut.Find("#cantidad").Change("12"));
        cut.WaitForAssertion(() => cut.Find("#porcentaje-0").Change("abc"));
        cut.WaitForAssertion(() => cut.Find("#grupo-0").Change(true));
        cut.WaitForAssertion(() => cut.Find("form").Submit());

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("El porcentaje tiene que ser un número entero.", cut.Markup);
            Assert.Null(api.UltimaSolicitud);
        });
    }

    [Fact]
    public void Marcar_y_desmarcar_un_grupo_lo_agrega_y_lo_quita()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        CompletarFormulario(cut);
        cut.Find("#grupo-0").Change(false);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("Selecciona al menos un grupo nutricional.", cut.Markup));
        Assert.Null(api.UltimaSolicitud);
    }

    [Fact]
    public void Muestra_el_error_de_la_api_al_generar()
    {
        var (api, _) = Servicios(new MenusApiFalsa
        {
            ErrorAlGenerar = ErrorDePrueba.Conflicto("La dieta no tiene grupos configurados.")
        });
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        CompletarFormulario(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("La dieta no tiene grupos configurados.", cut.Markup));
        Assert.Null(api.UltimaSolicitud);
    }

    [Fact]
    public void Sin_menus_muestra_el_estado_vacio()
    {
        Servicios(new MenusApiFalsa { Menus = [] });

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() => Assert.Contains("No hay menús generados para esta dieta.", cut.Markup));
    }

    [Fact]
    public void Muestra_el_error_al_cargar_el_listado()
    {
        Servicios(new MenusApiFalsa
        {
            ErrorAlListar = ErrorDePrueba.Conflicto("No se pudieron cargar los menús.")
        });

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar los menús.", cut.Markup));
    }

    [Fact]
    public void Muestra_el_error_al_cargar_un_detalle()
    {
        Servicios(new MenusApiFalsa
        {
            ErrorAlObtener = ErrorDePrueba.Conflicto("No se pudo cargar el detalle del menú.")
        });

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() => Assert.Contains("No se pudo cargar el detalle del menú.", cut.Markup));
    }

    [Fact]
    public void Muestra_el_error_al_cargar_los_catalogos_y_no_intenta_listar()
    {
        var (api, _) = Servicios(catalogo: new CatalogoApiFalsa
        {
            ErrorAlCargarNomencladores = ErrorDePrueba.Conflicto("No se pudieron cargar los tipos de preparación.")
        });

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar los tipos de preparación.", cut.Markup));
        Assert.Null(api.UltimaConsulta);
    }

    [Fact]
    public void Sin_servidor_al_cargar_los_catalogos_muestra_el_aviso_de_conexion_y_no_intenta_listar()
    {
        var (api, _) = Servicios(catalogo: new CatalogoApiFalsa
        {
            ErrorAlCargarNomencladores = new HttpRequestException("Connection refused")
        });

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
        Assert.Null(api.UltimaConsulta);
    }

    [Fact]
    public void Sin_dietas_muestra_un_aviso_y_no_intenta_listar()
    {
        var (api, _) = Servicios(catalogo: new CatalogoApiFalsa { Dietas = [] });

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() => Assert.Contains("No hay dietas configuradas", cut.Markup));
        Assert.Null(api.UltimaConsulta);
    }

    [Fact]
    public void La_paginacion_avanza_y_retrocede()
    {
        var (api, _) = Servicios(new MenusApiFalsa { Total = 25 });
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        cut.FindAll("button").Single(button => button.TextContent == "Siguiente").Click();
        // La consulta sale antes de que termine la carga, y mientras carga no hay botones de paginación (#366).
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, api.UltimaConsulta!.Value.Page);
            Assert.DoesNotContain("Cargando menús", cut.Markup);
        });

        cut.FindAll("button").Single(button => button.TextContent == "Anterior").Click();
        cut.WaitForAssertion(() => Assert.Equal(1, api.UltimaConsulta!.Value.Page));
    }

    [Fact]
    public void Buscar_menus_recarga_el_listado_para_la_dieta_elegida()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        cut.FindAll("button").Single(button => button.TextContent == "Buscar menús").Click();

        cut.WaitForAssertion(() => Assert.Equal(CatalogoApiFalsa.DietaId, api.UltimaConsulta!.Value.DietaId));
    }

    [Fact]
    public async Task Generar_omite_los_tipos_con_porcentaje_cero()
    {
        var tipos = new List<Nomenclador>
        {
            new(CatalogoApiFalsa.Tipo, "Entrante"),
            new(Guid.NewGuid(), "Plato fuerte"),
            new(Guid.NewGuid(), "Postre"),
            new(Guid.NewGuid(), "Bebida")
        };
        var (api, _) = Servicios(catalogo: new CatalogoApiFalsa { Tipos = tipos });
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#porcentaje-3");

        // InvokeAsync: cada cambio republica el render; sin envolver, el siguiente Find/Change
        // puede disparar contra un manejador ya retirado (UnknownEventHandlerIdException intermitente).
        await cut.InvokeAsync(() => cut.Find("#cantidad").Change("20"));
        await cut.InvokeAsync(() => cut.Find("#porcentaje-0").Change("25"));
        await cut.InvokeAsync(() => cut.Find("#porcentaje-1").Change("50"));
        await cut.InvokeAsync(() => cut.Find("#porcentaje-2").Change("25"));
        await cut.InvokeAsync(() => cut.Find("#grupo-0").Change(true));
        await cut.InvokeAsync(() => cut.Find("form").Submit());

        cut.WaitForAssertion(() =>
        {
            var solicitud = Assert.IsType<SolicitudDeGeneracion>(api.UltimaSolicitud);
            Assert.Equal(3, solicitud.Distribucion.Count);
            Assert.Equal([CatalogoApiFalsa.Tipo, tipos[1].Id, tipos[2].Id], solicitud.Distribucion.Select(d => d.TipoPreparacionId));
            Assert.DoesNotContain(tipos[3].Id, solicitud.Distribucion.Select(d => d.TipoPreparacionId));
        });
    }

    [Fact]
    public void Cambiar_de_dieta_recarga_el_listado_desde_la_primera_pagina()
    {
        var otraDieta = Guid.NewGuid();
        var catalogo = new CatalogoApiFalsa
        {
            Dietas =
            [
                new(CatalogoApiFalsa.DietaId, "Dieta basal", CatalogoApiFalsa.Programa, 1, 1),
                new(otraDieta, "Blanda oncológica", CatalogoApiFalsa.Programa, 1, 1)
            ]
        };
        var (api, _) = Servicios(new MenusApiFalsa { Total = 25 }, catalogo);
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        cut.FindAll("button").Single(button => button.TextContent == "Siguiente").Click();
        // La tabla se conserva mientras carga (#519), así que la espera se apoya en el pie ya actualizado.
        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, api.UltimaConsulta!.Value.Page);
            Assert.Contains("Página 2 de 3", cut.Markup);
        });

        cut.Find("#dieta").Change(otraDieta.ToString());

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(otraDieta, api.UltimaConsulta!.Value.DietaId);
            Assert.Equal(1, api.UltimaConsulta!.Value.Page);
        });
    }

    [Fact]
    public void Cambiar_de_dieta_con_fallo_en_el_listado_no_muestra_filas_de_la_dieta_anterior()
    {
        var otraDieta = Guid.NewGuid();
        var catalogo = new CatalogoApiFalsa
        {
            Dietas =
            [
                new(CatalogoApiFalsa.DietaId, "Dieta basal", CatalogoApiFalsa.Programa, 1, 1),
                new(otraDieta, "Blanda oncológica", CatalogoApiFalsa.Programa, 1, 1)
            ]
        };
        var (api, _) = Servicios(new MenusApiFalsa { Total = 25 }, catalogo);
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        api.ErrorAlListar = ErrorDePrueba.Conflicto("No se pudieron cargar los menús.");
        cut.Find("#dieta").Change(otraDieta.ToString());

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("No se pudieron cargar los menús.", cut.Markup);
            Assert.DoesNotContain("Ana Pérez", cut.Markup);
        });
    }

    [Fact]
    public void Buscar_menus_limpia_el_error_de_una_generacion_anterior()
    {
        Servicios(new MenusApiFalsa
        {
            ErrorAlGenerar = ErrorDePrueba.Conflicto("La dieta no tiene grupos configurados.")
        });
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForElement("#cantidad");

        CompletarFormulario(cut);
        cut.Find("form").Submit();
        cut.WaitForAssertion(() => Assert.Contains("La dieta no tiene grupos configurados.", cut.Markup));

        cut.FindAll("button").Single(button => button.TextContent == "Buscar menús").Click();

        cut.WaitForAssertion(() => Assert.DoesNotContain("La dieta no tiene grupos configurados.", cut.Markup));
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
    }

    [Fact]
    public void Sin_servidor_al_cargar_el_listado_muestra_el_aviso_de_conexion()
    {
        Servicios(new MenusApiFalsa { ErrorAlListar = new HttpRequestException("Connection refused") });

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup);
            Assert.DoesNotContain("Ana Pérez", cut.Markup);
        });
    }

    [Fact]
    public void Sin_servidor_al_generar_muestra_el_aviso_de_conexion()
    {
        var (api, _) = Servicios(new MenusApiFalsa { ErrorAlGenerar = new TaskCanceledException() });
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));

        CompletarFormulario(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Markup));
        Assert.Null(api.UltimaSolicitud);
    }

    [Fact]
    public void Elegir_ninguna_dieta_vacia_el_listado()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        var consultaAnterior = api.UltimaConsulta;

        cut.Find("#dieta").Change(Guid.Empty.ToString());

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Selecciona una dieta para ver sus menús.", cut.Markup);
            Assert.DoesNotContain("Ana Pérez", cut.Markup);
        });
        Assert.Equal(consultaAnterior, api.UltimaConsulta);
    }

    [Fact]
    public void Lee_dietaId_y_menuRechazadoId_de_la_url_y_los_pasa_al_formulario_manual()
    {
        var (api, _) = Servicios();
        var nav = Services.GetRequiredService<BunitNavigationManager>();
        nav.NavigateTo($"http://localhost/menus?dietaId={CatalogoApiFalsa.DietaId}&menuRechazadoId={MenusApiFalsa.OtroMenuId}");

        var cut = Render<GeneracionDeMenus>();

        // El formulario manual ofrece el menú rechazado de la URL y lo envía al confeccionar.
        cut.WaitForAssertion(() => Assert.Contains("Rechazado el", cut.Markup));
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Agregar"));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar").Click();
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Confeccionar menú"));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Confeccionar menú").Click();

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaConfeccion));
        Assert.Equal(CatalogoApiFalsa.DietaId, api.UltimaConfeccion!.Value.DietaId);
        Assert.Equal(MenusApiFalsa.OtroMenuId, api.UltimaConfeccion.Value.MenuRechazadoId);
        Assert.Contains(MenusApiFalsa.OtroMenuId, api.DetallesPedidos);
    }

    [Fact]
    public void Al_crear_desde_el_formulario_manual_avisa_y_refresca_el_listado()
    {
        var (api, _) = Servicios();
        var cut = Render<GeneracionDeMenus>();
        cut.WaitForAssertion(() => Assert.Contains("Ana Pérez", cut.Markup));
        var consultasAntes = api.DietasConsultadas.Count;

        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Agregar"));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar").Click();
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Confeccionar menú"));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Confeccionar menú").Click();

        cut.WaitForAssertion(() => Assert.Contains($"Menú creado manualmente ({MenusApiFalsa.MenuId})", cut.Markup));
        Assert.True(api.DietasConsultadas.Count > consultasAntes);
    }

    private (MenusApiFalsa Menus, CatalogoApiFalsa Catalogo) Servicios(
        MenusApiFalsa? menusApi = null,
        CatalogoApiFalsa? catalogo = null,
        AdministracionApiFalsa? administracion = null)
    {
        var menus = menusApi ?? new MenusApiFalsa();
        var catalogoApi = catalogo ?? new CatalogoApiFalsa();
        Services.AddSingleton<IMenusApi>(menus);
        Services.AgregarCatalogo(catalogoApi);
        Services.AddSingleton<IAdministracionApi>(administracion ?? new AdministracionApiFalsa());
        return (menus, catalogoApi);
    }

    private static readonly Guid DietaNoAutorizada = Guid.Parse("99999999-0000-4000-8000-000000000001");

    [Fact]
    public void Solo_ofrece_las_dietas_autorizadas_del_nutricionista_de_la_sesion()
    {
        var administracion = new AdministracionApiFalsa();
        Servicios(
            catalogo: new CatalogoApiFalsa
            {
                Dietas =
                [
                    new(DietaNoAutorizada, "Blanda oncológica", CatalogoApiFalsa.Programa, 1, 0),
                    new(CatalogoApiFalsa.DietaId, "Dieta basal", CatalogoApiFalsa.Programa, 1, 1),
                ],
            },
            administracion: administracion);

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForElement("#dieta");
        var opciones = cut.FindAll("#dieta option").Select(o => o.TextContent.Trim()).ToList();
        Assert.Contains("Dieta basal", opciones);
        Assert.DoesNotContain("Blanda oncológica", opciones);
        Assert.Equal(AdministracionApiFalsa.NutricionistaId, administracion.NutricionistaConsultado);
        Assert.Equal(CatalogoApiFalsa.DietaId.ToString(), cut.Find("#dieta").GetAttribute("value"));
    }

    [Fact]
    public void Sin_dietas_autorizadas_avisa_y_no_permite_generar()
    {
        var administracion = new AdministracionApiFalsa
        {
            Detalle = new NutricionistaDetalle(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, false, []),
        };
        Servicios(administracion: administracion);

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() => Assert.Contains("No tienes dietas autorizadas para generar menús.", cut.Markup));
        Assert.Empty(cut.FindAll("#cantidad"));
    }

    [Fact]
    public void Sin_identificador_en_la_sesion_no_ofrece_dietas_ni_consulta_al_nutricionista()
    {
        AddAuthorization().SetClaims();
        var administracion = new AdministracionApiFalsa();
        Servicios(administracion: administracion);

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() => Assert.Contains("No tienes dietas autorizadas para generar menús.", cut.Markup));
        Assert.Null(administracion.NutricionistaConsultado);
    }

    [Fact]
    public void Mientras_carga_usa_el_estado_de_carga_compartido()
    {
        var (_, catalogo) = Servicios();
        catalogo.PausaAlListarTodasLasDietas = new TaskCompletionSource();

        var cut = Render<GeneracionDeMenus>();

        Assert.Contains("loading-state", cut.Markup);
        Assert.DoesNotContain("<p class=\"text-muted\">Cargando", cut.Markup);
        catalogo.PausaAlListarTodasLasDietas.SetResult();
    }

    private static void CompletarFormulario(IRenderedComponent<GeneracionDeMenus> cut, int cantidad = 12)
    {
        // Si la página se vuelve a pintar entre la búsqueda y el evento, el elemento hallado ya no tiene manejador
        // (UnknownEventHandlerIdException): cada interacción busca el elemento de nuevo y se reintenta.
        cut.WaitForAssertion(() => cut.Find("#cantidad").Change(cantidad.ToString()));
        cut.WaitForAssertion(() => cut.Find("#porcentaje-0").Change("100"));
        cut.WaitForAssertion(() => cut.Find("#grupo-0").Change(true));
    }

    [Fact]
    public void Un_jefe_ve_revisar_para_pendiente_y_ver_revision_para_final()
    {
        // SetClaims reemplaza los claims del constructor: hace falta repetir entidad_id, con el que la página busca
        // las dietas autorizadas (#388).
        AddAuthorization().SetAuthorized("jefa@centro.test").SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims(
                new Claim(RolesDeUsuario.JefeNutricion, bool.TrueString),
                new Claim("entidad_id", AdministracionApiFalsa.NutricionistaId.ToString()));
        Servicios(administracion: new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, true, [new(CatalogoApiFalsa.DietaId)]),
        });

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains($"menus/{MenusApiFalsa.MenuId}/revision", cut.Markup);
            Assert.Contains($"menus/{MenusApiFalsa.OtroMenuId}/revision", cut.Markup);
            Assert.Contains("Revisar", cut.Markup);
            Assert.Contains("Ver revisión", cut.Markup);
        });
    }

    [Fact]
    public void Un_nutricionista_sin_jefatura_no_ve_revisar_sino_ver_revision()
    {
        Servicios();

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ana Pérez", cut.Markup);
            Assert.Contains($"menus/{MenusApiFalsa.OtroMenuId}/revision", cut.Markup);
            Assert.Contains("Ver revisión", cut.Markup);
            Assert.DoesNotContain("Revisar", cut.Markup);
        });
    }

    [Fact]
    public void Un_jefe_retirado_no_ve_el_enlace_revisar_aunque_el_token_lo_diga()
    {
        AddAuthorization().SetAuthorized("jefa@centro.test").SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims(
                new Claim(RolesDeUsuario.JefeNutricion, bool.TrueString),
                new Claim("entidad_id", AdministracionApiFalsa.NutricionistaId.ToString()));
        var administracion = new AdministracionApiFalsa
        {
            Detalle = new(AdministracionApiFalsa.NutricionistaId, "Ana Pérez", CatalogoApiFalsa.Especialidad, false, [new(CatalogoApiFalsa.DietaId)]),
        };
        Servicios(administracion: administracion);

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() => Assert.Contains("Ver revisión", cut.Markup));
        Assert.DoesNotContain($"menus/{MenusApiFalsa.MenuId}/revision", cut.Markup);
        // Específica: no debe haber ningún enlace cuyo texto sea exactamente "Revisar".
        Assert.DoesNotContain("Revisar", cut.FindAll("a").Select(a => a.TextContent.Trim()));
    }

    [Fact]
    public void Un_jefe_ve_ver_revision_para_menu_final_y_rechazado()
    {
        AddAuthorization().SetAuthorized("jefa@centro.test").SetRoles(RolesDeUsuario.Nutricionista)
            .SetClaims(
                new Claim(RolesDeUsuario.JefeNutricion, bool.TrueString),
                new Claim("entidad_id", AdministracionApiFalsa.NutricionistaId.ToString()));
        var rechazado = Guid.Parse("aaaaaaaa-4444-4444-4444-444444444444");
        var api = new MenusApiFalsa
        {
            Menus =
            [
                new(MenusApiFalsa.MenuId, CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 15, 10, 30, 0, DateTimeKind.Utc),
                    new(Guid.NewGuid(), "Ana Pérez"), true, 12, "Pendiente", null, null),
                new(MenusApiFalsa.OtroMenuId, CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 10, 9, 0, 0, DateTimeKind.Utc),
                    new(Guid.NewGuid(), "Luis García"), false, 8, "Final", null, null),
                new(rechazado, CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 20, 11, 0, 0, DateTimeKind.Utc),
                    new(Guid.NewGuid(), "Ana Pérez"), true, 10, "Rechazado", null, null),
            ]
        };
        Servicios(api);

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains($"menus/{MenusApiFalsa.OtroMenuId}/revision", cut.Markup);
            Assert.Contains($"menus/{rechazado}/revision", cut.Markup);
            Assert.Contains("Ver revisión", cut.Markup);
        });
    }

    [Fact]
    public void Un_nutricionista_sin_jefatura_ve_ver_revision_para_menu_final_y_rechazado()
    {
        var rechazado = Guid.Parse("aaaaaaaa-4444-4444-4444-444444444444");
        var api = new MenusApiFalsa
        {
            Menus =
            [
                new(MenusApiFalsa.MenuId, CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 15, 10, 30, 0, DateTimeKind.Utc),
                    new(Guid.NewGuid(), "Ana Pérez"), true, 12, "Pendiente", null, null),
                new(MenusApiFalsa.OtroMenuId, CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 10, 9, 0, 0, DateTimeKind.Utc),
                    new(Guid.NewGuid(), "Luis García"), false, 8, "Final", null, null),
                new(rechazado, CatalogoApiFalsa.DietaId, new DateTime(2026, 1, 20, 11, 0, 0, DateTimeKind.Utc),
                    new(Guid.NewGuid(), "Ana Pérez"), true, 10, "Rechazado", null, null),
            ]
        };
        Servicios(api);

        var cut = Render<GeneracionDeMenus>();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains($"menus/{MenusApiFalsa.OtroMenuId}/revision", cut.Markup);
            Assert.Contains($"menus/{rechazado}/revision", cut.Markup);
            Assert.Contains("Ver revisión", cut.Markup);
            Assert.DoesNotContain("Revisar", cut.Markup);
        });
    }

}
