using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Menus.E2E.Tests;

/// <summary>Flujos críticos end-to-end del issue #92: generación/validación de menús, registro de consumo y revalorización.</summary>
/// <remarks>
/// Cada prueba es un escenario independiente con su propio contexto de navegador y su propio
/// <c>storageState</c> temporal de autenticación: no se encadenan los tres casos en una sola sesión. El estado de
/// autenticación se obtiene llamando a la API antes de tocar la UI, y el JWT se guarda en localStorage del
/// cliente. Ni la contraseña ni los JWT/tokens se escriben en consola, repositorio ni artefactos; los
/// <c>storageState</c> temporales se eliminan al terminar cada escenario y no se suben como artefactos.
/// </remarks>
[Collection("E2E")]
[Trait("Category", "E2E")]
public sealed class CriticalFlowsTests : IAsyncLifetime
{
    private const string ClientBase = "http://localhost:5000";
    private const string StorageDir = "test-results/storage";

    private readonly E2eAuth _auth = new();

    public Task InitializeAsync() => _auth.InitializeAsync();

    public async Task DisposeAsync()
    {
        await _auth.DisposeAsync();
        await Task.CompletedTask;
    }

    /// <summary>Contexto autenticado. Sin contraseña usa <c>MENUS_E2E_PASSWORD</c> (actores sembrados);
    /// con contraseña explícita se autentica cualquier cuenta creada durante la prueba.</summary>
    private async Task<IBrowserContext> ContextForAsync(string email, string? password = null)
    {
        Directory.CreateDirectory(StorageDir);
        var storageStatePath = Path.Combine(StorageDir, $"{Guid.NewGuid():N}.json");
        IBrowserContext? context = null;
        if (password is null)
        {
            // Actores sembrados: MENUS_E2E_PASSWORD, sin reintentos.
            context = await _auth.NewAuthenticatedContextAsync(email, storageStatePath);
        }
        else
        {
            // Cuenta creada en la prueba: puede tardar un instante en ser consistente tras el registro.
            // Reintenta el login un par de veces antes de rendirse (no es un sleep ciego: es reintento acotado).
            Exception? ultimo = null;
            for (var intento = 0; intento < 3; intento++)
            {
                try
                {
                    context = await _auth.NewAuthenticatedContextAsync(email, password, storageStatePath);
                    break;
                }
                catch (HttpRequestException ex) when (intento < 2)
                {
                    ultimo = ex;
                    await Task.Delay(1000);
                }
            }
            if (context is null)
            {
                throw ultimo!;
            }
        }
        // El storageState contiene el JWT: solo se crea para cumplir el requisito de "storageState temporal por actor"
        // y se elimina de inmediato; el JWT viaja en localStorage, no en el archivo.
        try { File.Delete(storageStatePath); } catch { }
        return context;
    }

    /// <summary>Carpeta de artefactos de fallo: E2E_ARTIFACTS (la fija run.sh en la raíz del repo) o test-results.</summary>
    private static string ArtifactsDir => Environment.GetEnvironmentVariable("E2E_ARTIFACTS") ?? "test-results";

