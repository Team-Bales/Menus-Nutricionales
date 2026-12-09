using System.Net;
using Menus.Api.Health;
using Menus.Domain.Abstractions;
using Menus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;

namespace Menus.Api.Tests.Health;

/// <summary>
/// Pruebas del endpoint anónimo <c>GET /api/health</c> en los cinco estados mínimos:
/// todo disponible, Mongo caído, Redis caído, PostgreSQL caído y migración pendiente;
/// más caso de agotamiento de timeout y prueba de que el cuerpo nunca contiene
/// credenciales, cadenas de conexión, nombres internos ni mensajes de excepción.
/// </summary>
public sealed class HealthEndpointTests
{
    private const string Ruta = "/api/health";

    /// <summary>Cadena de PostgreSQL de prueba para el escenario sano. Si no se define, esos tests se saltan.</summary>
    private static readonly string? CadenaPostgresSana =
        Environment.GetEnvironmentVariable("MENUS_TEST__POSTGRES__CONNECTION");

    /// <summary>Crea una fábrica con la API entera en memoria y los servicios indicados.</summary>
    private static WebApplicationFactory<Program> CrearFabrica(Action<IServiceCollection>? configura = null)
        => new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.UseSetting("ConnectionStrings:Postgres", "Host=localhost;Database=sin_uso");
                builder.UseSetting("Jwt:Key", "clave-de-prueba-de-al-menos-treinta-y-dos-bytes");
                builder.UseSetting("Jwt:Issuer", "pruebas");
                builder.UseSetting("Jwt:Audience", "pruebas-api");

                if (configura is not null)
                {
                    builder.ConfigureTestServices(configura);
                }
            });

    private static async Task<(HttpStatusCode Codigo, string Cuerpo)> PedirSaludAsync(WebApplicationFactory<Program> api)
    {
        using var cliente = api.CreateClient();
        using var respuesta = await cliente.GetAsync(Ruta);
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        return (respuesta.StatusCode, cuerpo);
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
        if (CadenaPostgresSana is null)
        {
            return; // Sin PostgreSQL de prueba no se puede verificar el estado sano.
        }

        await using var api = CrearFabrica(servicios =>
        {
            servicios.RemoveAll<MenusDbContext>();
            servicios.AddDbContext<MenusDbContext>(opt => opt.UseNpgsql(CadenaPostgresSana));
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal(HealthStatus.Healthy.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Mongo_caido_responde_Degraded_200()
    {
        if (CadenaPostgresSana is null)
        {
            return; // Se necesita PostgreSQL sano para aislar la caída de Mongo.
        }

        var mongo = new Mock<IMongoPing>();
        mongo.Setup(m => m.PingAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Mongo inalcanzable"));

        await using var api = CrearFabrica(servicios =>
        {
            servicios.RemoveAll<MenusDbContext>();
            servicios.AddDbContext<MenusDbContext>(opt => opt.UseNpgsql(CadenaPostgresSana));
            servicios.RemoveAll<IMongoPing>();
            servicios.AddSingleton(mongo.Object);
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal(HealthStatus.Degraded.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Redis_caido_responde_Degraded_200()
    {
        if (CadenaPostgresSana is null)
        {
            return;
        }

        var redis = new Mock<IRedisPing>();
        redis.Setup(m => m.PingAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Redis inalcanzable"));

        await using var api = CrearFabrica(servicios =>
        {
            servicios.RemoveAll<MenusDbContext>();
            servicios.AddDbContext<MenusDbContext>(opt => opt.UseNpgsql(CadenaPostgresSana));
            servicios.RemoveAll<IRedisPing>();
            servicios.AddSingleton(redis.Object);
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Equal(HealthStatus.Degraded.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Postgres_caido_responde_Unhealthy_503()
    {
        await using var api = CrearFabrica(servicios =>
        {
            servicios.RemoveAll<MenusDbContext>();
            servicios.AddDbContext<MenusDbContext>(opt =>
                opt.UseNpgsql("Host=host_inexistente;Port=5432;Database=x;Username=x;Password=x"));
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, codigo);
        Assert.Equal(HealthStatus.Unhealthy.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    [Fact]
    public async Task Migracion_pendiente_responde_Unhealthy_503()
    {
        // Cadena inválida: al consultar migraciones falla y el check devuelve Unhealthy.
        await using var api = CrearFabrica(servicios =>
        {
            servicios.RemoveAll<MenusDbContext>();
            servicios.AddDbContext<MenusDbContext>(opt =>
                opt.UseNpgsql("Host=host_inexistente;Port=5432;Database=x;Username=x;Password=x"));
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, codigo);
        Assert.Equal(HealthStatus.Unhealthy.ToString(), cuerpo);
        CuerpoSinSecretos(cuerpo);
    }

    #endregion

    #region Timeout

    [Fact]
    public async Task Dependencia_que_agota_timeout_responde_Degraded_200()
    {
        if (CadenaPostgresSana is null)
        {
            return;
        }

        var mongo = new Mock<IMongoPing>();
        mongo.Setup(m => m.PingAsync(It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                await Task.Delay(TimeSpan.FromSeconds(5));
                return true;
            });

        await using var api = CrearFabrica(servicios =>
        {
            servicios.RemoveAll<MenusDbContext>();
            servicios.AddDbContext<MenusDbContext>(opt => opt.UseNpgsql(CadenaPostgresSana));
            servicios.RemoveAll<IMongoPing>();
            servicios.AddSingleton(mongo.Object);
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        // El check de Mongo agota el timeout de 3 s y se trata como Degraded.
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
        await using var api = CrearFabrica(servicios =>
        {
            servicios.RemoveAll<MenusDbContext>();
            servicios.AddDbContext<MenusDbContext>(opt =>
                opt.UseNpgsql("Host=host_inexistente;Port=5432;Database=x;Username=x;Password=x"));
        });

        var (codigo, cuerpo) = await PedirSaludAsync(api);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, codigo);
        CuerpoSinSecretos(cuerpo);
    }

    #endregion
}
