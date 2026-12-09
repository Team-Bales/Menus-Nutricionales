using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;

namespace Menus.E2E.Tests;

/// <summary>Autentica los roles contra la API y prepara contextos de navegador con el JWT en localStorage.</summary>
/// <remarks>
/// El inicio de sesión se hace por API (POST /api/auth/login) antes de tocar la UI. El JWT se guarda en
/// localStorage bajo la clave que usa el cliente (<c>menus-nutricionales.token</c>) y se persiste en un
/// <c>storageState</c> temporal por actor. Ni la contraseña ni los JWT/tokens se escriben nunca en consola,
/// repositorio ni artefactos: la contraseña es la credencial pública del entorno de demostración
/// (documentada en scripts/datos-ejemplo/README.md) y la clave JWT se genera por ejecución en el .env temporal.
/// </remarks>
public sealed class E2eAuth : IAsyncLifetime, IDisposable
{
    private const string ApiBase = "http://127.0.0.1:8080";
    private const string ClientBase = "http://localhost:5000";
    private const string TokenKey = "menus-nutricionales.token";
    private const string DemoPasswordEnv = "MENUS_E2E_PASSWORD"; // contraseña del entorno de prueba; nunca se graba en el repositorio

    private readonly HttpClient _http = new() { BaseAddress = new Uri(ApiBase) };
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    private string DemoPassword =>
        Environment.GetEnvironmentVariable(DemoPasswordEnv)
        ?? throw new InvalidOperationException(
            $"Falta la variable de entorno {DemoPasswordEnv} con la contraseña del usuario de prueba.");

    public IBrowser Browser => _browser!;

    public async Task InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    public async Task DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.CloseAsync();
            _browser = null;
        }
        _playwright?.Dispose();
        _http.Dispose();
    }

    public void Dispose()
    {
        _http.Dispose();
    }

    /// <summary>Inicia sesión por API con la contraseña del entorno de prueba y devuelve el JWT.</summary>
    public async Task<string> LoginAsync(string email)
    {
        return await LoginAsync(email, DemoPassword);
    }

    /// <summary>Inicia sesión por API con una contraseña dada y devuelve el JWT.</summary>
    /// <param name="email">Correo del actor.</param>
    /// <param name="password">Contraseña de la cuenta. Nunca se imprime ni se almacena.</param>
    public async Task<string> LoginAsync(string email, string password)
    {
        using var content = JsonContent.Create(new { email, password });
        using var response = await _http.PostAsync("/api/auth/login", content);
        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("token").GetString()!
            ?? throw new InvalidOperationException("La API no devolvió token.");
    }

    /// <summary>Crea un contexto de navegador ya autenticado como <paramref name="email"/>.</summary>
    /// <param name="email">Correo del actor.</param>
    /// <param name="storageStatePath">Ruta donde se guarda el storageState temporal del actor.</param>
    public async Task<IBrowserContext> NewAuthenticatedContextAsync(string email, string storageStatePath)
    {
        return await NewAuthenticatedContextAsync(email, DemoPassword, storageStatePath);
    }

    /// <summary>Crea un contexto de navegador ya autenticado como <paramref name="email"/> con una contraseña explícita.</summary>
    /// <param name="email">Correo del actor.</param>
    /// <param name="password">Contraseña de la cuenta. Nunca se imprime ni se almacena.</param>
    /// <param name="storageStatePath">Ruta donde se guarda el storageState temporal del actor.</param>
    public async Task<IBrowserContext> NewAuthenticatedContextAsync(string email, string password, string storageStatePath)
    {
        if (_browser is null)
        {
            throw new InvalidOperationException("El navegador no está iniciado.");
        }

        var token = await LoginAsync(email, password);
        var context = await _browser.NewContextAsync();

        try
        {
            var page = await context.NewPageAsync();
            await page.GotoAsync(ClientBase);
            // El JWT se escribe en localStorage del origen del cliente, así viaja en cada petición /api/.
            await page.EvaluateAsync($"localStorage.setItem('{TokenKey}', {JsonSerializer.Serialize(token)})");
            await context.StorageStateAsync(new BrowserContextStorageStateOptions { Path = storageStatePath });
            await page.CloseAsync();
        }
        catch
        {
            await context.CloseAsync();
            throw;
        }

        return context;
    }
}
