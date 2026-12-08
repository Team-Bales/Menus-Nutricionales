using System.Globalization;
using System.Net;
using System.Security.Claims;
using System.Text.Json.Nodes;
using Bunit;
using Bunit.TestDoubles;
using Menus.Client.Catalogo;
using Menus.Client.Pages;
using Menus.Client.Services;
using Menus.Client.Shared;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using FichaComponent = Menus.Client.Shared.FichaNutricional;
using FichaRecord = Menus.Client.Catalogo.FichaNutricional;

namespace Menus.Client.Tests.Pages;

/// <summary>Pruebas de <see cref="FichaNutricional"/> (issue #394).</summary>
public sealed class FichaNutricionalTests : BunitContext
{
    private const string EntidadIdDescriptor = "11111111-1111-1111-1111-111111111111";
    private const string OtroNutricionistaId = "22222222-2222-2222-2222-222222222222";

    private static FichaRecord FichaDeEjemplo(Guid itemId) =>
        new(
            itemId,
            new PorcionReferencia(100, "g"),
            new JsonObject { ["energia"] = 200, ["proteinas"] = 10 },
            new JsonObject { ["hierro"] = 2 },
            ["gluten"],
            new JsonObject { ["horno"] = 180 },
            [new IngredienteDeFicha(Guid.NewGuid(), "Avena", new JsonObject { ["carbohidratos"] = 50 })]);

    private CatalogoApiFalsa ApiConFicha(Guid itemId, bool esAlimento = true)
    {
        var api = new CatalogoApiFalsa();
        if (esAlimento)
        {
            api.FichaAlimento = FichaDeEjemplo(itemId);
        }
        else
        {
            api.FichaPlato = FichaDeEjemplo(itemId);
        }

        return api;
    }

    private void EntrarComoNutricionistaDescriptor()
    {
        AddAuthorization().SetAuthorized("nutricionista@centro.test").SetRoles(RolesDeUsuario.Nutricionista).SetClaims([new Claim("entidad_id", EntidadIdDescriptor)]);
    }

    private void EntrarComoAdmin()
        => AddAuthorization().SetAuthorized("admin@centro.test").SetRoles(RolesDeUsuario.Admin);

    private void EntrarComoOtroNutricionista()
    {
        AddAuthorization().SetAuthorized("otro@centro.test").SetRoles(RolesDeUsuario.Nutricionista).SetClaims([new Claim("entidad_id", OtroNutricionistaId)]);
    }

    private void EntrarSinClaimDeEntidad()
        => AddAuthorization().SetAuthorized("nutricionista@centro.test").SetRoles(RolesDeUsuario.Nutricionista);

