using System;
using System.Threading.Tasks;
using Menus.Infrastructure.Cache;
using Moq;
using StackExchange.Redis;
using Xunit;

namespace Menus.Api.Tests.Health;

/// <summary>Pruebas unitarias de <see cref="RedisPing"/> sin Redis real: cubren éxito, timeout y excepción.</summary>
public sealed class RedisPingTests
{
    [Fact]
    public async Task Ping_exitoso_devuelve_true()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        db.Setup(d => d.PingAsync()).Returns(Task.FromResult(TimeSpan.Zero));

        var ping = new RedisPing(multiplexer.Object);
        var resultado = await ping.PingAsync(CancellationToken.None);

        Assert.True(resultado);
    }

    [Fact]
    public async Task Ping_con_token_cancelado_devuelve_falso_sin_bloquear()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        // El ping nunca completa: el check debe respetar el token y devolver false.
        db.Setup(d => d.PingAsync()).Returns(new TaskCompletionSource<TimeSpan>().Task);

        var ping = new RedisPing(multiplexer.Object);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var resultado = await ping.PingAsync(cts.Token);

        Assert.False(resultado);
    }

    [Fact]
    public async Task Ping_que_lanza_propaga_la_excepcion()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        db.Setup(d => d.PingAsync()).Throws<InvalidOperationException>();

        var ping = new RedisPing(multiplexer.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() => ping.PingAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Ping_pasado_el_plazo_devuelve_falso_sin_lanzar()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>();
        var db = new Mock<IDatabase>();
        multiplexer.Setup(m => m.GetDatabase()).Returns(db.Object);
        var ping = new TaskCompletionSource<TimeSpan>();
        db.Setup(d => d.PingAsync()).Returns(ping.Task);

        var comprobacion = new RedisPing(multiplexer.Object);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Token ya cancelado: Task.WhenAny elige el retraso, asi que PingAsync
        // devuelve false sin lanzar aunque el ping termine fallando mas tarde.
        var resultado = await comprobacion.PingAsync(cts.Token);

        Assert.False(resultado);
    }

    [Fact]
    public async Task Observar_tarea_fallida_no_lanza_excepcion()
    {
        var fallida = Task.FromException(new InvalidOperationException("Redis no alcanzable tras el plazo"));

        // Observar absorbe la excepcion de la tarea fallida: no propaga.
        await RedisPing.Observar(fallida);
    }

    [Fact]
    public async Task Observar_tarea_completada_termina_bien()
    {
        var completada = Task.CompletedTask;

        await RedisPing.Observar(completada);
    }
}
