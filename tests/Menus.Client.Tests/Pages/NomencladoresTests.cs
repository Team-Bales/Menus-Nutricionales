using Bunit;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de la administración de nomencladores del issue #66.</summary>
public sealed class NomencladoresTests : BunitContext
{
    [Fact]
    public void Cambiar_seccion_carga_el_nomenclador_correspondiente()
    {
        Services.AgregarCatalogo(new CatalogoApiFalsa());

        var cut = Render<Nomencladores>();
        cut.WaitForAssertion(() => Assert.Contains("Cereales", cut.Markup));

        cut.FindAll("button").Single(button => button.TextContent == "Restricciones alimentarias").Click();

        cut.WaitForAssertion(() => Assert.Contains("Sin gluten", cut.Markup));
    }

    [Theory]
    [InlineData("Programas de atención", "Atención primaria")]
    [InlineData("Especialidades", "Nutrición clínica")]
    public void Cambiar_seccion_cubre_los_demas_tipos_administrables(string seccion, string elemento)
    {
        Services.AgregarCatalogo(new CatalogoApiFalsa());

        var cut = Render<Nomencladores>();
        cut.WaitForAssertion(() => Assert.Contains("Cereales", cut.Markup));

        cut.FindAll("button").Single(button => button.TextContent == seccion).Click();

        cut.WaitForAssertion(() => Assert.Contains(elemento, cut.Markup));
    }

