using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Playwright;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Menus.E2E.Tests;

/// <summary>Flujos críticos end-to-end del issue #530: confección manual de menú, rechazo y reemplazo, y alta de nutricionista con login.</summary>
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
    private const string DietaJavier = "Normocalórica pediátrica";

    private readonly E2eAuth _auth = new();

    public Task InitializeAsync() => _auth.InitializeAsync();

    public async Task DisposeAsync()
    {
        await _auth.DisposeAsync();
        await Task.CompletedTask;
    }

    /// <summary>
    /// Contexto autenticado. Sin contraseña usa <c>MENUS_E2E_PASSWORD</c> (actores sembrados); con contraseña
    /// explícita se autentica cualquier cuenta creada durante la prueba. Un único login: un 401 falla
    /// inmediatamente, sin reintentos.
    /// </summary>
    private async Task<IBrowserContext> ContextForAsync(string email, string? password = null)
    {
        Directory.CreateDirectory(StorageDir);
        var storageStatePath = Path.Combine(StorageDir, $"{Guid.NewGuid():N}.json");
        IBrowserContext context;
        if (password is null)
        {
            // Actor sembrado: MENUS_E2E_PASSWORD.
            context = await _auth.NewAuthenticatedContextAsync(email, storageStatePath);
        }
        else
        {
            // Cuenta creada en la prueba: su contraseña generada en memoria.
            context = await _auth.NewAuthenticatedContextAsync(email, password, storageStatePath);
        }
        // El storageState contiene el JWT: solo se crea para cumplir el requisito de "storageState temporal por actor"
        // y se elimina de inmediato; el JWT viaja en localStorage, no en el archivo.
        try { File.Delete(storageStatePath); } catch { }
        return context;
    }

    /// <summary>Contraseña única generada en memoria para la ejecución: mayúscula, minúscula, dígito y carácter especial.
    /// No se imprime ni se persiste; solo se usa en el registro y en el login posterior.</summary>
    private static string GenerarContrasenaEnMemoria()
    {
        const string alfanumerico = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        static char Elegir(string alfabet) => alfabet[RandomNumberGenerator.GetInt32(0, alfabet.Length)];

        var sb = new StringBuilder();
        // Garantiza al menos un carácter de cada clase exigida.
        sb.Append(Elegir("ABCDEFGHIJKLMNOPQRSTUVWXYZ")); // mayúscula
        sb.Append(Elegir("abcdefghijklmnopqrstuvwxyz")); // minúscula
        sb.Append(Elegir("0123456789"));                  // dígito
        for (var i = 0; i < 8; i++) sb.Append(Elegir(alfanumerico));
        sb.Append('!'); // carácter especial

        // Mezcla para que los caracteres exigidos no queden siempre al principio.
        var chars = sb.ToString().ToCharArray();
        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(0, i + 1);
            (chars[j], chars[i]) = (chars[i], chars[j]);
        }
        return new string(chars);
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

    /// <summary>
    /// Confecciona un menú manual desde la página /menus y devuelve su id, capturado de la respuesta POST de confección.
    /// Espera el formulario, localiza la tarjeta pese al <c>id="dieta"</c> duplicado, selecciona la dieta, agrega al
    /// menos dos ítems y envía. Cuando <paramref name="comprobarOrigenPrecargado"/> es true, afirma que el origen viene
    /// precargado (caso de reemplazo) sin mezclar aserciones propias de cada test (estado, reemplazo, etc.).
    /// </summary>
    private static async Task<Guid> ConfeccionarMenuManualAsync(
        IPage page,
        string dieta = DietaJavier,
        bool comprobarOrigenPrecargado = false)
    {
        // Espera a que el formulario de confección manual termine de cargar.
        await page.GetByRole(AriaRole.Heading, new() { Name = "Confección manual de menú" }).WaitForAsync();

        // Hay dos select con id="dieta" (generación y confección manual, que comparte el id). El segundo,
        // dentro de la tarjeta de confección, es el de este formulario.
        var selectDieta = page.Locator("select#dieta");
        await Assertions.Expect(selectDieta).ToHaveCountAsync(2, new() { Timeout = 60000 });
        var dietaSelect = selectDieta.Nth(1);
        var tarjeta = dietaSelect.Locator("xpath=ancestor::div[contains(@class,'card')][1]");

        // Caso de reemplazo: el menú rechazado quedó precargado como origen.
        if (comprobarOrigenPrecargado)
        {
            var origen = tarjeta.Locator("#origen");
            var valorOrigen = await origen.EvaluateAsync<string>("el => el.value");
            Assert.False(string.IsNullOrEmpty(valorOrigen), "El menú rechazado no quedó precargado como origen.");
        }

        await dietaSelect.SelectOptionAsync(new[] { new SelectOptionValue { Label = dieta } });

        // Captura la respuesta POST de confección antes de enviar.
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
        var id = Guid.Parse(documento.RootElement.GetProperty("id").GetString()!);
        Assert.NotEqual(Guid.Empty, id);
        return id;
    }

    /// <summary>(1) Confección manual pendiente: Javier confecciona un menú a mano y abre su revisión, origen «Confección manual» y estado «Pendiente».</summary>
    [Fact]
    public async Task ConfeccionarMenuManualQuedaPendienteYSeRevisa()
    {
        Guid menuId = Guid.Empty;

        await using var ctxJavier = await ContextForAsync("javier.hernandez@menus.demo");
        await RunAsync(ctxJavier, nameof(ConfeccionarMenuManualQuedaPendienteYSeRevisa), async () =>
        {
            var page = await ctxJavier.NewPageAsync();
            await page.GotoAsync(ClientBase + "/menus");
            await page.WaitForURLAsync("**/menus");

            menuId = await ConfeccionarMenuManualAsync(page);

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

    /// <summary>(2) Rechazo por Laura y reemplazo por Javier: Laura rechaza el menú pendiente de Javier y éste lo reemplaza por confección manual con origen precargado.</summary>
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
            await page.GotoAsync(ClientBase + "/menus");
            await page.WaitForURLAsync("**/menus");
            idOriginal = await ConfeccionarMenuManualAsync(page);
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
            await page.WaitForURLAsync("**/menus*");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

            idReemplazo = await ConfeccionarMenuManualAsync(page, comprobarOrigenPrecargado: true);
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

    /// <summary>(3) Alta por Admin seguida de login real del nutricionista nuevo: el Admin da de alta un nutricionista y éste inicia sesión con su contraseña.</summary>
    [Fact]
    public async Task AdminDaDeAltaNutricionistaYEsteIniciaSesion()
    {
        var correo = $"nutri.e2e.{Guid.NewGuid().ToString("N")}@menus.demo";
        var nombre = $"Nutricionista E2E {Guid.NewGuid().ToString("N")[..8]}";
        // Contraseña única generada en memoria: nunca se imprime ni se persiste.
        var contrasena = GenerarContrasenaEnMemoria();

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

            // El nutricionista y su usuario de login se confirman en la misma transacción;
            // espera a que el detalle del recién creado sea visible (consistencia de lectura
            // tras escritura, sin Task.Delay y sin reintentar el login).
            var idCreado = page.Url.Split("/", StringSplitOptions.RemoveEmptyEntries).Last();
            var paginaAdmin = await ctxAdmin.NewPageAsync();
            await paginaAdmin.GotoAsync(ClientBase + $"/admin/nutricionistas/{idCreado}");
            await paginaAdmin.WaitForURLAsync($"**/admin/nutricionistas/{idCreado}");
            await paginaAdmin.CloseAsync();
        });

        // 2. Autentica esa cuenta con un contexto nuevo y su contraseña (único login, 401 falla inmediatamente),
        // y abre una página autorizada para Nutricionista.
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
