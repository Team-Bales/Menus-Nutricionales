using System.Net;
using System.Threading;
using Menus.Domain.Abstractions;
using Menus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;

namespace Menus.Api.Tests.Health;

/// <summary>
/// Pruebas del endpoint anónimo <c>GET /api/health</c> en los cinco estados mínimos:
/// todo disponible, Mongo caído, Redis caído, PostgreSQL caído y migración pendiente;
/// más caso de dependencia bloqueada hasta cancelación y prueba de que el cuerpo nunca
/// contiene credenciales, cadenas de conexión, nombres internos ni mensajes de excepción.
/// </summary>
[Collection("Postgres de salud")]
public sealed class HealthEndpointTests : IAsyncLifetime
{
    private const string Ruta = "/api/health";
    private readonly PostgresSaludFixture _fixture;

    public HealthEndpointTests(PostgresSaludFixture fixture) => _fixture = fixture;

    public Task InitializeAsync() => Task.CompletedTask;
    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Crea una fábrica con la API entera y PostgreSQL real.</summary>
    private static WebApplicationFactory<Program> CrearFabrica(
        string cadenaPostgres,
        Action<IServiceCollection>? configura = null,
        bool sinMongo = false,
        bool sinRedis = false)
        => new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.UseSetting("ConnectionStrings:Postgres", cadenaPostgres);
                if (sinMongo)
                {
                    builder.UseSetting("ConnectionStrings:Mongo", string.Empty);
                }

                if (sinRedis)
                {
                    builder.UseSetting("ConnectionStrings:Redis", string.Empty);
                }