    /// <summary>Ejecuta el cuerpo de la prueba con tracing; solo conserva trace y captura si falla.</summary>
    private static async Task RunAsync(IBrowserContext context, string testName, Func<Task> body)
    {
        await context.Tracing.StartAsync(new TracingStartOptions { Screenshots = true, Snapshots = true });
        try
        {
            await body();
        }
        catch (Exception ex)
        {
            var dir = Path.Combine(ArtifactsDir, "traces", testName);
            Directory.CreateDirectory(dir);
            await context.Tracing.StopAsync(new TracingStopOptions { Path = Path.Combine(dir, "trace.zip") });
            var page = context.Pages.LastOrDefault();
            if (page is not null)
            {
                await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(dir, "failure.png"), FullPage = true });
                // Los avisos visibles y la URL explican el fallo en el propio log de CI, sin descargar artefactos.
                string avisos;
                try
                {
                    var textos = await page.Locator("[role='alert'], [role='status'], .alert, .text-danger, .validation-message, .invalid-feedback").AllInnerTextsAsync();
                    avisos = textos.Count == 0 ? "(ninguno)" : string.Join(" | ", textos.Select(x => x.Trim()));
                }
                catch
                {
                    avisos = "(no se pudieron leer)";
                }
                throw new InvalidOperationException($"{ex.Message}\nURL: {page.Url}\nAvisos visibles en pantalla: {avisos}", ex);
            }
            throw;
        }
        await context.Tracing.StopAsync(new TracingStopOptions());
    }

    /// <summary>(a) Genera un menú como nutricionista no jefe y lo aprueba una jefa distinta, hasta verlo Final.</summary>
    [Fact]
    public async Task GenerarMenuYQueJefaLoApruebeHastaEstadoFinal()
    {
        await using var ctxJavier = await ContextForAsync("javier.hernandez@menus.demo");
        await using var ctxLaura = await ContextForAsync("laura.mendez@menus.demo");

        await RunAsync(ctxJavier, nameof(GenerarMenuYQueJefaLoApruebeHastaEstadoFinal), async () =>
        {
            var pageJavier = await ctxJavier.NewPageAsync();

            // Captura el id del menú creado desde la respuesta de la aplicación (API), no por fecha ni por posición de tabla.
            var respuestaGeneracion = pageJavier.WaitForResponseAsync(
                resp => resp.Url.Contains("generacion-automatica") && resp.Request.Method == "POST");

            await pageJavier.GotoAsync(ClientBase + "/menus");
            await pageJavier.WaitForURLAsync("**/menus");

            // Formulario automático: dieta, cantidad y proporciones tomadas del catálogo visible.
            await pageJavier.GetByLabel("Dieta").SelectOptionAsync(new[] { new SelectOptionValue { Label = "Normocalórica pediátrica" } });
            await pageJavier.GetByLabel("Cantidad total de alimentos").FillAsync("4");

            // Proporciones que suman 100, por etiqueta de tipo de preparación (texto visible del formulario).
            await pageJavier.GetByLabel("Entrante").FillAsync("25");
            await pageJavier.GetByLabel("Plato fuerte").FillAsync("50");
            await pageJavier.GetByLabel("Postre").FillAsync("25");
            // Al menos un grupo nutricional, por atributo de prueba estable (el nombre del grupo viene del seed de la base).
            await pageJavier.GetByTestId("grupo-nutricional-0").CheckAsync();

            await pageJavier.GetByRole(AriaRole.Button, new() { Name = "Generar menú" }).ClickAsync();

            var respuesta = await respuestaGeneracion;
            var texto = await respuesta.TextAsync();
            using var documento = JsonDocument.Parse(texto);
            var menuId = Guid.Parse(documento.RootElement.GetProperty("id").GetString()!);
            Assert.NotEqual(Guid.Empty, menuId);

            // Espera la confirmación en la UI antes de cambiar de actor.
            await Assertions.Expect(pageJavier.GetByText("Menú generado correctamente.")).ToBeVisibleAsync();

            // Guarda el id para usarlo en la siguiente fase (jefa distinta).
            _menuId = menuId;
        });

        // Nueva sesión como jefa distinta del creador; abre la revisión y aprueba.
        await RunAsync(ctxLaura, nameof(GenerarMenuYQueJefaLoApruebeHastaEstadoFinal), async () =>
        {
            var pageLaura = await ctxLaura.NewPageAsync();
            await pageLaura.GotoAsync(ClientBase + $"/menus/{_menuId}/revision");
            await pageLaura.WaitForURLAsync($"**/menus/{_menuId}/revision");

            await pageLaura.GetByRole(AriaRole.Button, new() { Name = "Aprobar menú" }).ClickAsync();

            await Assertions.Expect(pageLaura.GetByText("El menú fue aprobado.")).ToBeVisibleAsync();
            // Exact: «Aprobado» también está contenido en el aviso «El menú fue aprobado.».
            await Assertions.Expect(pageLaura.GetByText("Aprobado", new() { Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(pageLaura.GetByText("Final", new() { Exact = true }).First).ToBeVisibleAsync();
        });
    }

    private Guid _menuId;

    /// <summary>(b) Registra el consumo de un paciente por ítem en un servicio del menú.</summary>
    [Fact]
    public async Task RegistrarConsumoDePacienteEnServicioDelMenu()
    {
        // Fecha libre: hoy en UTC, el mismo criterio que usa el cliente (Hoy = DateTime.UtcNow). Cada ejecución parte
        // de volúmenes nuevos y la siembra solo trae servicios de octubre de 2026, así que hoy no tiene ningún servicio
        // registrado, está dentro de [aprobación, hoy] y no es futura. La fecha de octubre que había antes ya tenía un
        // servicio sembrado («Ya registraste el consumo del …»).
        var hoy = DateTime.UtcNow;
        var iso = hoy.ToString("yyyy-MM-dd");
        var display = hoy.ToString("dd/MM/yyyy");

        await using var ctx = await ContextForAsync("gabriela.delgado@menus.demo");

        await RunAsync(ctx, nameof(RegistrarConsumoDePacienteEnServicioDelMenu), async () =>
        {
            var page = await ctx.NewPageAsync();

            await page.GotoAsync(ClientBase + "/mi-atencion");
            await page.WaitForURLAsync("**/mi-atencion");

            // Elige un menú final asignado sin servicio para la fecha del run (tarjeta Final con "Registrar consumo").
            await page.GetByRole(AriaRole.Button, new() { Name = "Registrar consumo" }).First.ClickAsync();

            await page.GetByLabel("Día en que te lo sirvieron").FillAsync(iso);

            // Marca al menos un ítem aceptado y otro rechazado (hay dos o más).
            var items = page.GetByRole(AriaRole.Checkbox, new() { NameRegex = new Regex("^Me comí ") });
            var count = await items.CountAsync();
            Assert.True(count >= 2, $"Se esperaban al menos dos ítems, se encontraron {count}.");
            await items.First.CheckAsync();
            await items.Nth(1).UncheckAsync();

            await page.GetByRole(AriaRole.Button, new() { Name = "Guardar consumo" }).ClickAsync();

            await Assertions.Expect(page.GetByText("Consumo registrado.")).ToBeVisibleAsync(new() { Timeout = 20000 });

            // Nueva fila en "Consumo registrado" con la misma fecha y resultado.
            var consumos = page.Locator("section").Filter(new() { HasText = "Consumo registrado" });
            await Assertions.Expect(consumos.GetByText(display)).ToBeVisibleAsync(new() { Timeout = 20000 });
        });
    }

    /// <summary>(c) Solicita una revalorización desde el paciente y la ejecuta el nutricionista designado.</summary>
    [Fact]
    public async Task SolicitarYEjecutarRevalorizacion()
    {
        await using var ctxPaciente = await ContextForAsync("gabriela.delgado@menus.demo");

        await RunAsync(ctxPaciente, nameof(SolicitarYEjecutarRevalorizacion), async () =>
        {
            var pagePaciente = await ctxPaciente.NewPageAsync();

            await pagePaciente.GotoAsync(ClientBase + "/mi-atencion");
            await pagePaciente.WaitForURLAsync("**/mi-atencion");
            await pagePaciente.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await pagePaciente.GetByRole(AriaRole.Heading, new() { Name = "Valoraciones nutricionales" }).WaitForAsync();

            // Cuenta las valoraciones antes, para luego afirmar que aparece una nueva y la original permanece.
            var valoracionesAntes = await pagePaciente.Locator(".patient-assessment").CountAsync();
            _valoracionesAntes = valoracionesAntes;

            // Selecciona una valoración sin revalorización previa.
            await pagePaciente.GetByRole(AriaRole.Button, new() { Name = "Solicitar revalorización" }).First.ClickAsync();

            // Elige explícitamente un nutricionista elegible y confirma.
            await pagePaciente.GetByLabel("Nutricionista que atiende la revalorización")
                .SelectOptionAsync(new[] { new SelectOptionValue { Label = "Ernesto Valdés Rivero" } });
            await pagePaciente.GetByRole(AriaRole.Button, new() { Name = "Confirmar" }).ClickAsync();

            await Assertions.Expect(pagePaciente.GetByText("Revalorización solicitada.")).ToBeVisibleAsync(new() { Timeout = 20000 });
        });

        // Contexto nuevo del nutricionista elegido; registra el resultado localizando la solicitud por paciente/valoración.
        await using var ctxNutri = await ContextForAsync("ernesto.valdes@menus.demo");

        await RunAsync(ctxNutri, nameof(SolicitarYEjecutarRevalorizacion), async () =>
        {
            var pageNutri = await ctxNutri.NewPageAsync();
            await pageNutri.GotoAsync(ClientBase + "/revalorizaciones");
            await pageNutri.WaitForURLAsync("**/revalorizaciones");

            var fila = pageNutri.Locator(".list-row").Filter(new() { HasText = "Gabriela Delgado Gutiérrez" }).First;
            await fila.GetByRole(AriaRole.Button, new() { Name = "Registrar resultado" }).ClickAsync();

            await pageNutri.GetByLabel("Resultado nutricional")
                .SelectOptionAsync(new[] { new SelectOptionValue { Index = 1 } }); // primera opción real, no el placeholder
            await pageNutri.GetByRole(AriaRole.Button, new() { Name = "Guardar resultado" }).ClickAsync();

            await Assertions.Expect(pageNutri.GetByText("Resultado registrado: se creó la nueva valoración.")).ToBeVisibleAsync(new() { Timeout = 20000 });
            await Assertions.Expect(fila).ToBeHiddenAsync(); // la solicitud desaparece de pendientes
        });

        // Vuelve al panel del paciente: existe la valoración nueva y la original permanece.
        await RunAsync(ctxPaciente, nameof(SolicitarYEjecutarRevalorizacion), async () =>
        {
            var pagePaciente = await ctxPaciente.NewPageAsync();
            await pagePaciente.GotoAsync(ClientBase + "/mi-atencion");
            await pagePaciente.WaitForURLAsync("**/mi-atencion");
            await pagePaciente.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await pagePaciente.GetByRole(AriaRole.Heading, new() { Name = "Valoraciones nutricionales" }).WaitForAsync();
            var valoracionesDespues = await pagePaciente.Locator(".patient-assessment").CountAsync();
            Assert.Equal(_valoracionesAntes + 1, valoracionesDespues);
        });
    }

    private int _valoracionesAntes;

    /// <summary>(d) Confecciona un menú a mano como Javier y abre su revisión: origen «Confección manual» y estado «Pendiente».</summary>
    [Fact]
    public async Task ConfeccionarMenuManualQuedaPendienteYSeRevisa()
    {
        Guid menuId = Guid.Empty;

        await using var ctxJavier = await ContextForAsync("javier.hernandez@menus.demo");

        await RunAsync(ctxJavier, nameof(ConfeccionarMenuManualQuedaPendienteYSeRevisa), async () =>
        {
            var page = await ctxJavier.NewPageAsync();
            var respuestaConfeccion = page.WaitForResponseAsync(
                resp => resp.Url.Contains("/api/dietas/") && resp.Url.EndsWith("/menus") && resp.Request.Method == "POST");

            await page.GotoAsync(ClientBase + "/menus");
            await page.WaitForURLAsync("**/menus");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await page.GetByRole(AriaRole.Heading, new() { Name = "Confección manual de menú" }).WaitForAsync();

            // Acota a la tarjeta con encabezado «Confección manual de menú» (ancestro del heading).
            var heading = page.GetByRole(AriaRole.Heading, new() { Name = "Confección manual de menú" });
            var tarjeta = heading.Locator("xpath=ancestor::div[contains(@class,'card')][1]");

            // Espera a que el formulario termine de cargar (_cargando pasa a false): el select de dieta
            // solo existe entonces. SelectOptionAsync reintenta automáticamente hasta su timeout.
            await tarjeta.GetByLabel("Dieta").WaitForAsync(new() { Timeout = 60000 });

            // Dieta autorizada para Javier (coherente con el test de generación existente).
            await tarjeta.GetByLabel("Dieta").SelectOptionAsync(new[] { new SelectOptionValue { Label = "Normocalórica pediátrica" } });

            // Al menos dos ítems mediante roles, dentro de la tarjeta.
            var agregar = tarjeta.GetByRole(AriaRole.Button, new() { Name = "Agregar" });
            await agregar.First.WaitForAsync();
            var count = await agregar.CountAsync();
            Assert.True(count >= 2, $"Se esperaban al menos dos ítems 'Agregar', se encontraron {count}.");
            await agregar.First.ClickAsync();
            await agregar.Nth(1).ClickAsync();

            await tarjeta.GetByRole(AriaRole.Button, new() { Name = "Confeccionar menú" }).ClickAsync();

            var respuesta = await respuestaConfeccion;
            var texto = await respuesta.TextAsync();
            using var documento = JsonDocument.Parse(texto);
            menuId = Guid.Parse(documento.RootElement.GetProperty("id").GetString()!);
            Assert.NotEqual(Guid.Empty, menuId);

            await Assertions.Expect(page.GetByText($"Menú creado correctamente ({menuId}).")).ToBeVisibleAsync();
        });

        // Abre su revisión y afirma origen y estado, sin localizar por fecha ni por fila.
        await using var ctxJavier2 = await ContextForAsync("javier.hernandez@menus.demo");
        await RunAsync(ctxJavier2, nameof(ConfeccionarMenuManualQuedaPendienteYSeRevisa), async () =>
        {
            var page = await ctxJavier2.NewPageAsync();
            await page.GotoAsync(ClientBase + $"/menus/{menuId}/revision");
            await page.WaitForURLAsync($"**/menus/{menuId}/revision");

            await Assertions.Expect(page.GetByText("Pendiente", new() { Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByText("Confección manual", new() { Exact = true })).ToBeVisibleAsync();
        });
    }

    /// <summary>(e) Rechaza un menú pendiente como Laura (jefa distinta) y Javier lo reemplaza por confección manual.</summary>
    [Fact]
    public async Task RechazarMenuYConfeccionarReemplazo()
    {
        Guid idOriginal = Guid.Empty;
        Guid idReemplazo = Guid.Empty;

        // 1. Javier crea un menú pendiente por confección manual y captura su id de la respuesta POST.
        await using var ctxJavier = await ContextForAsync("javier.hernandez@menus.demo");
        await RunAsync(ctxJavier, nameof(RechazarMenuYConfeccionarReemplazo), async () =>
        {
            var page = await ctxJavier.NewPageAsync();
            var respuesta = page.WaitForResponseAsync(
                resp => resp.Url.Contains("/api/dietas/") && resp.Url.EndsWith("/menus") && resp.Request.Method == "POST");

            await page.GotoAsync(ClientBase + "/menus");
            await page.WaitForURLAsync("**/menus");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await page.GetByRole(AriaRole.Heading, new() { Name = "Confección manual de menú" }).WaitForAsync();

            // Acota a la tarjeta con encabezado «Confección manual de menú» (ancestro del heading).
            var heading = page.GetByRole(AriaRole.Heading, new() { Name = "Confección manual de menú" });
            var tarjeta = heading.Locator("xpath=ancestor::div[contains(@class,'card')][1]");

            // Espera a que el formulario termine de cargar (_cargando pasa a false): el select de dieta
            // solo existe entonces. SelectOptionAsync reintenta automáticamente hasta su timeout.
            await tarjeta.GetByLabel("Dieta").WaitForAsync(new() { Timeout = 60000 });

            // Dieta autorizada para Javier (coherente con el test de generación existente).
            await tarjeta.GetByLabel("Dieta").SelectOptionAsync(new[] { new SelectOptionValue { Label = "Normocalórica pediátrica" } });
            await tarjeta.GetByLabel("Dieta").SelectOptionAsync(new[] { new SelectOptionValue { Label = "Normocalórica pediátrica" } });

            var agregar = tarjeta.GetByRole(AriaRole.Button, new() { Name = "Agregar" });
            await agregar.First.WaitForAsync();
            var count = await agregar.CountAsync();
            Assert.True(count >= 2, $"Se esperaban al menos dos ítems 'Agregar', se encontraron {count}.");
            await agregar.First.ClickAsync();
            await agregar.Nth(1).ClickAsync();

            await tarjeta.GetByRole(AriaRole.Button, new() { Name = "Confeccionar menú" }).ClickAsync();

            var texto = await (await respuesta).TextAsync();
            using var documento = JsonDocument.Parse(texto);
            idOriginal = Guid.Parse(documento.RootElement.GetProperty("id").GetString()!);
            Assert.NotEqual(Guid.Empty, idOriginal);
        });

        // 2. Laura (jefa distinta al creador) lo rechaza desde la revisión del menú.
        await using var ctxLaura = await ContextForAsync("laura.mendez@menus.demo");
        await RunAsync(ctxLaura, nameof(RechazarMenuYConfeccionarReemplazo), async () =>
        {
            var page = await ctxLaura.NewPageAsync();
            await page.GotoAsync(ClientBase + $"/menus/{idOriginal}/revision");
            await page.WaitForURLAsync($"**/menus/{idOriginal}/revision");

            await page.GetByRole(AriaRole.Button, new() { Name = "Rechazar menú" }).ClickAsync();
            await Assertions.Expect(page.GetByText("El menú fue rechazado.")).ToBeVisibleAsync();
        });

        // 3. Javier vuelve desde la revisión rechazada por «Confeccionar reemplazo» y confecciona el manual con origen precargado.
        await using var ctxJavier2 = await ContextForAsync("javier.hernandez@menus.demo");
        await RunAsync(ctxJavier2, nameof(RechazarMenuYConfeccionarReemplazo), async () =>
        {
            var page = await ctxJavier2.NewPageAsync();
            await page.GotoAsync(ClientBase + $"/menus/{idOriginal}/revision");
            await page.WaitForURLAsync($"**/menus/{idOriginal}/revision");

            await page.GetByRole(AriaRole.Link, new() { Name = "Confeccionar reemplazo" }).ClickAsync();
            await page.WaitForURLAsync("**/menus");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await page.GetByRole(AriaRole.Heading, new() { Name = "Confección manual de menú" }).WaitForAsync();

            // Acota a la tarjeta con encabezado «Confección manual de menú» (ancestro del heading).
            var heading = page.GetByRole(AriaRole.Heading, new() { Name = "Confección manual de menú" });
            var tarjeta = heading.Locator("xpath=ancestor::div[contains(@class,'card')][1]");

            // Espera a que el formulario termine de cargar (_cargando pasa a false): el select de dieta
            // solo existe entonces. SelectOptionAsync reintenta automáticamente hasta su timeout.
            await tarjeta.GetByLabel("Dieta").WaitForAsync(new() { Timeout = 60000 });

            // El origen viene precargado: el select de reemplazo no está vacío.
            var origen = tarjeta.Locator("#origen");
            var valorOrigen = await origen.EvaluateAsync<string>("el => el.value");
            Assert.False(string.IsNullOrEmpty(valorOrigen), "El menú rechazado no quedó precargado como origen.");

            await tarjeta.GetByLabel("Dieta").SelectOptionAsync(new[] { new SelectOptionValue { Label = "Normocalórica pediátrica" } });

            var respuesta = page.WaitForResponseAsync(
                resp => resp.Url.Contains("/api/dietas/") && resp.Url.EndsWith("/menus") && resp.Request.Method == "POST");

            var agregar = tarjeta.GetByRole(AriaRole.Button, new() { Name = "Agregar" });
            await agregar.First.WaitForAsync();
            var count = await agregar.CountAsync();
            Assert.True(count >= 2, $"Se esperaban al menos dos ítems 'Agregar', se encontraron {count}.");
            await agregar.First.ClickAsync();
            await agregar.Nth(1).ClickAsync();

            await tarjeta.GetByRole(AriaRole.Button, new() { Name = "Confeccionar menú" }).ClickAsync();

            var texto = await (await respuesta).TextAsync();
            using var documento = JsonDocument.Parse(texto);
            idReemplazo = Guid.Parse(documento.RootElement.GetProperty("id").GetString()!);
            Assert.NotEqual(Guid.Empty, idReemplazo);
            Assert.NotEqual(idOriginal, idReemplazo);
        });

        // En la revisión del original aparece reemplazado.
        await using var ctxRevisaOriginal = await ContextForAsync("javier.hernandez@menus.demo");
        await RunAsync(ctxRevisaOriginal, nameof(RechazarMenuYConfeccionarReemplazo), async () =>
        {
            var page = await ctxRevisaOriginal.NewPageAsync();
            await page.GotoAsync(ClientBase + $"/menus/{idOriginal}/revision");
            await page.WaitForURLAsync($"**/menus/{idOriginal}/revision");

            await Assertions.Expect(page.GetByText("Reemplazado por el menú del")).ToBeVisibleAsync();
        });

        // En la revisión del nuevo, es de confección manual.
        await using var ctxRevisaNuevo = await ContextForAsync("javier.hernandez@menus.demo");
        await RunAsync(ctxRevisaNuevo, nameof(RechazarMenuYConfeccionarReemplazo), async () =>
        {
            var page = await ctxRevisaNuevo.NewPageAsync();
            await page.GotoAsync(ClientBase + $"/menus/{idReemplazo}/revision");
            await page.WaitForURLAsync($"**/menus/{idReemplazo}/revision");

            await Assertions.Expect(page.GetByText("Confección manual", new() { Exact = true })).ToBeVisibleAsync();
        });
    }

    /// <summary>(f) El Admin da de alta un nutricionista y éste inicia sesión con su contraseña.</summary>
    [Fact]
    public async Task AdminDaDeAltaNutricionistaYEsteIniciaSesion()
    {
        var correo = $"nutri.e2e.{Guid.NewGuid().ToString("N")}@menus.demo";
        var nombre = $"Nutricionista E2E {Guid.NewGuid().ToString("N")[..8]}";
        var contrasena = "TempClave123!";

        // 1. Admin da de alta el nutricionista y afirma la navegación al detalle.
        await using var ctxAdmin = await ContextForAsync("admin@menus.demo");
        await RunAsync(ctxAdmin, nameof(AdminDaDeAltaNutricionistaYEsteIniciaSesion), async () =>
        {
            var page = await ctxAdmin.NewPageAsync();
            await page.GotoAsync(ClientBase + "/admin/nutricionistas/nuevo");
            await page.WaitForURLAsync("**/admin/nutricionistas/nuevo");

            await page.GetByLabel("Nombre").FillAsync(nombre);
            await page.GetByLabel("Correo electrónico").FillAsync(correo);
            await page.GetByLabel("Contraseña inicial").FillAsync(contrasena);

            // Especialidad visible: la primera opción real del select (el índice 0 es el placeholder).
            await page.GetByLabel("Especialidad").SelectOptionAsync(new[] { new SelectOptionValue { Index = 1 } });

            await page.GetByRole(AriaRole.Button, new() { Name = "Crear nutricionista" }).ClickAsync();

            await page.WaitForURLAsync("**/admin/nutricionistas/*");
        });

        // 2. Autentica esa cuenta con un contexto nuevo y su contraseña, y abre una página de nutricionista.
        await using var ctxNuevo = await ContextForAsync(correo, contrasena);
        await RunAsync(ctxNuevo, nameof(AdminDaDeAltaNutricionistaYEsteIniciaSesion), async () =>
        {
            var page = await ctxNuevo.NewPageAsync();
            await page.GotoAsync(ClientBase + "/menus");
            await page.WaitForURLAsync("**/menus");

            // Página autorizada para Nutricionista: carga sin redirigir a login ni mostrar acceso denegado.
            await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Generación de menús" })).ToBeVisibleAsync();
        });
    }
}
