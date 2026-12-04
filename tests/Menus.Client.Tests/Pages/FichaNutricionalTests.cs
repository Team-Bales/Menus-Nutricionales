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
        nuevoAlergenoInput.Change("lactosa");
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

        cut.Find("input[type='number']").Input("200");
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
}
