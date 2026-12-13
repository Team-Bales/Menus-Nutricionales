using System;
using System.Threading.Tasks;
using Menus.Api.Health;
using Menus.Domain.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;
using Xunit;

namespace Menus.Api.Tests.Health;

/// <summary>Pruebas de <see cref="MongoHealthCheck"/> y <see cref="RedisHealthCheck"/>: cubre catch y ping falso (Degraded).</summary>
public sealed class MongoYRedisHealthCheckTests
{
    [Fact]
    public async Task Mongo_ping_lanza_devuelve_Degraded()
    {
        var ping = new Mock<IMongoPing>();
        ping.Setup(p => p.PingAsync(It.IsAny<CancellationToken>())).Throws<InvalidOperationException>();

        var check = new MongoHealthCheck(ping.Object);
        var resultado = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Degraded, resultado.Status);
    }

    [Fact]
    public async Task Mongo_ping_devuelve_falso_devuelve_Degraded()
    {
        var ping = new Mock<IMongoPing>();
        ping.Setup(p => p.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var check = new MongoHealthCheck(ping.Object);
        var resultado = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Degraded, resultado.Status);
    }

    [Fact]
    public async Task Mongo_ping_devuelve_true_devuelve_Healthy()
    {
        var ping = new Mock<IMongoPing>();
        ping.Setup(p => p.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var check = new MongoHealthCheck(ping.Object);
        var resultado = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Healthy, resultado.Status);
    }

    [Fact]
    public async Task Redis_ping_lanza_devuelve_Degraded()
    {
        var ping = new Mock<IRedisPing>();
        ping.Setup(p => p.PingAsync(It.IsAny<CancellationToken>())).Throws<InvalidOperationException>();

        var check = new RedisHealthCheck(ping.Object);
        var resultado = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Degraded, resultado.Status);
    }

    [Fact]
    public async Task Redis_ping_devuelve_falso_devuelve_Degraded()
    {
        var ping = new Mock<IRedisPing>();
        ping.Setup(p => p.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var check = new RedisHealthCheck(ping.Object);
        var resultado = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Degraded, resultado.Status);
    }

    [Fact]
    public async Task Redis_ping_devuelve_true_devuelve_Healthy()
    {
        var ping = new Mock<IRedisPing>();
        ping.Setup(p => p.PingAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var check = new RedisHealthCheck(ping.Object);
        var resultado = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.Equal(HealthStatus.Healthy, resultado.Status);
    }
}