    [Fact]
    public void Agregar_envia_el_nombre_y_refresca_la_seccion_actual()
    {
        var api = new CatalogoApiFalsa();
        Services.AgregarCatalogo(api);

        var cut = Render<Nomencladores>();
        cut.WaitForAssertion(() => Assert.Contains("Cereales", cut.Markup));

        cut.Find("#nombre-nomenclador").Change("Verduras");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimoNomencladorCreado);
            Assert.Equal(TipoDeNomenclador.GruposNutricionales, api.UltimoNomencladorCreado!.Value.Tipo);
            Assert.Equal("Verduras", api.UltimoNomencladorCreado.Value.Nombre);
        });
    }

    [Fact]
    public void Error_al_eliminar_se_muestra_de_forma_legible()
    {
        var api = new CatalogoApiFalsa
        {
            ErrorAlEliminar = ErrorDePrueba.Conflicto("El nomenclador está en uso.")
        };
        Services.AgregarCatalogo(api);

        var cut = Render<Nomencladores>();
        cut.WaitForAssertion(() => Assert.Contains("Cereales", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();

        cut.WaitForAssertion(() => Assert.Contains("El nomenclador está en uso.", cut.Markup));
    }

    [Fact]
    public void Eliminar_envia_el_tipo_y_el_id_del_elemento()
    {
        var api = new CatalogoApiFalsa();
        Services.AgregarCatalogo(api);

        var cut = Render<Nomencladores>();
        cut.WaitForAssertion(() => Assert.Contains("Cereales", cut.Markup));

        cut.Find("button.btn-outline-danger").Click();

        cut.WaitForAssertion(() => Assert.Equal(
            (TipoDeNomenclador.GruposNutricionales, CatalogoApiFalsa.Grupo),
            api.UltimoNomencladorEliminado));
    }

    [Fact]
    public void Error_al_agregar_se_muestra_de_forma_legible()
    {
        var api = new CatalogoApiFalsa
        {
            ErrorAlGuardar = ErrorDePrueba.Conflicto("El nombre ya existe.")
        };
        Services.AgregarCatalogo(api);

        var cut = Render<Nomencladores>();
        cut.WaitForAssertion(() => Assert.Contains("Cereales", cut.Markup));

        cut.Find("#nombre-nomenclador").Change("Cereales integrales");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("El nombre ya existe.", cut.Markup));
    }

    [Fact]
    public void Seccion_sin_elementos_muestra_el_estado_vacio()
    {
        Services.AgregarCatalogo(new CatalogoApiFalsa { Especialidades = [] });

        var cut = Render<Nomencladores>();
        cut.WaitForAssertion(() => Assert.Contains("Cereales", cut.Markup));

        cut.FindAll("button").Single(button => button.TextContent == "Especialidades").Click();

        cut.WaitForAssertion(() => Assert.Contains("No hay elementos registrados.", cut.Markup));
    }

    [Fact]
    public void Error_al_cargar_una_seccion_se_muestra_de_forma_legible()
    {
        Services.AgregarCatalogo(new CatalogoApiFalsa
        {
            ErrorAlCargarNomencladores = ErrorDePrueba.Conflicto("No se pudieron cargar los nomencladores.")
        });

        var cut = Render<Nomencladores>();

        cut.WaitForAssertion(() => Assert.Contains("No se pudieron cargar los nomencladores.", cut.Markup));
    }

    // ---- Grupos excluidos de las restricciones (#425) ----

    private static readonly Guid Lacteos = Guid.Parse("11111111-3333-3333-3333-333333333333");

    private static readonly Guid OtraRestriccion = Guid.Parse("99999999-9999-9999-9999-999999999999");

    /// <summary>Abre los grupos excluidos de la primera restricción; con <paramref name="conDosRestricciones"/> añade una segunda.</summary>
    private (CatalogoApiFalsa Api, IRenderedComponent<Nomencladores> Cut) AbrirExclusiones(bool conDosRestricciones = false)
    {
        var api = new CatalogoApiFalsa { Grupos = [new(CatalogoApiFalsa.Grupo, "Cereales"), new(Lacteos, "Lácteos")] };
        api.Exclusiones[CatalogoApiFalsa.Restriccion] = [new(CatalogoApiFalsa.Grupo, "Cereales")];
        if (conDosRestricciones)
        {
            api.Restricciones.Add(new(OtraRestriccion, "Sin lactosa"));
        }
        Services.AgregarCatalogo(api);
        var cut = Render<Nomencladores>();
        cut.WaitForAssertion(() => Assert.Contains("Cereales", cut.Markup));

        // Cada clic vuelve a cargar la sección: se hace una vez y se espera, no dentro de WaitForAssertion.
        cut.FindAll("button").Single(b => b.TextContent == "Restricciones alimentarias").Click();
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Grupos excluidos"));
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Grupos excluidos").Click();
        cut.WaitForElement("#exclusiones");
        return (api, cut);
    }

    [Fact]
    public void Una_restriccion_muestra_los_grupos_que_excluye()
    {
        var (_, cut) = AbrirExclusiones();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Grupos que excluye «Sin gluten»", cut.Find("#exclusiones").TextContent);
            Assert.Contains("Cereales", cut.Find("#exclusiones ul").TextContent);
        });
        var opciones = cut.FindAll("#grupo-a-excluir option").Select(o => o.TextContent.Trim()).ToList();
        Assert.Equal(["Elige un grupo", "Lácteos"], opciones);
    }

    [Fact]
    public void Excluir_un_grupo_lo_envia_y_lo_muestra()
    {
        var (api, cut) = AbrirExclusiones();
        cut.WaitForElement("#grupo-a-excluir");

        cut.Find("#grupo-a-excluir").Change(Lacteos.ToString());
        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Excluir").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((CatalogoApiFalsa.Restriccion, Lacteos), api.UltimaExclusion);
            Assert.Contains("Lácteos", cut.Find("#exclusiones ul").TextContent);
        });
    }

    [Fact]
    public void Excluir_sin_elegir_grupo_no_llama_a_la_api()
    {
        var (api, cut) = AbrirExclusiones();
        cut.WaitForElement("#grupo-a-excluir");

        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Excluir").Click();

        cut.WaitForAssertion(() => Assert.Contains("Elige el grupo que se excluye.", cut.Markup));
        Assert.Null(api.UltimaExclusion);
    }

    [Fact]
    public void Quitar_una_exclusion_la_envia_y_la_saca_de_la_lista()
    {
        var (api, cut) = AbrirExclusiones();

        cut.FindAll("#exclusiones ul button").Single(b => b.TextContent.Trim() == "Quitar").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal((CatalogoApiFalsa.Restriccion, CatalogoApiFalsa.Grupo), api.UltimaExclusionQuitada);
            Assert.Contains("No excluye ningún grupo.", cut.Find("#exclusiones").TextContent);
        });
    }

    [Fact]
    public void Un_conflicto_al_excluir_se_muestra()
    {
        var (api, cut) = AbrirExclusiones();
        api.ErrorAlExcluir = ErrorDePrueba.Conflicto("Una dieta exige cubrir un grupo que una de sus restricciones excluye.");
        cut.WaitForElement("#grupo-a-excluir");

        cut.Find("#grupo-a-excluir").Change(Lacteos.ToString());
        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Excluir").Click();

        cut.WaitForAssertion(() => Assert.Contains(
            "Una dieta exige cubrir un grupo que una de sus restricciones excluye.", cut.Find("[role=alert]").TextContent));
    }

    [Fact]
    public void Error_RS11_al_excluir_se_muestra_dentro_de_la_tarjeta_y_no_arriba()
    {
        var (api, cut) = AbrirExclusiones();
        api.ErrorAlExcluir = ErrorDePrueba.Conflicto("No se puede excluir «Lácteos»: lo exige la dieta Dieta basal.");
        cut.WaitForElement("#grupo-a-excluir");

        cut.Find("#grupo-a-excluir").Change(Lacteos.ToString());
        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Excluir").Click();

        const string mensaje = "No se puede excluir «Lácteos»: lo exige la dieta Dieta basal.";
        var tarjeta = cut.Find("#exclusiones");

        // El error debe aparecer DENTRO de la tarjeta #exclusiones
        cut.WaitForAssertion(() => Assert.Contains(mensaje, tarjeta.QuerySelector("[role=alert]")!.TextContent));
        // Y NO en el aviso general de arriba: ninguna alerta fuera de la tarjeta lo contiene
        var alertasFueraDeLaTarjeta = cut.FindAll("[role=alert]").Where(alerta => !tarjeta.Contains(alerta)).ToList();
        Assert.DoesNotContain(alertasFueraDeLaTarjeta, alerta => alerta.TextContent.Contains(mensaje));
    }

    [Fact]
    public void Error_de_exclusion_desaparece_al_cambiar_de_grupo_seleccionado()
    {
        var (api, cut) = AbrirExclusiones();
        api.ErrorAlExcluir = ErrorDePrueba.Conflicto("No se puede excluir «Lácteos»: lo exige la dieta Dieta basal.");
        cut.WaitForElement("#grupo-a-excluir");

        cut.Find("#grupo-a-excluir").Change(Lacteos.ToString());
        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Excluir").Click();

        cut.WaitForAssertion(() => Assert.Contains(
            "No se puede excluir «Lácteos»: lo exige la dieta Dieta basal.", cut.Find("#exclusiones [role=alert]").TextContent));

        // Cambiar a otro grupo (o a "Elige un grupo") limpia el error
        cut.Find("#grupo-a-excluir").Change(Guid.Empty.ToString());

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#exclusiones [role=alert]")));
    }

    [Fact]
    public void Error_de_exclusion_desaparece_al_excluir_con_exito()
    {
        var (api, cut) = AbrirExclusiones();
        api.ErrorAlExcluir = ErrorDePrueba.Conflicto("No se puede excluir «Lácteos»: lo exige la dieta Dieta basal.");
        cut.WaitForElement("#grupo-a-excluir");

        cut.Find("#grupo-a-excluir").Change(Lacteos.ToString());
        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Excluir").Click();

        cut.WaitForAssertion(() => Assert.Contains(
            "No se puede excluir «Lácteos»: lo exige la dieta Dieta basal.", cut.Find("#exclusiones [role=alert]").TextContent));

        // Ahora la exclusión tiene éxito
        api.ErrorAlExcluir = null;
        cut.Find("#grupo-a-excluir").Change(Lacteos.ToString());
        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Excluir").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#exclusiones [role=alert]")));
    }

    [Fact]
    public void Error_de_exclusion_desaparece_al_cambiar_de_restriccion()
    {
        var (api, cut) = AbrirExclusiones(conDosRestricciones: true);
        api.ErrorAlExcluir = ErrorDePrueba.Conflicto("No se puede excluir «Lácteos»: lo exige la dieta Dieta basal.");
        cut.WaitForElement("#grupo-a-excluir");

        cut.Find("#grupo-a-excluir").Change(Lacteos.ToString());
        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Excluir").Click();

        cut.WaitForAssertion(() => Assert.Contains(
            "No se puede excluir «Lácteos»: lo exige la dieta Dieta basal.", cut.Find("#exclusiones [role=alert]").TextContent));

        // Sin cerrar la tarjeta, abrir los grupos excluidos de la SEGUNDA restricción (segundo botón de la tabla)
        cut.FindAll("button").Where(b => b.TextContent.Trim() == "Grupos excluidos").ElementAt(1).Click();

        cut.WaitForAssertion(() => Assert.Contains("Grupos que excluye «Sin lactosa»", cut.Find("#exclusiones").TextContent));
        Assert.Empty(cut.FindAll("#exclusiones [role=alert]"));
    }

    [Fact]
    public void Cerrar_oculta_los_grupos_excluidos()
    {
        var (_, cut) = AbrirExclusiones();

        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Cerrar").Click();

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#exclusiones")));
    }

    [Fact]
    public void Solo_las_restricciones_tienen_grupos_excluidos()
    {
        Services.AgregarCatalogo(new CatalogoApiFalsa());

        var cut = Render<Nomencladores>();

        cut.WaitForAssertion(() => Assert.Contains("Cereales", cut.Markup));
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() == "Grupos excluidos");
    }

    [Fact]
    public void Sin_servidor_al_excluir_muestra_el_mensaje_de_conexion()
    {
        var (api, cut) = AbrirExclusiones();
        api.ErrorAlExcluir = new HttpRequestException("sin red");
        cut.WaitForElement("#grupo-a-excluir");

        cut.Find("#grupo-a-excluir").Change(Lacteos.ToString());
        cut.FindAll("#exclusiones button").Single(b => b.TextContent.Trim() == "Excluir").Click();

        cut.WaitForAssertion(() => Assert.Contains(MensajesDeConexion.SinServidor, cut.Find("[role=alert]").TextContent));
    }
}