                builder.UseSetting("Jwt:Key", "clave-de-prueba-de-al-menos-treinta-y-dos-bytes");
                builder.UseSetting("Jwt:Issuer", "pruebas");
                builder.UseSetting("Jwt:Audience", "pruebas-api");
                builder.ConfigureServices(services => configura?.Invoke(services));
            });

    /// <summary>Registra los fakes de Mongo y Redis (contrato HTTP del health check) como sanos.</summary>
    private static void PingSanos(IServiceCollection servicios)
    {
        var mongo = new Mock<IMongoPing>();
        mongo.Setup(m => m.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        servicios.AddSingleton<IMongoPing>(mongo.Object);

        var redis = new Mock<IRedisPing>();
        redis.Setup(m => m.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        servicios.AddSingleton<IRedisPing>(redis.Object);
    }

    private static async Task<(HttpStatusCode Codigo, string Cuerpo)> PedirSaludAsync(
        WebApplicationFactory<Program> api)
    {
        using var cliente = api.CreateClient();
        using var respuesta = await cliente.GetAsync(Ruta);
        return (respuesta.StatusCode, await respuesta.Content.ReadAsStringAsync());
    }

    private static void CuerpoSinSecretos(string cuerpo)
    {
        Assert.False(string.IsNullOrWhiteSpace(cuerpo));
        Assert.DoesNotContain("password", cuerpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("connection", cuerpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("postgres", cuerpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("mongo", cuerpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("redis", cuerpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("exception", cuerpo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stack", cuerpo, StringComparison.OrdinalIgnoreCase);
        // El cuerpo es solo el nombre del estado: Healthy, Degraded o Unhealthy.
        Assert.Matches("^(Healthy|Degraded|Unhealthy)$", cuerpo);
    }

    #region Estados mínimos

    [Fact]
    public async Task Todo_disponible_responde_Healthy_200()
    {
        await using var api = CrearFabrica(_fixture.CadenaSana, PingSanos);

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal(HealthStatus.Healthy.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Mongo_caido_responde_Degraded_200()
    {
        var mongo = new Mock<IMongoPing>();
        mongo.Setup(m => m.PingAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Mongo inalcanzable"));

        await using var api = CrearFabrica(_fixture.CadenaSana, servicios =>
        {
            servicios.AddSingleton<IMongoPing>(mongo.Object);
            var redis = new Mock<IRedisPing>();
            redis.Setup(m => m.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
            servicios.AddSingleton<IRedisPing>(redis.Object);
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal(HealthStatus.Degraded.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Redis_caido_responde_Degraded_200()
    {
        var redis = new Mock<IRedisPing>();
        redis.Setup(m => m.PingAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Redis inalcanzable"));

        await using var api = CrearFabrica(_fixture.CadenaSana, servicios =>
        {
            var mongo = new Mock<IMongoPing>();
            mongo.Setup(m => m.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
            servicios.AddSingleton<IMongoPing>(mongo.Object);
            servicios.AddSingleton<IRedisPing>(redis.Object);
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal(HealthStatus.Degraded.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Postgres_caido_responde_Unhealthy_503()
    {
        // PostgreSQL inalcanzable: CanConnect falla y el check devuelve Unhealthy.
        await using var api = CrearFabrica(
            "Host=host_inexistente;Port=5432;Database=x;Username=x;Password=x",
            PingSanos);

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, codigo);
        Assert.Equal(HealthStatus.Unhealthy.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Migracion_realmente_pendiente_responde_Unhealthy_503()
    {
        // Base vacía (sin migraciones aplicadas): la conexión funciona pero
        // GetPendingMigrationsAsync reporta migraciones pendientes, distinto de
        // una conexión caída.
        await using var api = CrearFabrica(_fixture.CadenaSinMigrar, PingSanos);

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, codigo);
        Assert.Equal(HealthStatus.Unhealthy.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    #endregion


    #region Sin cadena de conexión

    [Fact]
    public async Task Sin_cadena_de_Mongo_construye_la_aplicacion_y_responde_Degraded_200()
    {
        // Sin cadena de Mongo se registra el ping nulo: no hay error de resolución y el check de Mongo es Degraded.
        await using var api = CrearFabrica(
            _fixture.CadenaSana,
            servicios =>
            {
                var redis = new Mock<IRedisPing>();
                redis.Setup(m => m.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
                servicios.AddSingleton<IRedisPing>(redis.Object);
            },
            sinMongo: true);

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal(HealthStatus.Degraded.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Sin_cadena_de_Redis_construye_la_aplicacion_y_responde_Degraded_200()
    {
        // Sin cadena de Redis se registra el ping nulo: no hay error de resolución y el check de Redis es Degraded.
        await using var api = CrearFabrica(
            _fixture.CadenaSana,
            servicios =>
            {
                var mongo = new Mock<IMongoPing>();
                mongo.Setup(m => m.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
                servicios.AddSingleton<IMongoPing>(mongo.Object);
            },
            sinRedis: true);

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal(HealthStatus.Degraded.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Mongo_se_recupera_primero_Degraded_luego_Healthy()
    {
        var llamadas = 0;
        var mongo = new Mock<IMongoPing>();
        mongo.Setup(m => m.PingAsync(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                var n = Interlocked.Increment(ref llamadas);
                return Task.FromResult(n > 1);
            });

        await using var api = CrearFabrica(_fixture.CadenaSana, servicios =>
        {
            servicios.AddSingleton<IMongoPing>(mongo.Object);
            var redis = new Mock<IRedisPing>();
            redis.Setup(m => m.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
            servicios.AddSingleton<IRedisPing>(redis.Object);
        });

        var (codigo1, cuerpo1) = await PedirSaludAsync(api);
        Assert.Equal(HttpStatusCode.OK, codigo1);
        Assert.Equal(HealthStatus.Degraded.ToString(), cuerpo1);
        CuerpoSinSecretos(cuerpo1);

        var (codigo2, cuerpo2) = await PedirSaludAsync(api);
        Assert.Equal(HttpStatusCode.OK, codigo2);
        Assert.Equal(HealthStatus.Healthy.ToString(), cuerpo2);
        CuerpoSinSecretos(cuerpo2);
    }

    #endregion
    #region Tiempo de espera

    [Fact]
    public async Task Dependencia_bloqueada_hasta_cancelacion_responde_Degraded_200()
    {
        var mongo = new Mock<IMongoPing>();
        mongo.Setup(m => m.PingAsync(It.IsAny<CancellationToken>()))
            .Returns(async (CancellationToken ct) =>
            {
                // Se bloquea 5 s pero responde al token: el check lo cancela a los 3 s.
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
                return true;
            });

        await using var api = CrearFabrica(_fixture.CadenaSana, servicios =>
        {
            servicios.AddSingleton<IMongoPing>(mongo.Object);
            var redis = new Mock<IRedisPing>();
            redis.Setup(m => m.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
            servicios.AddSingleton<IRedisPing>(redis.Object);
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        // El check de Mongo se corta a los 3 s (respeta el token) y se trata como Degraded, nunca 500.
        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal(HealthStatus.Degraded.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    #endregion

    #region Cuerpo sin credenciales ni nombres internos

    [Fact]
    public async Task Cuerpo_nunca_contiene_credenciales_nos_nombres_internos()
    {
        // Con PostgreSQL caído el cuerpo es siempre "Unhealthy", sin secretos ni nombres internos.
        await using var api = CrearFabrica(
            "Host=host_inexistente;Port=5432;Database=x;Username=x;Password=x",
            PingSanos);

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, codigo);
        CuerpoSinSecretos(cuerpo);
    }

    #endregion
}
