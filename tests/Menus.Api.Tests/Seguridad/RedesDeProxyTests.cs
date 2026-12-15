using System.Net;
using System.Net.Http.Json;
using Menus.Api.Tests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Menus.Api.Tests.Seguridad;

/// <summary>
/// Configuración de las redes de proxy (#294): una red válida se acepta al arrancar y una inválida detiene la API.
/// </summary>
public sealed class RedesDeProxyTests
{
    [Fact]
    public void Una_red_de_proxy_valida_se_acepta_al_arrancar()
    {
        using var api = ApiEnMemoria.Crear(ajustes: [("Seguridad:RedesDeProxy:0", "172.28.0.0/24")]);

        using var cliente = api.CreateClient();

        Assert.NotNull(cliente);
    }

    [Fact]
    public void Una_red_de_proxy_invalida_detiene_el_arranque()
    {
        using var api = ApiEnMemoria.Crear(ajustes: [("Seguridad:RedesDeProxy:0", "no-es-una-red")]);

        var error = Assert.ThrowsAny<Exception>(() => api.CreateClient());

        Assert.Contains("Seguridad:RedesDeProxy", error.ToString());
    }

    [Fact]
    public void Dos_saltos_de_proxy_se_aceptan_al_arrancar()
    {
        using var api = ApiEnMemoria.Crear(ajustes: [("Seguridad:SaltosDeProxy", "2")]);

        using var cliente = api.CreateClient();

        Assert.NotNull(cliente);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void Un_numero_de_saltos_menor_que_uno_detiene_el_arranque(string saltos)
    {
        using var api = ApiEnMemoria.Crear(ajustes: [("Seguridad:SaltosDeProxy", saltos)]);

        var error = Assert.ThrowsAny<Exception>(() => api.CreateClient());

        Assert.Contains("Seguridad:SaltosDeProxy", error.ToString());
    }

    // Con Caddy delante de nginx, X-Forwarded-For llega como "cliente, Caddy": el límite de peticiones solo distingue
    // a los clientes si la API cuenta ambos saltos.
    // Caddy y nginx viven en la red de Docker (PROXY_SUBNET): ambos saltos deben ser proxies de confianza.
    private static readonly (string Clave, string Valor) RedDeDocker = ("Seguridad:RedesDeProxy:0", "172.28.0.0/24");

    // El servidor de pruebas no tiene dirección remota; se fija el bucle local, que la API siempre acepta como proxy.
    private static WebApplicationFactory<Program> ApiConProxyLocal(params (string Clave, string Valor)[] ajustes)
        => ApiEnMemoria.Crear(ajustes: ajustes).WithWebHostBuilder(
            b => b.ConfigureServices(s => s.AddTransient<IStartupFilter, ProxyLocal>()));

    private sealed class ProxyLocal : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> siguiente)
            => app =>
            {
                app.Use((contexto, next) =>
                {
                    contexto.Connection.RemoteIpAddress = IPAddress.Loopback;
                    return next(contexto);
                });
                siguiente(app);
            };
    }

    private static async Task<HttpStatusCode> LoginDesde(HttpClient cliente, string cadena)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "", password = "" }),
        };
        peticion.Headers.Add("X-Forwarded-For", cadena);

        using var respuesta = await cliente.SendAsync(peticion);

        return respuesta.StatusCode;
    }

    [Fact]
    public async Task Con_dos_saltos_dos_clientes_detras_del_mismo_proxy_tienen_cupos_distintos()
    {
        await using var api = ApiConProxyLocal(("Seguridad:SaltosDeProxy", "2"), ("RateLimiting:PermitLimit", "1"), RedDeDocker);
        using var cliente = api.CreateClient();

        var primeroUno = await LoginDesde(cliente, "203.0.113.1, 172.28.0.5");
        var primeroDos = await LoginDesde(cliente, "203.0.113.2, 172.28.0.5");
        var segundoUno = await LoginDesde(cliente, "203.0.113.1, 172.28.0.5");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, primeroUno);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, primeroDos);
        Assert.Equal(HttpStatusCode.TooManyRequests, segundoUno);
    }

    [Fact]
    public async Task Con_un_solo_salto_los_clientes_detras_de_Caddy_compartirian_cupo()
    {
        await using var api = ApiConProxyLocal(("RateLimiting:PermitLimit", "1"), RedDeDocker);
        using var cliente = api.CreateClient();

        var primeroUno = await LoginDesde(cliente, "203.0.113.1, 172.28.0.5");
        var primeroDos = await LoginDesde(cliente, "203.0.113.2, 172.28.0.5");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, primeroUno);
        Assert.Equal(HttpStatusCode.TooManyRequests, primeroDos);
    }
}