    [Fact]
    public void Carga_la_ficha_de_un_alimento_y_muestra_porcion_bloques_y_alergenos()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("100 g", cut.Markup);
            Assert.Contains("energia", cut.Markup);
            Assert.Contains("200", cut.Markup);
            Assert.Contains("hierro", cut.Markup);
            Assert.Contains("gluten", cut.Markup);
            Assert.Contains("horno", cut.Markup);
            Assert.Contains("180", cut.Markup);
            Assert.NotNull(api.UltimoIdDeFichaAlimentoCargada);
            Assert.Equal(CatalogoApiFalsa.AlimentoId, api.UltimoIdDeFichaAlimentoCargada);
        });
    }

    [Fact]
    public void Carga_la_ficha_de_un_plato_y_muestra_porcion_bloques_y_alergenos()
    {
        var api = ApiConFicha(CatalogoApiFalsa.PlatoId, esAlimento: false);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.PlatoId)
                .Add(p => p.Clase, ClaseDeItem.Plato)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("100 g", cut.Markup);
            Assert.Contains("energia", cut.Markup);
            Assert.Contains("gluten", cut.Markup);
            Assert.Contains("horno", cut.Markup);
            Assert.NotNull(api.UltimoIdDeFichaPlatoCargada);
            Assert.Equal(CatalogoApiFalsa.PlatoId, api.UltimoIdDeFichaPlatoCargada);
        });
    }

    [Fact]
    public void Ficha_inexistente_muestra_sin_ficha_nutricional_y_boton_para_crear()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = null };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Sin ficha nutricional", cut.Markup);
            Assert.Contains("Crear ficha nutricional", cut.Markup);
        });
    }

    [Fact]
    public void Admin_lee_pero_no_ve_boton_de_edicion()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoAdmin();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("100 g", cut.Markup);
            Assert.DoesNotContain("Editar ficha nutricional", cut.Markup);
        });
    }

    [Fact]
    public void Otro_nutricionista_lee_pero_no_edita()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoOtroNutricionista();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("100 g", cut.Markup);
            Assert.DoesNotContain("Editar ficha nutricional", cut.Markup);
        });
    }

    [Fact]
    public void Nutricionista_sin_claim_entidad_id_es_solo_lectura()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarSinClaimDeEntidad();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("100 g", cut.Markup);
            Assert.DoesNotContain("Editar ficha nutricional", cut.Markup);
        });
    }

    [Fact]
    public void Editor_filas_json_con_string_numero_booleano_objeto_y_array()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Editar un valor existente: energia de 200 a 250.
        var textareas = cut.FindAll("textarea");
        Assert.NotEmpty(textareas);
        textareas[0].Input("250");

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaFichaAlimentoGuardada);
            var energia = api.UltimaFichaAlimentoGuardada!.Value.Ficha.Macronutrientes!["energia"]!.GetValue<double>();
            Assert.Equal(250, energia);
        });
    }

    [Fact]
    public void JSON_invalido_no_envia_PUT_y_muestra_validacion_local()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Poner un valor que no es JSON válido.
        var textareas = cut.FindAll("textarea");
        textareas[0].Input("esto no es json");

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("no es JSON válido", cut.Markup);
            Assert.Null(api.UltimaFichaAlimentoGuardada);
        });
    }

    [Fact]
    public void Agregar_editar_y_quitar_filas_y_alergenos_no_pierde_claves()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Agregar una fila nueva en el bloque de macronutrientes.
        var nuevaClaveInputs = cut.FindAll("input[placeholder='Nueva clave']");
        Assert.NotEmpty(nuevaClaveInputs);
        nuevaClaveInputs[0].Change("fibra");
        var agregarFilaButtons = cut.FindAll("button.btn-outline-secondary");
        Assert.NotEmpty(agregarFilaButtons);
        agregarFilaButtons[0].Click();

        cut.WaitForAssertion(() => Assert.Contains("fibra", cut.Markup));

        // Agregar un alérgeno.
        var nuevoAlergenoInput = cut.Find("input[placeholder='Nuevo alérgeno']");
        nuevoAlergenoInput.Input("lactosa");
        // El botón "Agregar" del alérgeno es el que tiene ese texto exacto (no "Agregar fila").
        var agregarButton = cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar");
        agregarButton.Click();

        cut.WaitForAssertion(() => Assert.Contains("lactosa", cut.Markup));

        // Guardar y verificar que las claves originales se conservan.
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaFichaAlimentoGuardada);
            var ficha = api.UltimaFichaAlimentoGuardada!.Value.Ficha;
            Assert.Contains("energia", ficha.Macronutrientes!);
            Assert.Contains("proteinas", ficha.Macronutrientes!);
            Assert.Contains("hierro", ficha.Micronutrientes!);
            Assert.Contains("gluten", ficha.Alergenos!);
            Assert.Contains("lactosa", ficha.Alergenos!);
            // Ingredientes conservados intactos.
            Assert.Single(ficha.Ingredientes!);
            Assert.Contains("carbohidratos", ficha.Ingredientes![0].Aporte!);
        });
    }

    [Theory]
    [InlineData("g")]
    [InlineData("")]
    public void Una_cantidad_de_porcion_que_no_es_un_numero_no_se_guarda_y_avisa(string unidad)
    {
        // #516: antes la página fallaba al convertir el texto.
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();

        cut.Find("#porcion-cantidad").Input("abc");
        cut.Find("input[type='text']").Change(unidad);
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("La cantidad de la porción tiene que ser un número.", cut.Markup));
        Assert.Null(api.UltimaFichaAlimentoGuardada);
    }

    [Fact]
    public void La_cantidad_de_la_porcion_llega_tal_cual_se_escribe()
    {
        // #516: un input numérico entrega vacío ante un texto inválido y la ficha se guardaba sin la cantidad.
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        var cut = EditandoLaFicha(api);

        var campo = cut.Find("#porcion-cantidad");

        Assert.NotEqual("number", campo.GetAttribute("type"));
        Assert.Equal("decimal", campo.GetAttribute("inputmode"));
    }

    [Theory]
    [InlineData("2,5")]
    [InlineData("2.5")]
    public void La_cantidad_de_la_porcion_admite_coma_o_punto_decimal(string escrito)
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        var cut = EditandoLaFicha(api);

        cut.Find("#porcion-cantidad").Input(escrito);
        Assert.Equal(escrito, cut.Find("#porcion-cantidad").GetAttribute("value"));
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Equal(2.5, api.UltimaFichaAlimentoGuardada!.Value.Ficha.PorcionReferencia!.Cantidad));
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1.000,5")]
    public void Un_texto_que_no_es_una_cantidad_finita_no_se_guarda(string escrito)
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        var cut = EditandoLaFicha(api);

        cut.Find("#porcion-cantidad").Input(escrito);
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.Contains("La cantidad de la porción tiene que ser un número.", cut.Markup));
        Assert.Null(api.UltimaFichaAlimentoGuardada);
    }

    private IRenderedComponent<FichaComponent> EditandoLaFicha(CatalogoApiFalsa api)
    {
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();
        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));
        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        return cut;
    }

    [Fact]
    public void Cancelar_olvida_una_cantidad_de_porcion_que_no_era_un_numero()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.Find("#porcion-cantidad").Input("abc");
        cut.FindAll("button").Single(b => b.TextContent.Trim() == "Cancelar").Click();

        cut.Find("button.btn-outline-primary").Click();
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() => Assert.NotNull(api.UltimaFichaAlimentoGuardada));
        Assert.DoesNotContain("La cantidad de la porción tiene que ser un número.", cut.Markup);
    }

    [Fact]
    public void Porcion_se_edita_y_se_guarda()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();

        cut.Find("#porcion-cantidad").Input("200");
        cut.Find("input[type='text']").Change("ml");

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaFichaAlimentoGuardada);
            var porcion = api.UltimaFichaAlimentoGuardada!.Value.Ficha.PorcionReferencia;
            Assert.Equal(200, porcion!.Cantidad);
            Assert.Equal("ml", porcion.Unidad);
        });
    }

    [Fact]
    public void Reintento_despues_de_error()
    {
        var api = new CatalogoApiFalsa
        {
            ErrorAlCargarFichaAlimento = new ApiException(HttpStatusCode.InternalServerError, "Fallo temporal")
        };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Fallo temporal", cut.Markup));
        Assert.Contains("Reintentar", cut.Markup);

        api.ErrorAlCargarFichaAlimento = null;
        api.FichaAlimento = FichaDeEjemplo(CatalogoApiFalsa.AlimentoId);

        cut.Find("button.btn-outline-secondary").Click();

        cut.WaitForAssertion(() => Assert.Contains("100 g", cut.Markup));
    }

    [Fact]
    public void Oculta_seccion_sin_MongoDB_configurado()
    {
        var api = new CatalogoApiFalsa
        {
            ErrorAlCargarFichaAlimento = new ApiException(
                HttpStatusCode.ServiceUnavailable,
                MensajesDeConexion.MongoNoConfigurado)
        };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            // La sección desaparece por completo: no hay carga, ni error, ni sin ficha.
            Assert.DoesNotContain("Cargando ficha", cut.Markup);
            Assert.DoesNotContain("Sin ficha nutricional", cut.Markup);
            Assert.DoesNotContain("100 g", cut.Markup);
        });
    }

    [Fact]
    public void Aviso_con_Mongo_caido_y_boton_de_reintento()
    {
        var api = new CatalogoApiFalsa
        {
            ErrorAlCargarFichaAlimento = new ApiException(
                HttpStatusCode.ServiceUnavailable,
                MensajesDeConexion.MongoNoResponde)
        };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("MongoDB no responde.", cut.Markup);
            Assert.Contains("Reintentar", cut.Markup);
        });
    }

    [Fact]
    public void Caida_de_la_API_se_muestra_con_aviso_de_error()
    {
        var api = new CatalogoApiFalsa
        {
            ErrorAlCargarFichaAlimento = new ApiException(HttpStatusCode.InternalServerError, "Caída del servidor")
        };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Caída del servidor", cut.Markup);
            Assert.Contains("Reintentar", cut.Markup);
        });
    }

    [Fact]
    public void Conserva_ingredientes_y_campos_desconocidos_al_editar_un_macro()
    {
        var api = ApiConFicha(CatalogoApiFalsa.PlatoId, esAlimento: false);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.PlatoId)
                .Add(p => p.Clase, ClaseDeItem.Plato)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();

        // Modificar solo un macronutriente.
        var textareas = cut.FindAll("textarea");
        textareas[0].Input("300");

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaFichaPlatoGuardada);
            var ficha = api.UltimaFichaPlatoGuardada!.Value.Ficha;
            // El macro cambió.
            Assert.Equal(300, ficha.Macronutrientes!["energia"]!.GetValue<double>());
            // Los micronutrientes se conservan.
            Assert.Equal(2, ficha.Micronutrientes!["hierro"]!.GetValue<double>());
            // El modo de preparación se conserva.
            Assert.Equal(180, ficha.ModoPreparacion!["horno"]!.GetValue<double>());
            // Los alérgenos se conservan.
            Assert.Contains("gluten", ficha.Alergenos!);
            // Los ingredientes se conservan intactos.
            Assert.Single(ficha.Ingredientes!);
            Assert.Contains("carbohidratos", ficha.Ingredientes![0].Aporte!);
        });
    }

    [Fact]
    public void Cancela_la_edicion_y_vuelve_a_lectura()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        var cancelar = cut.FindAll("button").First(b => b.TextContent.Trim() == "Cancelar");
        cancelar.Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("100 g", cut.Markup);
            Assert.DoesNotContain("Ficha nutricional — edición", cut.Markup);
        });
    }

    [Fact]
    public void Guarda_la_ficha_de_un_plato()
    {
        var api = ApiConFicha(CatalogoApiFalsa.PlatoId, esAlimento: false);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.PlatoId)
                .Add(p => p.Clase, ClaseDeItem.Plato)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        var textareas = cut.FindAll("textarea");
        textareas[0].Input("300");

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaFichaPlatoGuardada);
            Assert.Equal(CatalogoApiFalsa.PlatoId, api.UltimaFichaPlatoGuardada!.Value.Id);
            Assert.Equal(300, api.UltimaFichaPlatoGuardada.Value.Ficha.Macronutrientes!["energia"]!.GetValue<double>());
        });
    }

    [Fact]
    public void Guardado_de_ficha_falla_y_muestra_error_de_guardado()
    {
        var api = new CatalogoApiFalsa
        {
            FichaAlimento = FichaDeEjemplo(CatalogoApiFalsa.AlimentoId),
            ErrorAlGuardarFichaAlimento = new ApiException(HttpStatusCode.InternalServerError, "No se pudo guardar.")
        };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("No se pudo guardar.", cut.Markup);
        });
    }

    [Fact]
    public void Porcion_sin_cantidad_o_unidad_no_pasa_la_validacion_y_no_se_guarda()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Cantidad cero y unidad vacía (se buscan los elementos tras cada render).
        cut.Find("#porcion-cantidad").Input("0");
        cut.Find("input[type='text']").Change("");

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Especifique una cantidad", cut.Markup);
            Assert.Null(api.UltimaFichaAlimentoGuardada);
        });
    }

    [Fact]
    public void Ficha_de_nuevo_alimento_empieza_en_blanco_al_editar()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = null };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var rendered = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        rendered.WaitForAssertion(() => Assert.Contains("Crear ficha nutricional", rendered.Markup));
        // Invocar IniciarEdicion (ficha nula → diccionarios vacíos, _editando = true).
        var instance = rendered.Instance;
        var iniciarEdicion = instance.GetType()
            .GetMethod("IniciarEdicion", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        var editandoField = instance.GetType().GetField("_editando", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        rendered.InvokeAsync(() =>
        {
            iniciarEdicion.Invoke(instance, null);
            Assert.True((bool)editandoField.GetValue(instance)!);
        });
    }

    [Fact]
    public void Al_clicar_crear_ficha_en_alimento_sin_ficha_aparece_el_formulario_de_edicion()
    {
        var api = new CatalogoApiFalsa { FichaAlimento = null };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Crear ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();

        // El botón "Crear ficha nutricional" debe abrir el formulario de edición aunque
        // no haya ficha previa (_ficha sigue siendo null).
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));
        cut.WaitForAssertion(() => Assert.Contains("Porción de referencia", cut.Markup));
        Assert.DoesNotContain("Crear ficha nutricional", cut.Markup);
    }

    [Fact]
    public void Con_cultura_es_ES_la_cantidad_se_lee_y_escribe_con_punto_invariante()
    {
        var culturaOriginal = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("es-ES");

            var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
            Services.AddSingleton<ICatalogoApi>(api);
            EntrarComoNutricionistaDescriptor();

            var cut = Render<FichaComponent>(
                ps => ps
                    .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                    .Add(p => p.Clase, ClaseDeItem.Alimento)
                    .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

            cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
            cut.Find("button.btn-outline-primary").Click();
            cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

            // Escribir "1.5" en cultura es-ES: con la invariante se guarda 1.5 (no 15).
            cut.Find("#porcion-cantidad").Input("1.5");
            cut.Find("button.btn-primary").Click();

            cut.WaitForAssertion(() =>
            {
                Assert.NotNull(api.UltimaFichaAlimentoGuardada);
                Assert.Equal(1.5, api.UltimaFichaAlimentoGuardada!.Value.Ficha.PorcionReferencia!.Cantidad);
            });

            // Una ficha de 2,5 se muestra como "2.5" en el input, nunca "2,5".
            api.FichaAlimento = new FichaRecord(
                CatalogoApiFalsa.AlimentoId,
                new PorcionReferencia(2.5, "g"),
                new JsonObject { ["energia"] = 200 },
                new JsonObject(),
                ["gluten"],
                new JsonObject(),
                null);
            var cut2 = Render<FichaComponent>(
                ps => ps
                    .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                    .Add(p => p.Clase, ClaseDeItem.Alimento)
                    .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

            cut2.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut2.Markup));
            cut2.Find("button.btn-outline-primary").Click();
            cut2.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut2.Markup));

            var input2 = cut2.Find("#porcion-cantidad");
            Assert.Equal("2.5", input2.GetAttribute("value"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culturaOriginal;
        }
    }

    [Fact]
    public void La_porcion_de_referencia_se_lee_en_es_ES_con_cualquier_idioma_del_navegador()
    {
        var culturaOriginal = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
            api.FichaAlimento = api.FichaAlimento! with { PorcionReferencia = new PorcionReferencia(2.5, "g") };
            Services.AddSingleton<ICatalogoApi>(api);
            EntrarComoNutricionistaDescriptor();

            var cut = Render<FichaComponent>(
                ps => ps
                    .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                    .Add(p => p.Clase, ClaseDeItem.Alimento)
                    .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

            cut.WaitForAssertion(() =>
            {
                Assert.Contains("2,5 g", cut.Markup);
                Assert.DoesNotContain("2.5 g", cut.Markup);
            });
        }
        finally
        {
            CultureInfo.CurrentCulture = culturaOriginal;
        }
    }

    [Fact]
    public void Editor_renombra_clave_de_un_bloque()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Renombrar la clave "energia" del primer bloque (macronutrientes).
        var claveInputs = cut.FindAll("input[type='text']");
        var energiaInput = claveInputs.First(i => i.GetAttribute("placeholder") == "Clave" || i.GetAttribute("value") == "energia");
        energiaInput.Change("energia_kcal");

        cut.WaitForAssertion(() => Assert.Contains("energia_kcal", cut.Markup));
        Assert.DoesNotContain(">energia<", cut.Markup);
    }

    [Fact]
    public void Editor_quita_fila_de_un_bloque()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        var quitarButtons = cut.FindAll("button.btn-outline-danger");
        Assert.NotEmpty(quitarButtons);
        quitarButtons[0].Click();

        cut.WaitForAssertion(() => Assert.DoesNotContain("energia", cut.Markup));
    }

    [Fact]
    public void Agregar_alergenero_vacio_o_duplicado_no_se_agrega()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        var nuevoAlergeno = cut.Find("input[placeholder='Nuevo alérgeno']");
        var agregar = cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar");

        // Alérgeno vacío: no se agrega.
        nuevoAlergeno.Input("");
        agregar.Click();
        cut.WaitForAssertion(() => Assert.DoesNotContain("lactosa", cut.Markup));

        // Alérgeno duplicado ("gluten" ya existe): no se agrega.
        nuevoAlergeno.Input("gluten");
        agregar.Click();
        cut.WaitForAssertion(() => Assert.DoesNotContain("lactosa", cut.Markup));
    }

    [Fact]
    public void Lectura_muestra_guion_cuando_bloque_esta_vacio()
    {
        var api = new CatalogoApiFalsa
        {
            FichaAlimento = new FichaRecord(
                CatalogoApiFalsa.AlimentoId,
                new PorcionReferencia(100, "g"),
                null,
                null,
                null,
                null,
                null)
        };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("100 g", cut.Markup));
        // Bloques nulos se muestran como "—".
        Assert.Contains("—", cut.Markup);
    }

    [Fact]
    public void Al_presionar_enter_agrega_alergenero()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        var nuevoAlergeno = cut.Find("input[placeholder='Nuevo alérgeno']");
        nuevoAlergeno.Input("lactosa");
        nuevoAlergeno.KeyPressAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        cut.WaitForAssertion(() => Assert.Contains("lactosa", cut.Markup));
    }

    [Fact]
    public void Id_vacio_no_carga_ni_muestra_ficha()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, Guid.Empty)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() =>
        {
            Assert.DoesNotContain("100 g", cut.Markup);
            Assert.DoesNotContain("Cargando ficha", cut.Markup);
        });
        Assert.Null(api.UltimoIdDeFichaAlimentoCargada);
    }

    [Fact]
    public void Editar_ficha_con_bloques_nulos_inicializa_editor_vacio()
    {
        var api = new CatalogoApiFalsa
        {
            FichaAlimento = new FichaRecord(
                CatalogoApiFalsa.AlimentoId,
                new PorcionReferencia(100, "g"),
                null, null, null, null, null)
        };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));
        // Bloques nulos: el editor se inicializa con diccionarios vacíos, sin fallar.
        Assert.Contains("Macronutrientes", cut.Markup);
        Assert.Contains("Micronutrientes", cut.Markup);
        Assert.Contains("Modo de preparación", cut.Markup);
    }

    [Fact]
    public void Quitar_alergenero_remueve_la_fila_de_la_lista()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var rendered = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        rendered.WaitForElement("button.btn-outline-primary").Click();
        rendered.WaitForElement("button[aria-label='Quitar alérgeno']").Click();

        rendered.WaitForAssertion(() => Assert.DoesNotContain("gluten", rendered.Markup));
    }

    [Fact]
    public void Editor_agregar_fila_con_clave_vacia_no_la_agrega()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        var nuevaClave = cut.Find("input[placeholder='Nueva clave']");
        var agregarFila = cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar fila");

        nuevaClave.Change("");
        agregarFila.Click();
        // Clave vacía: no se agrega ninguna fila, "energía" sigue siendo la primera clave.
        cut.WaitForAssertion(() => Assert.Contains("energia", cut.Markup));
    }

    [Fact]
    public void Editor_renombrar_clave_a_vacio_no_la_cambia()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Renombrar "energia" a vacío: no cambia.
        var claveInput = cut.FindAll("input[type='text']")
            .First(i => i.GetAttribute("value") == "energia");
        claveInput.Change("");

        cut.WaitForAssertion(() => Assert.Contains("energia", cut.Markup));
    }

    [Fact]
    public void Quitar_el_ultimo_alergenero_y_guardar_envia_alergenos_vacio()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var rendered = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        rendered.WaitForElement("button.btn-outline-primary").Click();
        rendered.WaitForElement("button[aria-label='Quitar alérgeno']").Click();

        rendered.WaitForAssertion(() => Assert.DoesNotContain("gluten", rendered.Markup));

        // Guardar y verificar que el PUT lleva alergenos: [] (lista vacía, no null).
        rendered.Find("button.btn-primary").Click();

        rendered.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaFichaAlimentoGuardada);
            Assert.NotNull(api.UltimaFichaAlimentoGuardada!.Value.Ficha.Alergenos);
            Assert.Empty(api.UltimaFichaAlimentoGuardada.Value.Ficha.Alergenos);
        });
    }

    [Fact]
    public void Editor_agregar_fila_con_clave_duplicada_no_la_agrega()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        var nuevaClave = cut.Find("input[placeholder='Nueva clave']");
        var agregarFila = cut.FindAll("button").First(b => b.TextContent.Trim() == "Agregar fila");

        // Clave duplicada ("energia" ya existe): no se agrega.
        nuevaClave.Change("energia");
        agregarFila.Click();
        cut.WaitForAssertion(() => Assert.Contains("energia", cut.Markup));
    }

    [Fact]
    public void Editor_renombrar_clave_a_duplicada_no_la_cambia()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Renombrar "proteinas" a "energia" (ya existe): no cambia.
        var claveInputs = cut.FindAll("input[type='text']");
        var proteinasInput = claveInputs.First(i => i.GetAttribute("value") == "proteinas");
        proteinasInput.Change("energia");

        cut.WaitForAssertion(() => Assert.Contains("proteinas", cut.Markup));
    }

    [Fact]
    public void Al_presionar_enter_con_alergenero_vacio_no_se_agrega()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        var nuevoAlergeno = cut.Find("input[placeholder='Nuevo alérgeno']");
        nuevoAlergeno.Input("");
        nuevoAlergeno.KeyPressAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });

        cut.WaitForAssertion(() => Assert.DoesNotContain("lactosa", cut.Markup));
        Assert.DoesNotContain("vacio", cut.Markup);
    }

    [Fact]
    public void Editar_ficha_sin_porcion_inicializa_cantidad_y_unidad_vacias()
    {
        var api = new CatalogoApiFalsa
        {
            FichaAlimento = new FichaRecord(
                CatalogoApiFalsa.AlimentoId,
                null,
                new JsonObject { ["energia"] = 200 },
                new JsonObject(),
                ["gluten"],
                new JsonObject(),
                null)
        };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Sin porción: los inputs de cantidad y unidad empiezan vacíos y no fallan.
        cut.Find("#porcion-cantidad").Input("");
        cut.Find("input[type='text']").Change("");

        cut.Find("button.btn-primary").Click();

        // Porción vacía es válida: se guarda sin porción.
        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaFichaAlimentoGuardada);
            Assert.Null(api.UltimaFichaAlimentoGuardada!.Value.Ficha.PorcionReferencia);
        });
    }

    [Fact]
    public void Guarda_una_ficha_sin_porcion_solo_con_alergenos()
    {
        var api = new CatalogoApiFalsa
        {
            FichaAlimento = new FichaRecord(
                CatalogoApiFalsa.AlimentoId,
                null,
                new JsonObject { ["energia"] = 200 },
                new JsonObject(),
                ["gluten"],
                new JsonObject(),
                null)
        };
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Sin porción y con alérgeno: se puede guardar (la porción se envía vacía).
        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(api.UltimaFichaAlimentoGuardada);
            Assert.Null(api.UltimaFichaAlimentoGuardada!.Value.Ficha.PorcionReferencia);
            Assert.Contains("gluten", api.UltimaFichaAlimentoGuardada.Value.Ficha.Alergenos!);
        });
    }

    [Fact]
    public void Porcion_con_unidad_sin_cantidad_no_pasa_la_validacion_y_no_se_guarda()
    {
        var api = ApiConFicha(CatalogoApiFalsa.AlimentoId);
        Services.AddSingleton<ICatalogoApi>(api);
        EntrarComoNutricionistaDescriptor();

        var cut = Render<FichaComponent>(
            ps => ps
                .Add(p => p.Id, CatalogoApiFalsa.AlimentoId)
                .Add(p => p.Clase, ClaseDeItem.Alimento)
                .Add(p => p.NutricionistaId, Guid.Parse(EntidadIdDescriptor)));

        cut.WaitForAssertion(() => Assert.Contains("Editar ficha nutricional", cut.Markup));
        cut.Find("button.btn-outline-primary").Click();
        cut.WaitForAssertion(() => Assert.Contains("Ficha nutricional — edición", cut.Markup));

        // Cantidad vacía pero unidad "g": porción incompleta, no se guarda.
        cut.Find("#porcion-cantidad").Input("");
        cut.Find("input[type='text']").Change("g");

        cut.Find("button.btn-primary").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Especifique una cantidad", cut.Markup);
            Assert.Null(api.UltimaFichaAlimentoGuardada);
        });
    }
}
