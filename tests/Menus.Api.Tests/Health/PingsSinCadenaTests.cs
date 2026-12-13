using System;
using System.Threading.Tasks;
using Menus.Domain.Abstractions;
using Menus.Infrastructure;
using Menus.Infrastructure.Cache;
using Menus.Infrastructure.Mongo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using StackExchange.Redis;

namespace Menus.Api.Tests.Health;

/// <summary>El DI registra pings reales cuando existe la cadena de conexión y pings nulos cuando no;
/// nunca falla al resolver <see cref="IMongoPing"/> ni <see cref="IRedisPing"/>.</summary>
public sealed class PingsSinCadenaTests
{
    private static IConfiguration Configuracion(
        string? postgres = null,
        string? mongo = null,
        string? redis = null)
    {
        var pares = new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "clave-de-prueba-de-al-menos-treinta-y-dos-bytes",
            ["Jwt:Issuer"] = "pruebas",
            ["Jwt:Audience"] = "pruebas-api",
        };
        if (postgres is not null)
        {
            pares["ConnectionStrings:Postgres"] = postgres;
        }

        if (mongo is not null)
        {
            pares["ConnectionStrings:Mongo"] = mongo;
        }

        if (redis is not null)
        {
            pares["ConnectionStrings:Redis"] = redis;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(pares).Build();
    }

    [Fact]
    public async Task Sin_cadenas_de_Mongo_ni_Redis_registra_pings_nulos_que_devuelven_falso()
    {
        var servicios = new ServiceCollection();
        servicios.AddInfrastructure(Configuracion(
            postgres: "Host=localhost;Port=5432;Database=menus;Username=menus_app;Password=x"));

        var proveedor = servicios.BuildServiceProvider();

        var mongo = proveedor.GetRequiredService<IMongoPing>();
        var redis = proveedor.GetRequiredService<IRedisPing>();

        Assert.IsType<NullMongoPing>(mongo);
        Assert.IsType<NullRedisPing>(redis);
        Assert.False(await mongo.PingAsync(CancellationToken.None));
        Assert.False(await redis.PingAsync(CancellationToken.None));
    }

    [Fact]
    public void Con_cadenas_de_Mongo_y_Redis_registra_los_pings_reales()
    {
        var servicios = new ServiceCollection();
        servicios.AddInfrastructure(Configuracion(
            postgres: "Host=localhost;Port=5432;Database=menus;Username=menus_app;Password=x",
            mongo: "mongodb://menus_app:pwd@mongo:27017/fichas?authSource=admin",
            redis: "redis:6379,password=pwd"));

        var proveedor = servicios.BuildServiceProvider();

        Assert.IsType<MongoPing>(proveedor.GetRequiredService<IMongoPing>());
        Assert.IsType<RedisPing>(proveedor.GetRequiredService<IRedisPing>());
    }

    [Fact]
    public async Task Solo_sin_cadena_de_Mongo_registra_ping_nulo_de_Mongo()
    {
        var servicios = new ServiceCollection();
        servicios.AddInfrastructure(Configuracion(
            postgres: "Host=localhost;Port=5432;Database=menus;Username=menus_app;Password=x",
            redis: "redis:6379,password=pwd"));

        var proveedor = servicios.BuildServiceProvider();

        Assert.IsType<NullMongoPing>(proveedor.GetRequiredService<IMongoPing>());
        Assert.IsType<RedisPing>(proveedor.GetRequiredService<IRedisPing>());
        Assert.False(await proveedor.GetRequiredService<IMongoPing>().PingAsync(CancellationToken.None));
    }
}
