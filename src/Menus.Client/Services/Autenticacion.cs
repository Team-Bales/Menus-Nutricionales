using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;

namespace Menus.Client.Services;

/// <summary>Contrato HTTP de la autenticación del cliente.</summary>
public interface IAutenticacionApi
{
    /// <summary>Inicia sesión y devuelve el token emitido por la API.</summary>
    Task<ResultadoLogin> IniciarSesionAsync(CredencialesLogin credenciales, CancellationToken ct = default);

    /// <summary>Obtiene el perfil básico del usuario autenticado.</summary>
    Task<PerfilUsuario> ObtenerPerfilAsync(CancellationToken ct = default);
}

/// <summary>Adaptador HTTP de los endpoints de autenticación.</summary>
public sealed class AutenticacionApi(HttpClient http) : IAutenticacionApi
{
    /// <inheritdoc/>
    public async Task<ResultadoLogin> IniciarSesionAsync(CredencialesLogin credenciales, CancellationToken ct = default)
    {
        using var response = await http.PostAsJsonAsync("api/auth/login", credenciales, ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<ResultadoLogin>(cancellationToken: ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }

    /// <inheritdoc/>
    public async Task<PerfilUsuario> ObtenerPerfilAsync(CancellationToken ct = default)
    {
        using var response = await http.GetAsync("api/auth/perfil", ct);
        await RespuestasDeApi.LanzarSiErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<PerfilUsuario>(cancellationToken: ct)
            ?? throw new ApiException(response.StatusCode, "La API devolvió una respuesta vacía.");
    }
}

/// <summary>Credenciales que envía la pantalla de inicio de sesión.</summary>
public sealed class CredencialesLogin
{
    /// <summary>Correo electrónico del usuario.</summary>
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "Introduce un correo válido.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>Contraseña del usuario.</summary>
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Resultado de un inicio de sesión exitoso.</summary>
/// <remarks>
/// La API también devuelve <c>expira</c> y <c>rol</c>, pero el cliente no los necesita: los dos
/// salen del propio token (claims <c>exp</c> y <c>role</c>), que es la única fuente de verdad.
/// </remarks>
/// <param name="Token">JWT emitido por la API.</param>
public sealed record ResultadoLogin(string Token);

/// <summary>Información de perfil disponible en el contrato actual de la API.</summary>
public sealed record PerfilUsuario(string Email, string Rol, Guid? EntidadId);

/// <summary>Persistencia del token de sesión del navegador.</summary>
public interface IAlmacenDeSesion
{
    /// <summary>Obtiene el token almacenado, si existe.</summary>
    ValueTask<string?> ObtenerTokenAsync();

    /// <summary>Guarda el token de sesión.</summary>
    ValueTask GuardarTokenAsync(string token);

    /// <summary>Elimina el token de sesión.</summary>
    ValueTask EliminarTokenAsync();
}

/// <summary>
/// Almacena el JWT en <c>localStorage</c> y lo mantiene en memoria para no pasar por la
/// interop de JavaScript en cada petición.
/// </summary>
/// <remarks>
/// <c>localStorage</c> mantiene la sesión al recargar o abrir otra pestaña, a cambio de que un
/// script inyectado (XSS) pueda leer el token. Se acepta para este proyecto; ver ADR-016.
/// </remarks>
public sealed class AlmacenDeSesion(IJSRuntime javascript) : IAlmacenDeSesion
{
    private const string ClaveDelToken = "menus-nutricionales.token";
    private string? _token;
    private bool _cargado;

    /// <inheritdoc/>
    public async ValueTask<string?> ObtenerTokenAsync()
    {
        if (!_cargado)
        {
            _token = await javascript.InvokeAsync<string?>("localStorage.getItem", ClaveDelToken);
            _cargado = true;
        }

        return _token;
    }

    /// <inheritdoc/>
    public async ValueTask GuardarTokenAsync(string token)
    {
        await javascript.InvokeVoidAsync("localStorage.setItem", ClaveDelToken, token);
        _token = token;
        _cargado = true;
    }

    /// <inheritdoc/>
    public async ValueTask EliminarTokenAsync()
    {
        await javascript.InvokeVoidAsync("localStorage.removeItem", ClaveDelToken);
        _token = null;
        _cargado = true;
    }
}

/// <summary>Operaciones de sesión que usan las páginas y el menú.</summary>
public interface ISesionAutenticada
{
    /// <summary>Guarda el token y publica el usuario autenticado.</summary>
    Task IniciarSesionAsync(string token);

    /// <summary>Elimina el token y publica el estado anónimo.</summary>
    Task CerrarSesionAsync();

    /// <summary>
    /// Elimina el token, publica el estado anónimo y recuerda que la sesión terminó porque el token caducó o la
    /// API lo rechazó, para que el login lo avise (#483).
    /// </summary>
    Task CerrarSesionPorCaducidadAsync();

    /// <summary>
    /// Si la sesión terminó por caducidad desde la última vez que se preguntó. Lo olvida al responder, y también
    /// al iniciar o cerrar sesión, para que un cierre normal no muestre el aviso.
    /// </summary>
    bool TomarAvisoDeCaducidad();
}

/// <summary>Expone el JWT almacenado como estado de autenticación de Blazor.</summary>
public sealed class ProveedorDeEstadoDeAutenticacion(IAlmacenDeSesion almacen) : AuthenticationStateProvider, ISesionAutenticada
{
    private static readonly AuthenticationState Anonimo = new(new ClaimsPrincipal(new ClaimsIdentity()));
    private bool _avisoDeCaducidad;

    /// <inheritdoc/>
    /// <remarks>
    /// Un token caducado o mal formado cierra la sesión por caducidad: se borra del almacén, se publica el estado
    /// anónimo y se recuerda el aviso. Sin publicarlo, el enrutador seguía con el usuario autenticado que tenía
    /// guardado y la página que leyó la sesión no llevaba al login (#483). Lo llama también el enrutador en cada
    /// navegación (App.razor).
    /// </remarks>
    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await almacen.ObtenerTokenAsync();
        var claims = TokenJwt.LeerClaimsVigentes(token);
        if (claims is null)
        {
            if (token is not null)
            {
                await CerrarSesionPorCaducidadAsync();
            }

            return Anonimo;
        }

        return Autenticado(claims);
    }

    /// <summary>Guarda el token y publica el usuario autenticado.</summary>
    public async Task IniciarSesionAsync(string token)
    {
        _avisoDeCaducidad = false;
        await almacen.GuardarTokenAsync(token);
        var claims = TokenJwt.LeerClaimsVigentes(token);
        NotifyAuthenticationStateChanged(Task.FromResult(claims is null ? Anonimo : Autenticado(claims)));
    }

    /// <summary>Elimina el token y publica el estado anónimo.</summary>
    public Task CerrarSesionAsync() => CerrarAsync(porCaducidad: false);

    /// <inheritdoc/>
    public Task CerrarSesionPorCaducidadAsync() => CerrarAsync(porCaducidad: true);

    /// <inheritdoc/>
    public bool TomarAvisoDeCaducidad()
    {
        var aviso = _avisoDeCaducidad;
        _avisoDeCaducidad = false;
        return aviso;
    }

    private async Task CerrarAsync(bool porCaducidad)
    {
        _avisoDeCaducidad = porCaducidad;
        await almacen.EliminarTokenAsync();
        NotifyAuthenticationStateChanged(Task.FromResult(Anonimo));
    }

    private static AuthenticationState Autenticado(IEnumerable<Claim> claims)
        => new(new ClaimsPrincipal(new ClaimsIdentity(claims, "jwt", "name", "role")));
}

/// <summary>
/// Agrega el JWT vigente a cada llamada saliente de la API y cierra la sesión si el token guardado
/// caducó o si la API lo rechaza con 401 (ADR-016).
/// </summary>
/// <remarks>
/// Recibe sus dependencias en el constructor en vez de pedirlas al contenedor: así se ve qué necesita y el
/// contenedor no actúa como localizador de servicios (#528). El proveedor de estado solo depende de
/// <see cref="IAlmacenDeSesion"/>, así que no hay dependencia circular con el <see cref="HttpClient"/>.
/// </remarks>
/// <param name="almacen">De donde sale el JWT que se agrega a cada petición.</param>
/// <param name="sesion">Sesión que se cierra cuando el token caduca o la API responde 401.</param>
/// <param name="navegacion">Navegación con la que se lleva al login.</param>
public sealed class AutorizacionHandler(
    IAlmacenDeSesion almacen,
    ISesionAutenticada sesion,
    NavigationManager navegacion) : DelegatingHandler
{
    /// <summary>
    /// <c>detail</c> del 401 que se responde sin llamar a la API cuando el token caducó: lo muestra la página
    /// que hizo la llamada mientras se va al login.
    /// </summary>
    public const string MensajeSesionCaducada = "Tu sesión caducó. Vuelve a iniciar sesión para continuar.";

    private const string RutaDeLogin = "/api/auth/login";

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await almacen.ObtenerTokenAsync();
        if (string.IsNullOrWhiteSpace(token))
        {
            // Sin sesión: un 401 es, por ejemplo, el de unas credenciales incorrectas en el login, y eso
            // lo muestra la propia pantalla.
            return await base.SendAsync(request, cancellationToken);
        }

        if (TokenJwt.LeerClaimsVigentes(token) is null)
        {
            // Caducado o mal formado: se borra y no se manda. Si no es el propio login, la sesión terminó
            // (#424): sin cerrarla, la UI seguiría mostrándola y cada llamada fallaría con 401.
            await almacen.EliminarTokenAsync();
            if (EsElLogin(request))
            {
                return await base.SendAsync(request, cancellationToken);
            }

            await CerrarLaSesionAsync();
            return new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                RequestMessage = request,
                Content = JsonContent.Create(new { title = "Sesión caducada", status = 401, detail = MensajeSesionCaducada }),
            };
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            await CerrarLaSesionAsync();
        }

        return response;
    }

    /// <summary>
    /// Cierra la sesión y lleva al login, que avisa de la caducidad y vuelve a la página actual. Reemplaza la página
    /// en el historial, como <c>RedirigirALogin</c>, para que «atrás» no vuelva a ella. Si ya se está
    /// en el login no navega: con varias peticiones en paralelo, la primera ya llevó allí con el <c>returnUrl</c>,
    /// y las siguientes lo pisarían con un login sin él.
    /// </summary>
    private async Task CerrarLaSesionAsync()
    {
        // Por caducidad: si RedirigirALogin llega antes al login que este handler, también lo avisa (#483).
        await sesion.CerrarSesionPorCaducidadAsync();
        if (!RutasDeSesion.EstaEnElLogin(navegacion))
        {
            navegacion.NavigateTo(RutasDeSesion.LoginVolviendoAqui(navegacion, sesionCaducada: true), replace: true);
        }
    }

    // HttpClient ya resolvió la dirección contra su BaseAddress antes de llegar a los handlers.
    private static bool EsElLogin(HttpRequestMessage request)
        => request.RequestUri!.AbsolutePath.EndsWith(RutaDeLogin, StringComparison.OrdinalIgnoreCase);
}
